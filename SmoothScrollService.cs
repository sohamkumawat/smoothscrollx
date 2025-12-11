using System;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Collections.Concurrent;

namespace SmoothScrollX
{
    public class SmoothScrollService : IDisposable
    {
        private const int WH_MOUSE_LL = 14;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_MOUSEHWHEEL = 0x020E;
        private const int WHEEL_DELTA = 120;
        
        private const int STEPS = 15;
        private const int DELAY_MS = 5;

        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        private readonly LowLevelMouseProc _proc;
        private IntPtr _hookID = IntPtr.Zero;
        private readonly ExclusionManager _exclusionManager;
        private bool _enabled = true;

        private double _targetDelta = 0;
        private double _currentDelta = 0;
        private object _lock = new object();
        private Task _animationTask;
        private CancellationTokenSource _cts;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        static extern uint SendInput(uint nInputs, [MarshalAs(UnmanagedType.LPArray), In] INPUT[] pInputs, int cbSize);

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public InputUnion U;
            public static int Size => Marshal.SizeOf(typeof(INPUT));
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        private const int INPUT_MOUSE = 0;
        private const uint MOUSEEVENTF_WHEEL = 0x0800;
        
        private const int INJECTED_SIGNATURE = 0xFF55; 

        public SmoothScrollService(ExclusionManager exclusionManager)
        {
            _exclusionManager = exclusionManager;
            _proc = HookCallback;
            _hookID = SetHook(_proc);
        }

        public bool Enabled
        {
            get => _enabled;
            set => _enabled = value;
        }

        private IntPtr SetHook(LowLevelMouseProc proc)
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                if (curModule == null) return IntPtr.Zero;
                return SetWindowsHookEx(WH_MOUSE_LL, proc, GetModuleHandle(curModule.ModuleName), 0);
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && (wParam == (IntPtr)WM_MOUSEWHEEL))
            {
                MSLLHOOKSTRUCT hookStruct = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                
                if ((long)hookStruct.dwExtraInfo == INJECTED_SIGNATURE)
                {
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }

                if (!_enabled) return CallNextHookEx(_hookID, nCode, wParam, lParam);
                
                string currentProcess = ActiveWindow.GetForegroundProcessName();
                if (currentProcess != null && _exclusionManager.IsExcluded(currentProcess))
                {
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }

                short delta = (short)((hookStruct.mouseData >> 16) & 0xFFFF);
                
                AccumulateScroll(delta);

                return (IntPtr)1; 
            }

            return CallNextHookEx(_hookID, nCode, wParam, lParam);
        }

        private void AccumulateScroll(int delta)
        {
            lock (_lock)
            {
                _targetDelta += delta;
                
                if (_animationTask == null || _animationTask.IsCompleted)
                {
                    _cts = new CancellationTokenSource();
                    _animationTask = Task.Run(() => AnimationLoop(_cts.Token));
                }
            }
        }

        private async Task AnimationLoop(CancellationToken token)
        {
            const double MIN_DELTA = 0.5;

            while (!token.IsCancellationRequested)
            {
                double deltaToApply = 0;
                
                lock (_lock)
                {
                    double remaining = _targetDelta; 
                    
                    if (Math.Abs(remaining) < MIN_DELTA)
                    {
                        _targetDelta = 0;
                        break; 
                    }

                    // Tune for smoother glide: slower apporach (0.08)
                    double step = remaining * 0.08; 
                
                    // Allow finer final steps (1 instead of 2)
                    if (Math.Abs(step) < 1) step = Math.Sign(remaining) * 1;
                    if (Math.Abs(step) > Math.Abs(remaining)) step = remaining;

                    _targetDelta -= step;
                    deltaToApply = step;
                }

                if (Math.Abs(deltaToApply) > 0.1)
                {
                    InjectScroll((int)deltaToApply);
                }

                await Task.Delay(DELAY_MS);
            }
        }

        private void InjectScroll(int delta)
        {
            if (delta == 0) return;

            INPUT[] inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].U.mi.dx = 0;
            inputs[0].U.mi.dy = 0;
            inputs[0].U.mi.mouseData = (uint)delta;
            inputs[0].U.mi.dwFlags = MOUSEEVENTF_WHEEL;
            inputs[0].U.mi.time = 0;
            inputs[0].U.mi.dwExtraInfo = (IntPtr)INJECTED_SIGNATURE;

            SendInput(1, inputs, INPUT.Size);
        }

        public void Dispose()
        {
            _cts?.Cancel();
            if (_hookID != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookID);
                _hookID = IntPtr.Zero;
            }
        }
    }
}
