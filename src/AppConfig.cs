using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RdpUpnp
{
    public sealed class AppConfig
    {
        public string AdapterName { get; set; }
        public int ExternalPort { get; set; }
        public int LeaseSeconds { get; set; }
        public int CheckIntervalMinutes { get; set; }
        public bool AutoStart { get; set; }
        public bool AutoMapOnStart { get; set; }
        public bool DeleteOnExit { get; set; }

        public AppConfig()
        {
            AdapterName = "";
            ExternalPort = 53389;
            LeaseSeconds = 0;
            CheckIntervalMinutes = 5;
            AutoStart = false;
            AutoMapOnStart = true;
            DeleteOnExit = false;
        }

        private static string ConfigDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "RDP-UPnP");
            }
        }

        private static string ConfigPath
        {
            get { return Path.Combine(ConfigDir, "config.ini"); }
        }

        public static AppConfig Load()
        {
            var cfg = new AppConfig();
            try
            {
                if (!File.Exists(ConfigPath)) return cfg;
                foreach (var raw in File.ReadAllLines(ConfigPath, Encoding.UTF8))
                {
                    int idx = raw.IndexOf('=');
                    if (idx <= 0) continue;
                    string key = raw.Substring(0, idx).Trim();
                    string val = raw.Substring(idx + 1).Trim();
                    int n;
                    bool b;
                    switch (key)
                    {
                        case "AdapterName": cfg.AdapterName = val; break;
                        case "ExternalPort": if (int.TryParse(val, out n) && n >= 1 && n <= 65535) cfg.ExternalPort = n; break;
                        case "LeaseSeconds": if (int.TryParse(val, out n) && n >= 0) cfg.LeaseSeconds = n; break;
                        case "CheckIntervalMinutes": if (int.TryParse(val, out n) && n >= 1 && n <= 1440) cfg.CheckIntervalMinutes = n; break;
                        case "AutoStart": if (bool.TryParse(val, out b)) cfg.AutoStart = b; break;
                        case "AutoMapOnStart": if (bool.TryParse(val, out b)) cfg.AutoMapOnStart = b; break;
                        case "DeleteOnExit": if (bool.TryParse(val, out b)) cfg.DeleteOnExit = b; break;
                    }
                }
            }
            catch { }
            return cfg;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(ConfigDir);
                var sb = new StringBuilder();
                sb.AppendLine("AdapterName=" + (AdapterName ?? ""));
                sb.AppendLine("ExternalPort=" + ExternalPort);
                sb.AppendLine("LeaseSeconds=" + LeaseSeconds);
                sb.AppendLine("CheckIntervalMinutes=" + CheckIntervalMinutes);
                sb.AppendLine("AutoStart=" + AutoStart);
                sb.AppendLine("AutoMapOnStart=" + AutoMapOnStart);
                sb.AppendLine("DeleteOnExit=" + DeleteOnExit);
                File.WriteAllText(ConfigPath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "RDP-UPnP";

        public static void SetWindowsAutoStart(bool enable)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
            {
                if (key == null) return;
                if (enable)
                {
                    string exe = Application.ExecutablePath;
                    key.SetValue(RunValueName, "\"" + exe + "\"");
                }
                else
                {
                    key.DeleteValue(RunValueName, false);
                }
            }
        }
    }
}
