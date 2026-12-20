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

        public AppConfig()
        {
            AdapterName = "";
            ExternalPort = 3389;
            LeaseSeconds = 0;
            CheckIntervalMinutes = 5;
            AutoStart = false;
            AutoMapOnStart = false;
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
                File.WriteAllText(ConfigPath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        public const string InstallDir = @"C:\Program Files\RDP-UPnP";
        public static readonly string InstalledExePath = Path.Combine(InstallDir, "RDP-UPnP.exe");

        private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "RDP-UPnP";

        public static void SetWindowsAutoStart(bool enable)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
            {
                if (key == null) return;
                if (enable)
                {
                    string exe = File.Exists(InstalledExePath) ? InstalledExePath : Application.ExecutablePath;
                    key.SetValue(RunValueName, "\"" + exe + "\"");
                }
                else
                {
                    key.DeleteValue(RunValueName, false);
                }
            }
        }

        public static string EnsureInstalledToProgramFiles()
        {
            try
            {
                string currentExe = Path.GetFullPath(Application.ExecutablePath);
                string targetExe = Path.GetFullPath(InstalledExePath);
                if (currentExe.Equals(targetExe, StringComparison.OrdinalIgnoreCase))
                    return null;

                if (File.Exists(targetExe))
                {
                    var srcInfo = new FileInfo(currentExe);
                    var dstInfo = new FileInfo(targetExe);
                    if (srcInfo.Length == dstInfo.Length && srcInfo.LastWriteTimeUtc <= dstInfo.LastWriteTimeUtc)
                        return null;
                }

                try
                {
                    Directory.CreateDirectory(InstallDir);
                    File.Copy(currentExe, targetExe, true);
                    return "已自动同步程序到 " + targetExe;
                }
                catch (UnauthorizedAccessException)
                {
                    var psi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = currentExe,
                        Arguments = "--install-self \"" + currentExe + "\"",
                        Verb = "runas",
                        UseShellExecute = true
                    };
                    using (var proc = System.Diagnostics.Process.Start(psi))
                    {
                        if (proc != null) proc.WaitForExit(10000);
                    }
                    return File.Exists(targetExe) ? "已通过管理员授权同步程序到 " + targetExe : "未授权写入 Program Files，继续从当前路径运行。";
                }
            }
            catch (Exception ex)
            {
                return "同步到 Program Files 跳过: " + ex.Message;
            }
        }

        public static string EnsureStartMenuShortcut()
        {
            try
            {
                string programsDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                if (string.IsNullOrEmpty(programsDir)) return null;

                string lnkPath = Path.Combine(programsDir, "RDP-UPnP.lnk");
                string targetExe = File.Exists(InstalledExePath)
                    ? Path.GetFullPath(InstalledExePath)
                    : Path.GetFullPath(Application.ExecutablePath);

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return null;

                object shell = Activator.CreateInstance(shellType);
                try
                {
                    object shortcut = shellType.InvokeMember("CreateShortcut",
                        System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                    Type scType = shortcut.GetType();
                    string existingTarget = (scType.InvokeMember("TargetPath",
                        System.Reflection.BindingFlags.GetProperty, null, shortcut, null) ?? "").ToString();

                    if (File.Exists(lnkPath) && existingTarget.Equals(targetExe, StringComparison.OrdinalIgnoreCase))
                        return null;

                    scType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { targetExe });
                    scType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(targetExe) });
                    scType.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { targetExe + ",0" });
                    scType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { "RDP-UPnP - Windows 3389 UPnP 端口映射与保活" });
                    scType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, null);
                    return "已创建开始菜单快捷方式: " + lnkPath;
                }
                finally
                {
                    if (shell != null) System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
                }
            }
            catch (Exception ex)
            {
                return "创建开始菜单快捷方式失败: " + ex.Message;
            }
        }
    }
}
