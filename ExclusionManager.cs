using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;

namespace SmoothScrollX
{
    public class ExclusionManager
    {
        private const string FileName = "exclusions.json";
        private readonly ConcurrentDictionary<string, byte> _exclusions = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        private readonly string _filePath;

        public ExclusionManager()
        {
            _filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FileName);
            Load();
        }

        public bool IsExcluded(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return false;
            return _exclusions.ContainsKey(processName);
        }

        public void AddExclusion(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return;
            if (_exclusions.TryAdd(processName, 0))
            {
                Save();
            }
        }

        public void RemoveExclusion(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return;
            byte val;
            if (_exclusions.TryRemove(processName, out val))
            {
                Save();
            }
        }

        public void EnsureDefaultExclusions()
        {
            if (!File.Exists(_filePath))
            {
                AddExclusion("cmd");
                AddExclusion("powershell");
                AddExclusion("WindowsTerminal");
                AddExclusion("Code");
            }
        }

        private void Load()
        {
            if (!File.Exists(_filePath))
            {
                EnsureDefaultExclusions();
                return;
            }

            try
            {
                string json = File.ReadAllText(_filePath);
                var list = JsonSerializer.Deserialize<List<string>>(json);
                if (list != null)
                {
                    _exclusions.Clear();
                    foreach (var item in list)
                    {
                        _exclusions.TryAdd(item, 0);
                    }
                }
            }
            catch { }
        }

        private void Save()
        {
            try
            {
                var list = _exclusions.Keys.ToList();
                var json = JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_filePath, json);
            }
            catch { }
        }

        public void OpenExclusionFile()
        {
            if (!File.Exists(_filePath)) Save();
            Process.Start(new ProcessStartInfo(_filePath) { UseShellExecute = true });
        }
    }
}
