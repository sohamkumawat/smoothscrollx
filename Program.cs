using System;
using System.Threading;
using System.Windows.Forms;
using System.Diagnostics;

namespace SmoothScrollX
{
    internal static class Program
    {
        private static Mutex _mutex;
        private static SmoothScrollService _service;
        private static TrayManager _trayManager;
        private static ExclusionManager _exclusionManager;

        [STAThread]
        static void Main()
        {
            bool createdNew;
            _mutex = new Mutex(true, "SmoothScrollX_Mutex", out createdNew);
            if (!createdNew)
            {
                MessageBox.Show("SmoothScrollX is already running.", "SmoothScrollX", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                _exclusionManager = new ExclusionManager();
                _service = new SmoothScrollService(_exclusionManager);
                _trayManager = new TrayManager(_service, _exclusionManager);

                // Ensure we dispose on exit
                Application.ApplicationExit += (s, e) => Cleanup();
                
                Application.Run();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Critical Error: " + ex.Message + "\n\nStack: " + ex.StackTrace, "SmoothScrollX Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cleanup();
            }
        }

        private static void Cleanup()
        {
            _trayManager?.Dispose();
            _service?.Dispose();
            _mutex?.ReleaseMutex();
        }
    }
}
