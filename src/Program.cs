using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace RdpUpnp
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length >= 2 && args[0].Equals("--install-self", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    System.IO.Directory.CreateDirectory(AppConfig.InstallDir);
                    System.IO.File.Copy(args[1], AppConfig.InstalledExePath, true);
                    return 0;
                }
                catch { return 1; }
            }

            if (args.Any(a => a.Equals("--self-test", StringComparison.OrdinalIgnoreCase)))
            {
                return RunSelfTest();
            }

            try { SetProcessDPIAware(); } catch { }

            bool createdNew;
            using (var mutex = new Mutex(true, "Local\\RDP-UPnP-SingleInstance", out createdNew))
            using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\RDP-UPnP-ShowWindow"))
            {
                if (!createdNew)
                {
                    showEvent.Set();
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(showEvent));
                return 0;
            }
        }

        private static int RunSelfTest()
        {
            try
            {
                var adapters = UpnpClient.GetLocalAdapters();
                if (adapters.Count == 0)
                {
                    Console.WriteLine("SELF-TEST FAIL: no usable IPv4 adapter found");
                    return 1;
                }
                var adapter = adapters[0];
                Console.WriteLine("Adapter: " + adapter);

                var gw = UpnpClient.DiscoverGateway(adapter.IpAddress);
                Console.WriteLine("Gateway: " + gw.FriendlyName + " | " + gw.ControlUrl);

                string wanIp = UpnpClient.GetExternalIpAsync(gw).GetAwaiter().GetResult();
                Console.WriteLine("WAN IP:  " + UpnpClient.ClassifyWanIp(wanIp));

                const int testPort = 3389;
                foreach (var proto in new[] { "TCP", "UDP" })
                {
                    int lease = UpnpClient.AddPortMappingWithFallbackAsync(gw, proto, testPort, adapter.IpAddress, 3389, 0, "RDP-UPnP-SelfTest-" + proto)
                        .GetAwaiter().GetResult();
                    Console.WriteLine("AddPortMapping " + proto + " OK (lease=" + lease + ")");

                    var entry = UpnpClient.GetSpecificPortMappingAsync(gw, proto, testPort).GetAwaiter().GetResult();
                    if (entry == null || entry.InternalPort != 3389 || entry.InternalClient != adapter.IpAddress)
                    {
                        Console.WriteLine("SELF-TEST FAIL: " + proto + " verification mismatch");
                        return 2;
                    }
                    Console.WriteLine("Verify " + proto + " OK: :" + entry.ExternalPort + " -> " + entry.InternalClient + ":" + entry.InternalPort);

                    UpnpClient.DeletePortMappingAsync(gw, proto, testPort).GetAwaiter().GetResult();
                    Console.WriteLine("DeletePortMapping " + proto + " OK (cleaned up)");
                }
                Console.WriteLine("SELF-TEST PASSED");
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("SELF-TEST FAIL: " + ex.Message);
                return 1;
            }
        }
    }
}
