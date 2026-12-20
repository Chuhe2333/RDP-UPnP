using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace RdpUpnp
{
    public sealed class AdapterItem
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public string IpAddress { get; set; }
        public string Gateway { get; set; }
        public bool IsPreferred { get; set; }

        public override string ToString()
        {
            string gw = string.IsNullOrEmpty(Gateway) ? "" : "  -> 网关 " + Gateway;
            return string.Format("{0} ({1}){2}", Name, IpAddress, gw);
        }
    }

    public sealed class UpnpGateway
    {
        public string FriendlyName { get; set; }
        public string LocationUrl { get; set; }
        public string ServiceType { get; set; }
        public string ControlUrl { get; set; }
        public string GatewayIp { get; set; }
    }

    public sealed class PortMappingEntry
    {
        public string Protocol { get; set; }
        public int ExternalPort { get; set; }
        public int InternalPort { get; set; }
        public string InternalClient { get; set; }
        public bool Enabled { get; set; }
        public string Description { get; set; }
        public int LeaseDuration { get; set; }
    }

    public sealed class UpnpSoapException : Exception
    {
        public int ErrorCode { get; private set; }
        public string ErrorDescription { get; private set; }

        public UpnpSoapException(int errorCode, string errorDescription, string rawBody)
            : base(string.Format("UPnP 错误 {0}: {1}", errorCode, errorDescription))
        {
            ErrorCode = errorCode;
            ErrorDescription = errorDescription;
        }
    }

    public static class UpnpClient
    {
        private static readonly string[] VirtualKeywords = new[]
        {
            "mihomo", "clash", "wintun", "vethernet", "hyper-v", "wsl",
            "vmware", "virtualbox", "vbox", "tailscale", "zerotier", "wireguard",
            "tap-windows", "openvpn", "loopback", "teredo", "isatap", "bluetooth"
        };

        public static List<AdapterItem> GetLocalAdapters()
        {
            var list = new List<AdapterItem>();
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                var props = ni.GetIPProperties();
                var ipv4 = props.UnicastAddresses
                    .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork &&
                                         !IPAddress.IsLoopback(a.Address));
                if (ipv4 == null) continue;

                string ip = ipv4.Address.ToString();
                if (ip.StartsWith("169.254.") || ip.StartsWith("198.18.") || ip.StartsWith("198.19."))
                    continue;

                var gw = props.GatewayAddresses
                    .FirstOrDefault(g => g.Address != null && g.Address.AddressFamily == AddressFamily.InterNetwork);

                string combined = (ni.Name + " " + ni.Description).ToLowerInvariant();
                bool isVirtual = VirtualKeywords.Any(k => combined.Contains(k));
                bool isPreferred = !isVirtual && gw != null;

                list.Add(new AdapterItem
                {
                    Name = ni.Name,
                    Description = ni.Description,
                    IpAddress = ip,
                    Gateway = gw != null ? gw.Address.ToString() : "",
                    IsPreferred = isPreferred
                });
            }

            return list
                .OrderByDescending(a => a.IsPreferred)
                .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static Task<UpnpGateway> DiscoverGatewayAsync(string localIp, int timeoutMs = 2500, CancellationToken ct = default(CancellationToken))
        {
            return Task.Run(() => DiscoverGateway(localIp, timeoutMs, ct), ct);
        }

        public static UpnpGateway DiscoverGateway(string localIp, int timeoutMs = 2500, CancellationToken ct = default(CancellationToken))
        {
            IPAddress bindAddr = IPAddress.Parse(localIp);
            string[] searchTargets = new[]
            {
                "urn:schemas-upnp-org:device:InternetGatewayDevice:1",
                "urn:schemas-upnp-org:device:InternetGatewayDevice:2",
                "urn:schemas-upnp-org:service:WANIPConnection:1",
                "urn:schemas-upnp-org:service:WANPPPConnection:1"
            };

            string location = null;
            string gatewayIp = null;

            using (var udp = new UdpClient(new IPEndPoint(bindAddr, 0)))
            {
                udp.Client.ReceiveTimeout = timeoutMs;
                var multicastEp = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);

                foreach (var st in searchTargets)
                {
                    string req =
                        "M-SEARCH * HTTP/1.1\r\n" +
                        "HOST: 239.255.255.250:1900\r\n" +
                        "MAN: \"ssdp:discover\"\r\n" +
                        "MX: 1\r\n" +
                        "ST: " + st + "\r\n\r\n";
                    byte[] data = Encoding.ASCII.GetBytes(req);
                    udp.Send(data, data.Length, multicastEp);
                }

                var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
                {
                    try
                    {
                        var remoteEp = new IPEndPoint(IPAddress.Any, 0);
                        byte[] resp = udp.Receive(ref remoteEp);
                        string text = Encoding.ASCII.GetString(resp);
                        var m = Regex.Match(text, @"(?im)^LOCATION:\s*(\S+)");
                        if (m.Success)
                        {
                            location = m.Groups[1].Value.Trim();
                            gatewayIp = remoteEp.Address.ToString();
                            break;
                        }
                    }
                    catch (SocketException)
                    {
                        break;
                    }
                }
            }

            if (string.IsNullOrEmpty(location))
                throw new Exception("未发现支持 UPnP 的网关设备（请确认光猫/路由器已开启 UPnP 且选择了正确的物理网卡）。");

            string xmlText = DownloadStringNoProxy(location, 4000);
            var doc = new XmlDocument();
            doc.LoadXml(xmlText);

            var friendlyNode = doc.SelectSingleNode("//*[local-name()='device']/*[local-name()='friendlyName']");
            string friendlyName = friendlyNode != null ? friendlyNode.InnerText.Trim() : "UPnP Gateway";

            XmlNodeList services = doc.SelectNodes("//*[local-name()='service']");
            string serviceType = null;
            string controlPath = null;

            if (services != null)
            {
                foreach (XmlNode svc in services)
                {
                    var stNode = svc.SelectSingleNode("*[local-name()='serviceType']");
                    var cuNode = svc.SelectSingleNode("*[local-name()='controlURL']");
                    if (stNode == null || cuNode == null) continue;

                    string st = stNode.InnerText.Trim();
                    if (Regex.IsMatch(st, @"WAN(IP|PPP)Connection:[12]$", RegexOptions.IgnoreCase))
                    {
                        serviceType = st;
                        controlPath = cuNode.InnerText.Trim();
                        break;
                    }
                }
            }

            if (string.IsNullOrEmpty(serviceType) || string.IsNullOrEmpty(controlPath))
                throw new Exception("网关未提供 WANIPConnection / WANPPPConnection 端口映射服务。");

            var baseUri = new Uri(location);
            var fullControlUri = new Uri(baseUri, controlPath);

            return new UpnpGateway
            {
                FriendlyName = friendlyName,
                LocationUrl = location,
                ServiceType = serviceType,
                ControlUrl = fullControlUri.ToString(),
                GatewayIp = gatewayIp ?? baseUri.Host
            };
        }

        public static Task<string> GetExternalIpAsync(UpnpGateway gw)
        {
            return Task.Run(() =>
            {
                string body = string.Format("<u:GetExternalIPAddress xmlns:u=\"{0}\"></u:GetExternalIPAddress>", gw.ServiceType);
                string resp = InvokeSoap(gw, "GetExternalIPAddress", body);
                return ExtractXmlTag(resp, "NewExternalIPAddress") ?? "";
            });
        }

        public static Task<int> AddPortMappingWithFallbackAsync(
            UpnpGateway gw,
            string protocol,
            int externalPort,
            string internalClient,
            int internalPort,
            int preferredLeaseSeconds,
            string description)
        {
            return Task.Run(() =>
            {
                try
                {
                    AddPortMapping(gw, protocol, externalPort, internalClient, internalPort, preferredLeaseSeconds, description);
                    return preferredLeaseSeconds;
                }
                catch (UpnpSoapException ex)
                {
                    // 725 = OnlyPermanentLeasesSupported; other routers reject 0 and require finite lease
                    if (ex.ErrorCode == 725 && preferredLeaseSeconds != 0)
                    {
                        AddPortMapping(gw, protocol, externalPort, internalClient, internalPort, 0, description);
                        return 0;
                    }
                    if (preferredLeaseSeconds == 0 && (ex.ErrorCode == 718 || ex.ErrorCode == 725 || ex.ErrorCode == 501 || ex.ErrorCode == 402))
                    {
                        AddPortMapping(gw, protocol, externalPort, internalClient, internalPort, 3600, description);
                        return 3600;
                    }
                    throw;
                }
            });
        }

        public static void AddPortMapping(
            UpnpGateway gw,
            string protocol,
            int externalPort,
            string internalClient,
            int internalPort,
            int leaseSeconds,
            string description)
        {
            string safeDesc = SecurityEscape(string.IsNullOrEmpty(description) ? "RDP-UPnP" : description);
            string body = string.Format(
                "<u:AddPortMapping xmlns:u=\"{0}\">" +
                "<NewRemoteHost></NewRemoteHost>" +
                "<NewExternalPort>{1}</NewExternalPort>" +
                "<NewProtocol>{2}</NewProtocol>" +
                "<NewInternalPort>{3}</NewInternalPort>" +
                "<NewInternalClient>{4}</NewInternalClient>" +
                "<NewEnabled>1</NewEnabled>" +
                "<NewPortMappingDescription>{5}</NewPortMappingDescription>" +
                "<NewLeaseDuration>{6}</NewLeaseDuration>" +
                "</u:AddPortMapping>",
                gw.ServiceType, externalPort, protocol, internalPort, internalClient, safeDesc, leaseSeconds);

            InvokeSoap(gw, "AddPortMapping", body);
        }

        public static Task<PortMappingEntry> GetSpecificPortMappingAsync(UpnpGateway gw, string protocol, int externalPort)
        {
            return Task.Run(() =>
            {
                try
                {
                    string body = string.Format(
                        "<u:GetSpecificPortMappingEntry xmlns:u=\"{0}\">" +
                        "<NewRemoteHost></NewRemoteHost>" +
                        "<NewExternalPort>{1}</NewExternalPort>" +
                        "<NewProtocol>{2}</NewProtocol>" +
                        "</u:GetSpecificPortMappingEntry>",
                        gw.ServiceType, externalPort, protocol);

                    string resp = InvokeSoap(gw, "GetSpecificPortMappingEntry", body);
                    int inPort;
                    int.TryParse(ExtractXmlTag(resp, "NewInternalPort") ?? "0", out inPort);
                    int lease;
                    int.TryParse(ExtractXmlTag(resp, "NewLeaseDuration") ?? "0", out lease);
                    string enabledStr = ExtractXmlTag(resp, "NewEnabled") ?? "0";

                    return new PortMappingEntry
                    {
                        Protocol = protocol,
                        ExternalPort = externalPort,
                        InternalPort = inPort,
                        InternalClient = ExtractXmlTag(resp, "NewInternalClient") ?? "",
                        Enabled = enabledStr == "1" || enabledStr.Equals("true", StringComparison.OrdinalIgnoreCase),
                        Description = ExtractXmlTag(resp, "NewPortMappingDescription") ?? "",
                        LeaseDuration = lease
                    };
                }
                catch (UpnpSoapException ex)
                {
                    // 714 = NoSuchEntryInArray (mapping expired or removed)
                    if (ex.ErrorCode == 714) return null;
                    throw;
                }
            });
        }

        public static Task DeletePortMappingAsync(UpnpGateway gw, string protocol, int externalPort)
        {
            return Task.Run(() =>
            {
                try
                {
                    string body = string.Format(
                        "<u:DeletePortMapping xmlns:u=\"{0}\">" +
                        "<NewRemoteHost></NewRemoteHost>" +
                        "<NewExternalPort>{1}</NewExternalPort>" +
                        "<NewProtocol>{2}</NewProtocol>" +
                        "</u:DeletePortMapping>",
                        gw.ServiceType, externalPort, protocol);

                    InvokeSoap(gw, "DeletePortMapping", body);
                }
                catch (UpnpSoapException ex)
                {
                    if (ex.ErrorCode == 714) return;
                    throw;
                }
            });
        }

        public static string ClassifyWanIp(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip)) return "未获取到";
            IPAddress addr;
            if (!IPAddress.TryParse(ip, out addr) || addr.AddressFamily != AddressFamily.InterNetwork)
                return ip;

            byte[] b = addr.GetAddressBytes();
            if (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
                return ip + " (CGNAT 运营商内网，外网无法直连)";
            if (b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168))
                return ip + " (私有内网 IP，可能存在多层 NAT)";
            return ip + " (公网 IPv4)";
        }

        private static string DownloadStringNoProxy(string url, int timeoutMs)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Proxy = null;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.Method = "GET";
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        private static string InvokeSoap(UpnpGateway gw, string action, string bodyXml)
        {
            string envelope =
                "<?xml version=\"1.0\"?>" +
                "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" " +
                "s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">" +
                "<s:Body>" + bodyXml + "</s:Body>" +
                "</s:Envelope>";

            var req = (HttpWebRequest)WebRequest.Create(gw.ControlUrl);
            req.Proxy = null;
            req.Timeout = 5000;
            req.ReadWriteTimeout = 5000;
            req.Method = "POST";
            req.ContentType = "text/xml; charset=\"utf-8\"";
            req.Headers.Add("SOAPACTION", string.Format("\"{0}#{1}\"", gw.ServiceType, action));

            byte[] payload = Encoding.UTF8.GetBytes(envelope);
            req.ContentLength = payload.Length;
            using (var rs = req.GetRequestStream())
            {
                rs.Write(payload, 0, payload.Length);
            }

            try
            {
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }
            catch (WebException wex)
            {
                string errBody = "";
                if (wex.Response != null)
                {
                    using (var sr = new StreamReader(wex.Response.GetResponseStream(), Encoding.UTF8))
                    {
                        errBody = sr.ReadToEnd();
                    }
                }
                string codeStr = ExtractXmlTag(errBody, "errorCode");
                string descStr = ExtractXmlTag(errBody, "errorDescription");
                int code;
                if (!string.IsNullOrEmpty(codeStr) && int.TryParse(codeStr, out code))
                {
                    throw new UpnpSoapException(code, descStr ?? wex.Message, errBody);
                }
                throw new Exception("SOAP 请求失败: " + wex.Message, wex);
            }
        }

        private static string ExtractXmlTag(string xml, string tagName)
        {
            if (string.IsNullOrEmpty(xml)) return null;
            var m = Regex.Match(xml, string.Format(@"<{0}[^>]*>([^<]*)</{0}>", Regex.Escape(tagName)), RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }

        private static string SecurityEscape(string value)
        {
            return value
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;")
                .Replace("'", "&apos;");
        }
    }
}
