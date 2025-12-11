using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Diagnostics;

namespace SmoothScrollX
{
    public class TrayManager : IDisposable
    {
        private readonly NotifyIcon _notifyIcon;
        private readonly SmoothScrollService _service;
        private readonly ExclusionManager _exclusionManager;

        private ToolStripMenuItem _toggleItem;
        private ToolStripMenuItem _excludeCurrentItem;
        private ToolStripMenuItem _startupItem;

        public TrayManager(SmoothScrollService service, ExclusionManager exclusionManager)
        {
            _service = service;
            _exclusionManager = exclusionManager;

            _notifyIcon = new NotifyIcon
            {
                Icon = SystemIcons.Application,
                Text = "SmoothScrollX",
                Visible = true
            };

            try
            {
                _notifyIcon.Icon = CreateSimpleIcon();
            }
            catch { }

            var contextMenu = new ContextMenuStrip();
            
            _toggleItem = new ToolStripMenuItem("Smooth Scroll Enabled", null, ToggleEnabled)
            {
                Checked = _service.Enabled
            };

            _excludeCurrentItem = new ToolStripMenuItem("Exclude Current App", null, ExcludeCurrentApp);
            
            _startupItem = new ToolStripMenuItem("Run on Startup", null, ToggleStartup)
            {
                Checked = IsStartupEnabled()
            };

            var editExclusionsItem = new ToolStripMenuItem("Edit Exclusions", null, (s, e) => _exclusionManager.OpenExclusionFile());
            var exitItem = new ToolStripMenuItem("Exit", null, (s, e) => Application.Exit());

            contextMenu.Items.Add(_toggleItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(_excludeCurrentItem);
            contextMenu.Items.Add(_startupItem);
            contextMenu.Items.Add(editExclusionsItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(exitItem);

            _notifyIcon.ContextMenuStrip = contextMenu;
            _notifyIcon.MouseClick += NotifyIcon_MouseClick;
            contextMenu.Opening += ContextMenu_Opening;

            _notifyIcon.ShowBalloonTip(1000, "SmoothScrollX", "Running in background", ToolTipIcon.Info);
        }

        private void NotifyIcon_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ToggleEnabled(sender, e);
            }
        }

        private void ContextMenu_Opening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            string activeProcess = ActiveWindow.GetForegroundProcessName();
            if (!string.IsNullOrEmpty(activeProcess))
            {
                bool isExcluded = _exclusionManager.IsExcluded(activeProcess);
                _excludeCurrentItem.Text = isExcluded ? "Include '" + activeProcess + "'" : "Exclude '" + activeProcess + "'";
                _excludeCurrentItem.Enabled = true;
                _excludeCurrentItem.Tag = activeProcess;
            }
            else
            {
                _excludeCurrentItem.Text = "Exclude Current App";
                _excludeCurrentItem.Enabled = false;
            }

            _toggleItem.Checked = _service.Enabled;
            // Update startup check state just in case it changed externally
            _startupItem.Checked = IsStartupEnabled();
        }

        private void ToggleEnabled(object sender, EventArgs e)
        {
            _service.Enabled = !_service.Enabled;
            _toggleItem.Checked = _service.Enabled;
        }

        private void ExcludeCurrentApp(object sender, EventArgs e)
        {
            if (_excludeCurrentItem.Tag is string)
            {
                string processName = (string)_excludeCurrentItem.Tag;
                if (_exclusionManager.IsExcluded(processName))
                {
                    _exclusionManager.RemoveExclusion(processName);
                    _notifyIcon.ShowBalloonTip(1000, "SmoothScrollX", "Removed '" + processName + "' from exclusions.", ToolTipIcon.Info);
                }
                else
                {
                    _exclusionManager.AddExclusion(processName);
                    _notifyIcon.ShowBalloonTip(1000, "SmoothScrollX", "Added '" + processName + "' to exclusions.", ToolTipIcon.Info);
                }
            }
        }

        private bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    return key?.GetValue("SmoothScrollX") != null;
                }
            }
            catch
            {
                return false;
            }
        }

        private void ToggleStartup(object sender, EventArgs e)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (IsStartupEnabled())
                    {
                        key.DeleteValue("SmoothScrollX", false);
                        _notifyIcon.ShowBalloonTip(1000, "SmoothScrollX", "Removed from startup.", ToolTipIcon.Info);
                    }
                    else
                    {
                        // Use Process.GetCurrentProcess().MainModule.FileName for reliability
                        string path = Process.GetCurrentProcess().MainModule.FileName; 
                        key.SetValue("SmoothScrollX", path);
                        _notifyIcon.ShowBalloonTip(1000, "SmoothScrollX", "Added to startup.", ToolTipIcon.Info);
                    }
                }
                _startupItem.Checked = IsStartupEnabled();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to update startup settings: " + ex.Message, "SmoothScrollX", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private Icon CreateSimpleIcon()
        {
            using (var bitmap = new Bitmap(16, 16))
            using (var g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);
                
                g.FillEllipse(Brushes.DodgerBlue, 1, 1, 14, 14);
                g.DrawLine(Pens.White, 8, 4, 8, 12);
                g.DrawLine(Pens.White, 8, 12, 5, 9);
                g.DrawLine(Pens.White, 8, 12, 11, 9);

                return Icon.FromHandle(bitmap.GetHicon());
            }
        }

        public void Dispose()
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
    }
}
