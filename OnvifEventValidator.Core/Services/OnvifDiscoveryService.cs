using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using OnvifEventValidator.Core.Interfaces;
using OnvifEventValidator.Core.Models;
using OnvifEventValidator.Core.Security;

namespace OnvifEventValidator.Core.Services
{
    /// <summary>
    /// Production WS-Discovery engine designed for multi-homed systems and managed enterprise switches.
    /// Employs a triple-vector architecture:
    ///   1. Standard Multicast (239.255.255.250:3702)
    ///   2. Subnet Directed Broadcast (e.g. 192.168.1.255:3702)
    ///   3. Directed Unicast Subnet Sweep (IPs .1 through .254 on port 3702, bypassing IGMP Snooping drops)
    /// </summary>
    public sealed class OnvifDiscoveryService : IOnvifDiscoveryService
    {
        private const string MulticastAddress = "239.255.255.250";
        private const int WsDiscoveryPort = 3702;

        public IReadOnlyList<NetworkAdapterInfo> GetAvailableAdapters()
        {
            var list = new List<NetworkAdapterInfo>
            {
                new NetworkAdapterInfo
                {
                    Id = "ALL",
                    Name = "All Adapters",
                    Description = "Sweep all active physical interfaces",
                    IsAllAdapters = true
                }
            };

            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                IPInterfaceProperties ipProps = ni.GetIPProperties();
                foreach (UnicastIPAddressInformation u in ipProps.UnicastAddresses)
                {
                    if (u.Address.AddressFamily == AddressFamily.InterNetwork && u.IPv4Mask != null)
                    {
                        byte[] ipBytes = u.Address.GetAddressBytes();
                        byte[] maskBytes = u.IPv4Mask.GetAddressBytes();
                        byte[] broadcastBytes = new byte[ipBytes.Length];
                        for (int i = 0; i < broadcastBytes.Length; i++)
                        {
                            broadcastBytes[i] = (byte)(ipBytes[i] | (maskBytes[i] ^ 255));
                        }

                        list.Add(new NetworkAdapterInfo
                        {
                            Id = ni.Id,
                            Name = ni.Name,
                            Description = ni.Description,
                            IpAddress = u.Address,
                            BroadcastAddress = new IPAddress(broadcastBytes),
                            IsAllAdapters = false
                        });
                    }
                }
            }

            return list;
        }

        public async Task<IReadOnlyList<DiscoveredDevice>> DiscoverDevicesAsync(
            NetworkAdapterInfo? selectedAdapter,
            TimeSpan timeout,
            CancellationToken cancellationToken = default)
        {
            var discoveredDevices = new ConcurrentDictionary<string, DiscoveredDevice>(StringComparer.OrdinalIgnoreCase);

            List<NetworkAdapterInfo> targetAdapters;
            if (selectedAdapter == null || selectedAdapter.IsAllAdapters)
            {
                targetAdapters = GetAvailableAdapters().Where(a => !a.IsAllAdapters && a.IpAddress != null).ToList();
            }
            else
            {
                targetAdapters = new List<NetworkAdapterInfo> { selectedAdapter };
            }

            if (targetAdapters.Count == 0)
            {
                return Array.Empty<DiscoveredDevice>();
            }

            using var timeoutCts = new CancellationTokenSource(timeout);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(timeoutCts.Token, cancellationToken);

            var probeTasks = new List<Task>();

            foreach (var adapter in targetAdapters)
            {
                if (adapter.IpAddress == null) continue;

                probeTasks.Add(Task.Run(async () =>
                {
                    using var unicastClient = new UdpClient(new IPEndPoint(adapter.IpAddress, 0));
                    unicastClient.EnableBroadcast = true;

                    UdpClient? multicastClient = null;
                    try
                    {
                        multicastClient = new UdpClient();
                        multicastClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                        multicastClient.Client.Bind(new IPEndPoint(IPAddress.Any, WsDiscoveryPort));
                        multicastClient.JoinMulticastGroup(IPAddress.Parse(MulticastAddress), adapter.IpAddress);
                    }
                    catch
                    {
                        multicastClient?.Dispose();
                        multicastClient = null;
                    }

                    byte[] probePayload = Encoding.UTF8.GetBytes(BuildCompliantProbeXml());

                    async Task ListenSocketAsync(UdpClient client)
                    {
                        while (!linkedCts.Token.IsCancellationRequested)
                        {
                            try
                            {
                                var receiveTask = client.ReceiveAsync(linkedCts.Token).AsTask();
                                var completed = await Task.WhenAny(receiveTask, Task.Delay(Timeout.Infinite, linkedCts.Token));

                                if (completed != receiveTask) break;

                                UdpReceiveResult result = await receiveTask;
                                string xml = Encoding.UTF8.GetString(result.Buffer);

                                DiscoveredDevice? device = ParseWsDiscoveryResponse(xml, result.RemoteEndPoint.Address.ToString());
                                if (device != null)
                                {
                                    discoveredDevices.TryAdd(device.BaseUrl, device);
                                }
                            }
                            catch (OperationCanceledException)
                            {
                                break;
                            }
                            catch
                            {
                                break;
                            }
                        }
                    }

                    var listenA = ListenSocketAsync(unicastClient);
                    var listenB = multicastClient != null ? ListenSocketAsync(multicastClient) : Task.CompletedTask;

                    // Vector 1: Standard Multicast Probe
                    var multicastTarget = new IPEndPoint(IPAddress.Parse(MulticastAddress), WsDiscoveryPort);
                    try
                    {
                        await unicastClient.SendAsync(probePayload, probePayload.Length, multicastTarget);
                    }
                    catch { }

                    // Vector 2: Subnet Directed Broadcast Probe
                    if (adapter.BroadcastAddress != null)
                    {
                        var broadcastTarget = new IPEndPoint(adapter.BroadcastAddress, WsDiscoveryPort);
                        try
                        {
                            await Task.Delay(25, linkedCts.Token);
                            await unicastClient.SendAsync(probePayload, probePayload.Length, broadcastTarget);
                        }
                        catch { }
                    }

                    // Vector 3: Directed Unicast Subnet Sweep
                    byte[] ipBytes = adapter.IpAddress.GetAddressBytes();
                    if (ipBytes.Length == 4)
                    {
                        for (int host = 1; host <= 254; host++)
                        {
                            if (host == ipBytes[3]) continue;

                            byte[] targetBytes = new byte[] { ipBytes[0], ipBytes[1], ipBytes[2], (byte)host };
                            var unicastTarget = new IPEndPoint(new IPAddress(targetBytes), WsDiscoveryPort);

                            try
                            {
                                await unicastClient.SendAsync(probePayload, probePayload.Length, unicastTarget);
                            }
                            catch { }

                            if (host % 20 == 0)
                            {
                                await Task.Delay(15, linkedCts.Token);
                            }
                        }
                    }

                    await Task.WhenAll(listenA, listenB);
                    multicastClient?.Dispose();
                }, linkedCts.Token));
            }

            await Task.WhenAll(probeTasks);

            return discoveredDevices.Values.OrderBy(d => d.IpAddress).ToList();
        }

        private static string BuildCompliantProbeXml()
        {
            return "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                   "<soap:Envelope xmlns:soap=\"http://www.w3.org/2003/05/soap-envelope\" " +
                   "xmlns:wsa=\"http://schemas.xmlsoap.org/ws/2004/08/addressing\" " +
                   "xmlns:d=\"http://schemas.xmlsoap.org/ws/2005/04/discovery\" " +
                   "xmlns:dn=\"http://www.onvif.org/ver10/network/wsdl\" " +
                   "xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\">" +
                   "<soap:Header>" +
                   $"<wsa:MessageID>urn:uuid:{Guid.NewGuid()}</wsa:MessageID>" +
                   "<wsa:To>urn:schemas-xmlsoap-org:ws:2005:04:discovery</wsa:To>" +
                   "<wsa:Action>http://schemas.xmlsoap.org/ws/2005/04/discovery/Probe</wsa:Action>" +
                   "<wsa:ReplyTo><wsa:Address>http://schemas.xmlsoap.org/ws/2004/08/addressing/role/anonymous</wsa:Address></wsa:ReplyTo>" +
                   "</soap:Header>" +
                   "<soap:Body>" +
                   "<d:Probe>" +
                   "<d:Types>dn:NetworkVideoTransmitter tds:Device</d:Types>" +
                   "</d:Probe>" +
                   "</soap:Body>" +
                   "</soap:Envelope>";
        }

        private static DiscoveredDevice? ParseWsDiscoveryResponse(string responseXml, string fallbackIp)
        {
            if (string.IsNullOrWhiteSpace(responseXml)) return null;

            try
            {
                using XmlReader reader = SecureXmlReaderFactory.CreateReader(responseXml);
                XDocument doc = XDocument.Load(reader);

                XElement? probeMatch = doc.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("ProbeMatch", StringComparison.OrdinalIgnoreCase));
                if (probeMatch == null) return null;

                XElement? xAddrsElem = probeMatch.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("XAddrs", StringComparison.OrdinalIgnoreCase));
                string xAddrs = xAddrsElem?.Value?.Trim() ?? string.Empty;
                string primaryAddress = xAddrs.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(primaryAddress)) return null;

                string detectedIp = fallbackIp;
                int port = 80;

                if (Uri.TryCreate(primaryAddress, UriKind.Absolute, out Uri? uri))
                {
                    detectedIp = uri.Host;
                    port = uri.Port;
                }

                string baseUrl = port == 80 ? $"http://{detectedIp}" : $"http://{detectedIp}:{port}";

                string scopes = doc.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("Scopes", StringComparison.OrdinalIgnoreCase))?.Value ?? string.Empty;
                string[] scopeList = scopes.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);

                string name = string.Empty;
                string hardware = string.Empty;

                foreach (string scope in scopeList)
                {
                    if (scope.Contains("/hardware/", StringComparison.OrdinalIgnoreCase))
                    {
                        hardware = Uri.UnescapeDataString(scope.Substring(scope.LastIndexOf('/') + 1));
                    }
                    else if (scope.Contains("/name/", StringComparison.OrdinalIgnoreCase))
                    {
                        string parsedName = Uri.UnescapeDataString(scope.Substring(scope.LastIndexOf('/') + 1));
                        if (!parsedName.Contains("Output", StringComparison.OrdinalIgnoreCase) &&
                            !parsedName.Contains("Input", StringComparison.OrdinalIgnoreCase) &&
                            !parsedName.Contains("Relay", StringComparison.OrdinalIgnoreCase))
                        {
                            name = parsedName;
                        }
                    }
                }

                return new DiscoveredDevice
                {
                    ServiceAddress = primaryAddress,
                    BaseUrl = baseUrl,
                    IpAddress = detectedIp,
                    Port = port,
                    Manufacturer = name,
                    Model = hardware,
                    FirmwareVersion = "N/A",
                    SerialNumber = "N/A"
                };
            }
            catch
            {
                return null;
            }
        }
    }
}