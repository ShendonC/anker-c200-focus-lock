using System;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace AnkerC200FocusLock
{
    public sealed class AppConfig
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "AnkerC200FocusLock";

        public string DeviceName { get; set; }
        public string DevicePath { get; set; }
        public bool FocusLocked { get; set; }
        public int FocusValue { get; set; }
        public bool GuardEnabled { get; set; }
        public bool IsFirstRun { get; set; }

        public AppConfig()
        {
            DeviceName = "Anker PowerConf C200";
            DevicePath = string.Empty;
            FocusLocked = true;
            FocusValue = 420;
            GuardEnabled = true;
            IsFirstRun = true;
        }

        private static string ConfigPath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "AnkerC200FocusLock");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "config.ini");
            }
        }

        public static AppConfig Load()
        {
            var cfg = new AppConfig();
            try
            {
                string path = ConfigPath;
                if (!File.Exists(path))
                    return cfg;

                cfg.IsFirstRun = false;
                foreach (string rawLine in File.ReadAllLines(path, Encoding.UTF8))
                {
                    int idx = rawLine.IndexOf('=');
                    if (idx <= 0) continue;
                    string key = rawLine.Substring(0, idx).Trim();
                    string val = rawLine.Substring(idx + 1).Trim();

                    bool bVal;
                    int iVal;
                    if (key == "DeviceName") cfg.DeviceName = val;
                    else if (key == "DevicePath") cfg.DevicePath = val;
                    else if (key == "FocusLocked" && bool.TryParse(val, out bVal)) cfg.FocusLocked = bVal;
                    else if (key == "FocusValue" && int.TryParse(val, out iVal)) cfg.FocusValue = iVal;
                    else if (key == "GuardEnabled" && bool.TryParse(val, out bVal)) cfg.GuardEnabled = bVal;
                }
            }
            catch
            {
            }
            return cfg;
        }

        public void Save()
        {
            try
            {
                IsFirstRun = false;
                var sb = new StringBuilder();
                sb.AppendLine("DeviceName=" + (DeviceName ?? string.Empty));
                sb.AppendLine("DevicePath=" + (DevicePath ?? string.Empty));
                sb.AppendLine("FocusLocked=" + FocusLocked);
                sb.AppendLine("FocusValue=" + FocusValue);
                sb.AppendLine("GuardEnabled=" + GuardEnabled);
                File.WriteAllText(ConfigPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(RunValueName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetStartupEnabled(bool enabled, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enabled)
                        key.SetValue(RunValueName, "\"" + exePath + "\" --minimized");
                    else
                        key.DeleteValue(RunValueName, false);
                }
            }
            catch
            {
            }
        }
    }
}
