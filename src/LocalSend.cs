using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

namespace OraNotes
{
    // ---------------------------------------------------------------------
    // LocalSend 协议 v2 数据模型
    // ---------------------------------------------------------------------

    [DataContract]
    public class LsDeviceInfo
    {
        [DataMember(Name = "alias", Order = 0)] public string Alias;
        [DataMember(Name = "version", Order = 1)] public string Version;
        [DataMember(Name = "deviceModel", Order = 2)] public string DeviceModel;
        [DataMember(Name = "deviceType", Order = 3)] public string DeviceType;
        [DataMember(Name = "fingerprint", Order = 4)] public string Fingerprint;
        [DataMember(Name = "port", Order = 5)] public int Port;
        [DataMember(Name = "protocol", Order = 6)] public string Protocol;
        [DataMember(Name = "download", Order = 7)] public bool Download;
        [DataMember(Name = "announce", Order = 8, EmitDefaultValue = false)] public bool Announce;
    }

    [DataContract]
    public class LsFileDto
    {
        [DataMember(Name = "id", Order = 0)] public string Id;
        [DataMember(Name = "fileName", Order = 1)] public string FileName;
        [DataMember(Name = "size", Order = 2)] public long Size;
        [DataMember(Name = "fileType", Order = 3)] public string FileType;
        [DataMember(Name = "sha256", Order = 4, EmitDefaultValue = false)] public string Sha256;
        [DataMember(Name = "preview", Order = 5, EmitDefaultValue = false)] public string Preview;
    }

    [DataContract]
    public class LsPrepareUploadRequest
    {
        [DataMember(Name = "info", Order = 0)] public LsDeviceInfo Info;
        [DataMember(Name = "files", Order = 1)] public Dictionary<string, LsFileDto> Files;
    }

    [DataContract]
    public class LsPrepareUploadResponse
    {
        [DataMember(Name = "sessionId", Order = 0)] public string SessionId;
        [DataMember(Name = "files", Order = 1)] public Dictionary<string, string> Files;
    }

    public class LocalSendPeer
    {
        public string Key;
        public string Alias;
        public string DeviceModel;
        public string DeviceType;
        public string Fingerprint;
        public string Ip;
        public int Port;
        public string Protocol;
        public int LastSeenTick;

        public bool CanSend
        {
            get
            {
                return string.Equals(Protocol, "http", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Protocol, "https", StringComparison.OrdinalIgnoreCase);
            }
        }
        public string AddressText { get { return Ip + ":" + Port; } }

        public LocalSendPeer Clone()
        {
            LocalSendPeer p = new LocalSendPeer();
            p.Key = Key; p.Alias = Alias; p.DeviceModel = DeviceModel; p.DeviceType = DeviceType;
            p.Fingerprint = Fingerprint; p.Ip = Ip; p.Port = Port; p.Protocol = Protocol; p.LastSeenTick = LastSeenTick;
            return p;
        }
    }

    public class LocalSendIncoming
    {
        public string SenderAlias;
        public string SenderModel;
        public string SenderDeviceType;
        public string SenderIp;
        public string Preview;
        public List<string> FileNames;
        public int FileCount;
        public long TotalSize;
        public string Text;
    }

    /// <summary>
    /// 兼容 LocalSend 协议 v2 的局域网服务：
    /// - UDP 组播（224.0.0.167:53317）与 HTTP /register 互相发现；
    /// - 作为接收端接受 prepare-upload / upload，把文字消息交给上层同步到剪贴板；
    /// - 作为发送端把剪贴板文字以 LocalSend 文字消息（text/plain .txt）发到附近设备。
    /// 仅使用 HTTP（http 协议），不启用 HTTPS。
    /// </summary>
    public class LocalSendService : IDisposable
    {
        public const int DefaultPort = 53317;
        public const int MaxIncomingBytes = 1024 * 1024;
        public const int MaxPreviewBytes = 16 * 1024;

        private static readonly IPAddress MulticastAddress = IPAddress.Parse("224.0.0.167");

        private readonly string _alias;
        private readonly string _fingerprint;
        private readonly int _preferredPort;
        private readonly bool _enableDiscovery;
        private readonly string _deviceModel;
        private readonly string _deviceType;
        private readonly Action<string> _log;

        private volatile bool _running;
        private int _port;
        private string _lastError;
        private TcpListener _listener;
        private UdpClient _udp;
        private bool _udpMulticast;
        private Thread _acceptThread;
        private readonly ManualResetEvent _stopEvent = new ManualResetEvent(false);
        private readonly object _peersLock = new object();
        private readonly Dictionary<string, LocalSendPeer> _peers = new Dictionary<string, LocalSendPeer>();
        private readonly object _sessionLock = new object();
        private UploadSession _session;
        private int _scanning;
        private int _lastScanTick;

        public Func<LocalSendIncoming, bool> ApproveIncoming;
        public event Action<LocalSendPeer> PeerUpdated;
        public event Action<LocalSendIncoming> TextReceived;

        public string Alias { get { return _alias; } }
        public string Fingerprint { get { return _fingerprint; } }
        public int Port { get { return _port; } }
        public bool IsRunning { get { return _running; } }
        public string LastError { get { return _lastError; } }
        public bool DiscoveryEnabled { get { return _enableDiscovery; } }
        public bool IsScanning { get { return Interlocked.CompareExchange(ref _scanning, 0, 0) != 0; } }

        public LocalSendService(string alias, string fingerprint, int preferredPort, bool enableDiscovery, Action<string> log)
            : this(alias, fingerprint, preferredPort, enableDiscovery, "Windows", "desktop", log)
        {
        }

        static LocalSendService()
        {
            // LocalSend 默认启用 HTTPS（自签名证书），发送时使用 TLS 1.2 并按指纹校验证书
            try { ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol | (SecurityProtocolType)3072 /* Tls12 */; }
            catch { }
        }

        public LocalSendService(string alias, string fingerprint, int preferredPort, bool enableDiscovery, string deviceModel, string deviceType, Action<string> log)
        {
            _alias = string.IsNullOrEmpty(alias) ? Environment.MachineName : alias.Trim();
            _fingerprint = string.IsNullOrEmpty(fingerprint) ? NewFingerprint() : fingerprint;
            _preferredPort = preferredPort;
            _enableDiscovery = enableDiscovery;
            _deviceModel = string.IsNullOrEmpty(deviceModel) ? "Windows" : deviceModel;
            _deviceType = string.IsNullOrEmpty(deviceType) ? "desktop" : deviceType;
            _log = log;
        }

        public static string NewFingerprint()
        {
            return RandomHex(16);
        }

        private static string RandomHex(int bytes)
        {
            byte[] buf = new byte[bytes];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) { rng.GetBytes(buf); }
            StringBuilder sb = new StringBuilder(bytes * 2);
            for (int i = 0; i < buf.Length; i++) sb.Append(buf[i].ToString("x2"));
            return sb.ToString();
        }

        private void Log(string msg)
        {
            Action<string> l = _log;
            if (l != null) { try { l(msg); } catch { } }
        }

        // -----------------------------------------------------------------
        // 生命周期
        // -----------------------------------------------------------------

        public void Start()
        {
            if (_running) return;
            _stopEvent.Reset();
            _lastError = null;

            List<int> candidates = new List<int>();
            if (_preferredPort > 0)
            {
                candidates.Add(_preferredPort);
                if (_preferredPort == DefaultPort)
                {
                    for (int p = DefaultPort + 1; p <= DefaultPort + 20; p++) candidates.Add(p);
                }
            }
            candidates.Add(0);

            TcpListener bound = null;
            for (int i = 0; i < candidates.Count; i++)
            {
                TcpListener l = null;
                try
                {
                    l = new TcpListener(IPAddress.Any, candidates[i]);
                    l.Start();
                    bound = l;
                    break;
                }
                catch
                {
                    if (l != null) { try { l.Stop(); } catch { } }
                }
            }
            if (bound == null)
            {
                _lastError = "无法监听局域网端口";
                Log("localsend tcp bind failed");
                return;
            }
            _listener = bound;
            try { _port = ((IPEndPoint)_listener.LocalEndpoint).Port; } catch { _port = _preferredPort; }
            _running = true;
            _acceptThread = new Thread(AcceptLoop);
            _acceptThread.IsBackground = true;
            _acceptThread.Name = "Oranotes.LocalSend.Accept";
            _acceptThread.Start();
            Log("localsend listening port=" + _port + " alias=" + _alias);

            if (_enableDiscovery)
            {
                try { StartDiscovery(); }
                catch (Exception ex)
                {
                    _lastError = "局域网发现不可用：" + ex.Message;
                    Log("localsend discovery error: " + ex.Message);
                }
            }
        }

        private void StartDiscovery()
        {
            UdpClient u = null;
            try
            {
                u = new UdpClient();
                u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                u.ExclusiveAddressUse = false;
                u.Client.Bind(new IPEndPoint(IPAddress.Any, DefaultPort));
            }
            catch
            {
                if (u != null) { try { u.Close(); } catch { } }
                u = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
            }
            try { u.Client.IOControl((IOControlCode)(-1744830452), new byte[] { 0 }, null); } catch { }
            _udp = u;
            try { _udpMulticast = ((IPEndPoint)u.Client.LocalEndPoint).Port == DefaultPort; } catch { _udpMulticast = false; }

            if (_udpMulticast)
            {
                bool joined = false;
                try
                {
                    foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (ni.OperationalStatus != OperationalStatus.Up) continue;
                        if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                        IPInterfaceProperties props = ni.GetIPProperties();
                        foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                        {
                            if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                            try { _udp.JoinMulticastGroup(MulticastAddress, ua.Address); joined = true; }
                            catch (Exception ex) { Log("udp join " + ua.Address + " failed: " + ex.Message); }
                        }
                    }
                }
                catch { }
                if (!joined)
                {
                    try { _udp.JoinMulticastGroup(MulticastAddress); joined = true; } catch { }
                }
                Log("localsend multicast join=" + joined);
            }

            Thread rt = new Thread(UdpReceiveLoop);
            rt.IsBackground = true;
            rt.Name = "Oranotes.LocalSend.Udp";
            rt.Start();
            Thread at = new Thread(AnnounceLoop);
            at.IsBackground = true;
            at.Name = "Oranotes.LocalSend.Announce";
            at.Start();
        }

        public void Stop()
        {
            if (!_running && _listener == null && _udp == null) return;
            _running = false;
            _stopEvent.Set();
            try { if (_listener != null) _listener.Stop(); } catch { }
            _listener = null;
            try { if (_udp != null) _udp.Close(); } catch { }
            _udp = null;
            lock (_sessionLock) { _session = null; }
            Log("localsend stopped");
        }

        public void Dispose()
        {
            Stop();
            ApproveIncoming = null;
            PeerUpdated = null;
            TextReceived = null;
            try { _stopEvent.Close(); } catch { }
        }

        // -----------------------------------------------------------------
        // 本机信息
        // -----------------------------------------------------------------

        public LsDeviceInfo OurInfo(bool announce)
        {
            LsDeviceInfo i = new LsDeviceInfo();
            i.Alias = _alias;
            i.Version = "2.0";
            i.DeviceModel = _deviceModel;
            i.DeviceType = _deviceType;
            i.Fingerprint = _fingerprint;
            i.Port = _port > 0 ? _port : (_preferredPort > 0 ? _preferredPort : DefaultPort);
            i.Protocol = "http";
            i.Download = false;
            i.Announce = announce;
            return i;
        }

        // -----------------------------------------------------------------
        // 设备表
        // -----------------------------------------------------------------

        private LocalSendPeer UpsertPeer(LsDeviceInfo info, string ip, int port)
        {
            if (info == null) return null;
            if (!string.IsNullOrEmpty(info.Fingerprint) && info.Fingerprint == _fingerprint) return null;
            if (port <= 0) port = info.Port > 0 ? info.Port : DefaultPort;
            string key = !string.IsNullOrEmpty(info.Fingerprint) ? info.Fingerprint : (ip + ":" + port);
            LocalSendPeer p;
            lock (_peersLock)
            {
                if (!_peers.TryGetValue(key, out p))
                {
                    p = new LocalSendPeer();
                    _peers[key] = p;
                }
                p.Key = key;
                string alias = string.IsNullOrEmpty(info.Alias) ? "LocalSend 设备" : info.Alias.Trim();
                if (alias.Length > 40) alias = alias.Substring(0, 40);
                p.Alias = alias;
                p.DeviceModel = info.DeviceModel == null ? "" : info.DeviceModel.Trim();
                p.DeviceType = string.IsNullOrEmpty(info.DeviceType) ? "desktop" : info.DeviceType.Trim().ToLowerInvariant();
                p.Fingerprint = info.Fingerprint ?? "";
                p.Ip = ip;
                p.Port = port;
                p.Protocol = string.IsNullOrEmpty(info.Protocol) ? "http" : info.Protocol.Trim().ToLowerInvariant();
                p.LastSeenTick = Environment.TickCount;
            }
            LocalSendPeer copy = p.Clone();
            Action<LocalSendPeer> h = PeerUpdated;
            if (h != null) { try { h(copy); } catch { } }
            return copy;
        }

        public List<LocalSendPeer> GetPeers()
        {
            List<LocalSendPeer> list = new List<LocalSendPeer>();
            int now = Environment.TickCount;
            lock (_peersLock)
            {
                foreach (KeyValuePair<string, LocalSendPeer> kv in _peers)
                {
                    if (unchecked((uint)(now - kv.Value.LastSeenTick)) > 300000u) continue;
                    list.Add(kv.Value.Clone());
                }
            }
            list.Sort(delegate(LocalSendPeer a, LocalSendPeer b)
            {
                int c = b.LastSeenTick.CompareTo(a.LastSeenTick);
                if (c != 0) return c;
                return string.Compare(a.Alias, b.Alias, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        // -----------------------------------------------------------------
        // 发现：UDP 组播 + HTTP /register
        // -----------------------------------------------------------------

        private void AnnounceLoop()
        {
            // 启动后立即广播，之后定期广播，便于局域网内其他 LocalSend 设备发现本机
            SendAnnouncement();
            while (_running)
            {
                try { if (_stopEvent.WaitOne(12000)) break; } catch { break; }
                if (!_running) break;
                SendAnnouncement();
            }
        }

        public void SendAnnouncement()
        {
            UdpClient u = _udp;
            if (u == null) return;
            byte[] data = Encoding.UTF8.GetBytes(SerializeJson(OurInfo(true)));
            try { u.Send(data, data.Length, new IPEndPoint(MulticastAddress, DefaultPort)); }
            catch (Exception ex) { Log("announce failed: " + ex.Message); }
        }

        private void UdpReceiveLoop()
        {
            while (_running)
            {
                UdpClient u = _udp;
                if (u == null) break;
                try
                {
                    IPEndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = u.Receive(ref ep);
                    if (data == null || data.Length == 0 || data.Length > 16384) continue;
                    LsDeviceInfo info = ParseJson<LsDeviceInfo>(Encoding.UTF8.GetString(data));
                    if (info == null) continue;
                    if (!string.IsNullOrEmpty(info.Fingerprint) && info.Fingerprint == _fingerprint) continue;
                    string ip = NormalizeIp(ep.Address);
                    int port = info.Port > 0 ? info.Port : DefaultPort;
                    UpsertPeer(info, ip, port);
                    if (info.Announce)
                    {
                        Log("udp announce from " + ip + ":" + port + " alias=" + info.Alias + " proto=" + info.Protocol);
                        RespondToAnnouncement(info, ip, port, ep);
                    }
                }
                catch (SocketException)
                {
                    if (!_running) break;
                    Thread.Sleep(40);
                }
                catch (ObjectDisposedException) { break; }
                catch (Exception ex)
                {
                    if (!_running) break;
                    Log("udp error: " + ex.Message);
                    Thread.Sleep(40);
                }
            }
        }

        private void RespondToAnnouncement(LsDeviceInfo info, string ip, int port, IPEndPoint remote)
        {
            bool https = string.Equals(info.Protocol ?? "http", "https", StringComparison.OrdinalIgnoreCase);
            ThreadPool.QueueUserWorkItem(delegate
            {
                LsDeviceInfo resp;
                if (!RegisterWithPeer(ip, port, https, https ? info.Fingerprint : null, https ? 3000 : 2500, out resp))
                {
                    // 注册失败时按协议退回 UDP 单播响应
                    SendUdpInfo(remote);
                }
            });
        }

        private void SendUdpInfo(IPEndPoint remote)
        {
            UdpClient u = _udp;
            if (u == null || remote == null) return;
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(MiniJson.Serialize(InfoToMap(OurInfo(false), true)));
                u.Send(data, data.Length, remote);
            }
            catch { }
        }

        private bool RegisterWithPeer(string ip, int port, bool https, string pinFingerprint, int timeoutMs, out LsDeviceInfo response)
        {
            response = null;
            if (string.IsNullOrEmpty(ip) || port <= 0) return false;
            string url = (https ? "https" : "http") + "://" + HostForUrl(ip) + ":" + port + "/api/localsend/v2/register";
            byte[] body = Encoding.UTF8.GetBytes(SerializeJson(OurInfo(false)));
            int status;
            string respBody;
            if (!HttpRequestEx("POST", url, "application/json", body, timeoutMs, https ? pinFingerprint : null, out status, out respBody)) return false;
            if (status != 200) return false;
            response = ParseJson<LsDeviceInfo>(respBody);
            if (response != null)
            {
                if (string.IsNullOrEmpty(response.Protocol)) response.Protocol = https ? "https" : "http";
                if (response.Port <= 0) response.Port = port;
                if (!string.IsNullOrEmpty(response.Fingerprint) && response.Fingerprint == _fingerprint) return true;
                UpsertPeer(response, ip, port);
                return true;
            }
            return false;
        }

        /// <summary>主动探测指定地址的 LocalSend 设备（手动添加 IP 用）。</summary>
        public bool ProbePeer(string ip, int port, out string error)
        {
            error = null;
            IPAddress addr;
            if (string.IsNullOrEmpty(ip) || !IPAddress.TryParse(ip.Trim(), out addr) || addr.AddressFamily != AddressFamily.InterNetwork)
            {
                error = "请输入正确的 IPv4 地址，例如 192.168.1.23";
                return false;
            }
            if (port <= 0) port = DefaultPort;
            string target = ip.Trim();
            LsDeviceInfo resp;
            if (RegisterWithPeer(target, port, false, null, 1500, out resp)) return true;
            // 官方 LocalSend 默认开启 HTTPS，探测时先接受自签名证书并记录其指纹，后续发送将按指纹固定校验
            if (RegisterWithPeer(target, port, true, "*", 2500, out resp)) return true;
            error = "无法连接到 " + target + ":" + port + "，请确认对方已打开 LocalSend 且与你在同一局域网";
            return false;
        }

        public void Discover(bool scan)
        {
            if (!_running || !_enableDiscovery) return;
            ThreadPool.QueueUserWorkItem(delegate { SendAnnouncement(); });
            if (scan) StartScan();
        }

        private void StartScan()
        {
            int now = Environment.TickCount;
            if (unchecked((uint)(now - _lastScanTick)) < 6000u) return;
            _lastScanTick = now;
            if (Interlocked.CompareExchange(ref _scanning, 1, 0) != 0) return;
            Thread t = new Thread(ScanThread);
            t.IsBackground = true;
            t.Name = "Oranotes.LocalSend.Scan";
            t.Start();
        }

        private void ScanThread()
        {
            try
            {
                Queue<string> targets = new Queue<string>();
                List<IPAddress> locals = GetLocalIPv4();
                for (int i = 0; i < locals.Count; i++)
                {
                    byte[] b = locals[i].GetAddressBytes();
                    for (int host = 1; host <= 254; host++)
                    {
                        if (host == b[3]) continue;
                        targets.Enqueue(b[0] + "." + b[1] + "." + b[2] + "." + host);
                    }
                }
                if (targets.Count == 0) return;
                int workerCount = 8;
                Thread[] workers = new Thread[workerCount];
                for (int w = 0; w < workerCount; w++)
                {
                    Thread wt = new Thread(delegate()
                    {
                        while (_running)
                        {
                            string ip = null;
                            lock (targets)
                            {
                                if (targets.Count > 0) ip = targets.Dequeue();
                            }
                            if (ip == null) break;
                            LsDeviceInfo resp;
                            RegisterWithPeer(ip, DefaultPort, false, null, 350, out resp);
                        }
                    });
                    wt.IsBackground = true;
                    wt.Start();
                    workers[w] = wt;
                }
                for (int w = 0; w < workerCount; w++) { try { workers[w].Join(); } catch { } }
                Log("localsend scan finished peers=" + GetPeers().Count);
            }
            catch (Exception ex) { Log("scan error: " + ex.Message); }
            finally { Interlocked.Exchange(ref _scanning, 0); }
        }

        private static List<IPAddress> GetLocalIPv4()
        {
            // 仅取带默认网关的物理/局域网接口所在的网段做 HTTP 扫描，避免扫描 Docker / WSL / Hyper-V 等虚拟网段
            List<IPAddress> result = new List<IPAddress>();
            List<IPAddress> all = new List<IPAddress>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    IPInterfaceProperties props = ni.GetIPProperties();
                    bool hasGateway = false;
                    try { hasGateway = props.GatewayAddresses.Count > 0; } catch { }
                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        byte[] b = ua.Address.GetAddressBytes();
                        if (b[0] == 169 && b[1] == 254) continue; // 链路本地地址
                        if (!all.Contains(ua.Address)) all.Add(ua.Address);
                        if (hasGateway && !result.Contains(ua.Address)) result.Add(ua.Address);
                    }
                }
            }
            catch { }
            if (result.Count == 0) result = all;
            if (result.Count == 0)
            {
                try { result.Add(IPAddress.Loopback); } catch { }
            }
            return result;
        }

        // -----------------------------------------------------------------
        // 发送：把文字作为 LocalSend 文字消息发送
        // -----------------------------------------------------------------

        /// <summary>通过 LocalSend 协议向指定设备发送一条文字消息。</summary>
        public bool SendText(LocalSendPeer peer, string text, out string error)
        {
            error = null;
            if (peer == null) { error = "请先选择一台设备"; return false; }
            string norm = AppStore.NormalizeText(text);
            if (norm.Length == 0) { error = "没有可发送的文字"; return false; }
            bool https = string.Equals(peer.Protocol ?? "http", "https", StringComparison.OrdinalIgnoreCase);
            string pinFingerprint = https ? peer.Fingerprint : null;
            if (https && string.IsNullOrEmpty(pinFingerprint))
            {
                error = "对方设备缺少证书指纹，无法通过 HTTPS 发送";
                return false;
            }

            string host = (https ? "https" : "http") + "://" + HostForUrl(peer.Ip) + ":" + peer.Port;
            byte[] bytes = Encoding.UTF8.GetBytes(norm);
            string fileId = Guid.NewGuid().ToString("N");
            string fileName = Guid.NewGuid().ToString("D") + ".txt";
            LsFileDto file = new LsFileDto();
            file.Id = fileId;
            file.FileName = fileName;
            file.Size = bytes.Length;
            file.FileType = "text/plain";
            file.Sha256 = Sha256Hex(bytes);
            if (bytes.Length <= MaxPreviewBytes) file.Preview = norm;

            LsPrepareUploadRequest req = new LsPrepareUploadRequest();
            req.Info = OurInfo(false);
            req.Files = new Dictionary<string, LsFileDto>();
            req.Files[fileId] = file;

            int status;
            string respBody;
            string prepUrl = host + "/api/localsend/v2/prepare-upload";
            // 官方 LocalSend 收到文字消息后会显示在接收页，等待用户点击“关闭/收下”才返回 204，因此超时留足 30 秒
            if (!HttpRequestEx("POST", prepUrl, "application/json", Encoding.UTF8.GetBytes(SerializeJson(req)), 30000, pinFingerprint, out status, out respBody))
            {
                error = "无法连接到「" + peer.Alias + "」，或等待对方收下超时";
                return false;
            }
            if (status == 204)
            {
                PeerUpdatedTouch(peer);
                Log("send ok (message accepted directly) to " + peer.AddressText + " alias=" + peer.Alias + " len=" + norm.Length);
                return true;
            }
            if (status != 200)
            {
                error = MapSendError(status);
                Log("send prepare rejected status=" + status + " body=" + respBody);
                return false;
            }

            LsPrepareUploadResponse pr = ParseJson<LsPrepareUploadResponse>(respBody);
            string token = null;
            if (pr == null || pr.Files == null || string.IsNullOrEmpty(pr.SessionId) || !pr.Files.TryGetValue(fileId, out token) || string.IsNullOrEmpty(token))
            {
                error = "对方返回了无法识别的响应";
                return false;
            }

            string uploadUrl = host + "/api/localsend/v2/upload?sessionId=" + Uri.EscapeDataString(pr.SessionId)
                + "&fileId=" + Uri.EscapeDataString(fileId) + "&token=" + Uri.EscapeDataString(token);
            int upStatus;
            string upBody;
            if (!HttpRequestEx("POST", uploadUrl, "application/octet-stream", bytes, 15000, pinFingerprint, out upStatus, out upBody) || upStatus != 200)
            {
                CancelSession(host, pr.SessionId, pinFingerprint);
                if (upStatus == 422) error = "发送校验失败：传输内容不一致";
                else if (upStatus == 403) error = "对方拒绝了这次传输";
                else if (upStatus == 409) error = "对方正忙（另一个传输进行中）";
                else error = "发送中断，请检查网络后重试";
                return false;
            }
            PeerUpdatedTouch(peer);
            Log("send ok to " + peer.AddressText + " alias=" + peer.Alias + " len=" + norm.Length);
            return true;
        }

        private void PeerUpdatedTouch(LocalSendPeer peer)
        {
            lock (_peersLock)
            {
                LocalSendPeer p;
                if (_peers.TryGetValue(peer.Key, out p)) p.LastSeenTick = Environment.TickCount;
            }
        }

        private static string MapSendError(int status)
        {
            switch (status)
            {
                case 401: return "对方设置了 PIN 或 PIN 不正确，无法发送";
                case 403: return "对方拒绝了接收";
                case 409: return "对方正忙（另一个传输进行中），请稍后再试";
                case 429: return "对方接收请求过多，请稍后再试";
                case 400: return "对方无法识别发送请求";
                default: return "发送失败（HTTP " + status + "）";
            }
        }

        private void CancelSession(string host, string sessionId, string pinFingerprint)
        {
            if (host == null || string.IsNullOrEmpty(sessionId)) return;
            int st; string body;
            HttpRequestEx("POST", host + "/api/localsend/v2/cancel?sessionId=" + Uri.EscapeDataString(sessionId), null, null, 1500, pinFingerprint, out st, out body);
        }

        // -----------------------------------------------------------------
        // HTTP 服务端（接收端）
        // -----------------------------------------------------------------

        private class SessionFile
        {
            public LsFileDto Meta;
            public string Token;
            public byte[] Data;
        }

        private class UploadSession
        {
            public string Id;
            public string RemoteIp;
            public int CreatedTick;
            public List<string> Order = new List<string>();
            public Dictionary<string, SessionFile> Files = new Dictionary<string, SessionFile>();
            public string SenderAlias = "";
            public string SenderModel = "";
            public string SenderDeviceType = "";
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                TcpClient client = null;
                try
                {
                    TcpListener l = _listener;
                    if (l == null) break;
                    client = l.AcceptTcpClient();
                }
                catch
                {
                    if (!_running) break;
                    Thread.Sleep(40);
                    continue;
                }
                TcpClient c = client;
                ThreadPool.QueueUserWorkItem(delegate { HandleClient(c); });
            }
        }

        private void HandleClient(TcpClient client)
        {
            try
            {
                client.ReceiveTimeout = 12000;
                client.SendTimeout = 12000;
                client.NoDelay = true;
                NetworkStream ns = client.GetStream();
                HttpReader rd = new HttpReader(ns);
                string reqLine = rd.ReadLine();
                if (string.IsNullOrEmpty(reqLine)) return;
                string[] parts = reqLine.Split(' ');
                if (parts.Length < 2) { WriteResponse(ns, 400, null, null); return; }
                string method = parts[0].ToUpperInvariant();
                string path;
                Dictionary<string, string> query;
                SplitTarget(parts[1], out path, out query);
                Dictionary<string, string> headers = ReadHeaders(rd);
                if (headers == null) { WriteResponse(ns, 400, null, null); return; }

                string expect;
                if (headers.TryGetValue("expect", out expect) && expect != null && expect.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    WriteRaw(ns, "HTTP/1.1 100 Continue\r\n\r\n");
                }

                string remoteIp = "0.0.0.0";
                try { remoteIp = NormalizeIp(((IPEndPoint)client.Client.RemoteEndPoint).Address); } catch { }

                if (path == "/api/localsend/v2/register")
                {
                    if (method != "POST") { WriteResponse(ns, 405, null, null); return; }
                    HandleRegister(ns, rd, headers, remoteIp);
                }
                else if (path == "/api/localsend/v2/info")
                {
                    if (method != "GET") { WriteResponse(ns, 405, null, null); return; }
                    WriteJson(ns, 200, OurInfo(false));
                }
                else if (path == "/api/localsend/v2/prepare-upload")
                {
                    if (method != "POST") { WriteResponse(ns, 405, null, null); return; }
                    HandlePrepareUpload(ns, rd, headers, remoteIp);
                }
                else if (path == "/api/localsend/v2/upload")
                {
                    if (method != "POST") { WriteResponse(ns, 405, null, null); return; }
                    HandleUpload(ns, rd, headers, query, remoteIp);
                }
                else if (path == "/api/localsend/v2/cancel")
                {
                    if (method != "POST") { WriteResponse(ns, 405, null, null); return; }
                    HandleCancel(ns, query);
                }
                else
                {
                    WriteResponse(ns, 404, null, null);
                }
            }
            catch (Exception ex)
            {
                Log("http handler error: " + ex.Message);
            }
            finally
            {
                try { client.Close(); } catch { }
            }
        }

        private void HandleRegister(NetworkStream ns, HttpReader rd, Dictionary<string, string> headers, string remoteIp)
        {
            bool tooLarge;
            byte[] body = ReadBody(rd, headers, 65536, out tooLarge);
            if (tooLarge || body == null) { WriteResponse(ns, 400, null, null); return; }
            LsDeviceInfo info = ParseJson<LsDeviceInfo>(Encoding.UTF8.GetString(body));
            if (info == null) { WriteResponse(ns, 400, null, null); return; }
            if (!string.IsNullOrEmpty(info.Fingerprint) && info.Fingerprint != _fingerprint)
            {
                int port = info.Port > 0 ? info.Port : DefaultPort;
                UpsertPeer(info, remoteIp, port);
                Log("register from " + remoteIp + ":" + port + " alias=" + info.Alias);
            }
            WriteJson(ns, 200, OurInfo(false));
        }

        private void HandlePrepareUpload(NetworkStream ns, HttpReader rd, Dictionary<string, string> headers, string remoteIp)
        {
            bool tooLarge;
            byte[] body = ReadBody(rd, headers, MaxIncomingBytes, out tooLarge);
            if (tooLarge) { WriteResponse(ns, 400, null, null); return; }
            if (body == null) { WriteResponse(ns, 400, null, null); return; }
            LsPrepareUploadRequest req = ParseJson<LsPrepareUploadRequest>(Encoding.UTF8.GetString(body));
            if (req == null || req.Info == null || req.Files == null || req.Files.Count == 0)
            {
                WriteResponse(ns, 400, null, null);
                return;
            }
            if (!string.IsNullOrEmpty(req.Info.Fingerprint) && req.Info.Fingerprint != _fingerprint)
            {
                int p = req.Info.Port > 0 ? req.Info.Port : DefaultPort;
                UpsertPeer(req.Info, remoteIp, p);
            }

            // 只接收文字：二进制文件 / 过多文件直接拒绝
            if (req.Files.Count > 20)
            {
                Log("prepare rejected: too many files");
                WriteResponse(ns, 403, null, null);
                return;
            }
            long total = 0;
            List<LsFileDto> files = new List<LsFileDto>();
            foreach (KeyValuePair<string, LsFileDto> kv in req.Files)
            {
                LsFileDto f = kv.Value;
                if (f == null || !IsTextFile(f) || f.Size < 0 || f.Size > MaxIncomingBytes)
                {
                    Log("prepare rejected: non-text or oversized file " + (f != null ? f.FileName : "null"));
                    WriteResponse(ns, 403, null, null);
                    return;
                }
                if (string.IsNullOrEmpty(f.Id)) f.Id = kv.Key;
                if (string.IsNullOrEmpty(f.Id)) f.Id = Guid.NewGuid().ToString("N");
                total += f.Size;
                if (total > MaxIncomingBytes)
                {
                    Log("prepare rejected: total too large");
                    WriteResponse(ns, 403, null, null);
                    return;
                }
                files.Add(f);
            }
            if (files.Count == 0) { WriteResponse(ns, 400, null, null); return; }

            string alias = string.IsNullOrEmpty(req.Info.Alias) ? "LocalSend 设备" : req.Info.Alias.Trim();
            if (alias.Length > 40) alias = alias.Substring(0, 40);
            LocalSendIncoming inc = new LocalSendIncoming();
            inc.SenderAlias = alias;
            inc.SenderModel = req.Info.DeviceModel ?? "";
            inc.SenderDeviceType = req.Info.DeviceType ?? "";
            inc.SenderIp = remoteIp;
            inc.FileCount = files.Count;
            inc.TotalSize = total;
            inc.FileNames = new List<string>();
            StringBuilder pv = new StringBuilder();
            for (int i = 0; i < files.Count; i++)
            {
                LsFileDto f = files[i];
                if (!string.IsNullOrEmpty(f.FileName)) inc.FileNames.Add(f.FileName);
                string piece = f.Preview;
                if (string.IsNullOrEmpty(piece))
                {
                    // 官方 LocalSend 对超过 16 KiB 的长文本不附带预览，这里给出可读说明
                    piece = "长文本 " + FormatSize(f.Size) + "（" + (string.IsNullOrEmpty(f.FileName) ? "text.txt" : f.FileName) + "）\n收下后将解码为文字并复制到剪贴板";
                }
                if (piece.Length > 0)
                {
                    if (pv.Length > 0) pv.Append("\n\n");
                    pv.Append(piece);
                }
            }
            string preview = pv.ToString();
            if (preview.Length > 4000) preview = preview.Substring(0, 4000);
            inc.Preview = preview;

            Func<LocalSendIncoming, bool> approve = ApproveIncoming;
            bool accepted = true;
            if (approve != null)
            {
                try { accepted = approve(inc); }
                catch (Exception ex) { Log("approve error: " + ex.Message); accepted = false; }
            }
            if (!accepted)
            {
                Log("prepare rejected by user from " + alias);
                WriteResponse(ns, 403, null, null);
                return;
            }

            LsPrepareUploadResponse resp = null;
            UploadSession created = null;
            bool busy = false;
            lock (_sessionLock)
            {
                int now = Environment.TickCount;
                if (_session != null)
                {
                    if (unchecked((uint)(now - _session.CreatedTick)) > 30000u) _session = null;
                    else busy = true;
                }
                if (!busy)
                {
                    UploadSession s = new UploadSession();
                    s.Id = RandomHex(16);
                    s.RemoteIp = remoteIp;
                    s.CreatedTick = now;
                    s.SenderAlias = alias;
                    s.SenderModel = inc.SenderModel;
                    s.SenderDeviceType = inc.SenderDeviceType;
                    resp = new LsPrepareUploadResponse();
                    resp.SessionId = s.Id;
                    resp.Files = new Dictionary<string, string>();
                    for (int i = 0; i < files.Count; i++)
                    {
                        LsFileDto f = files[i];
                        SessionFile sf = new SessionFile();
                        string fid = f.Id;
                        if (s.Files.ContainsKey(fid)) fid = fid + "-" + i;
                        f.Id = fid;
                        sf.Meta = f;
                        sf.Token = RandomHex(16);
                        s.Files[fid] = sf;
                        s.Order.Add(fid);
                        resp.Files[fid] = sf.Token;
                    }
                    _session = s;
                    created = s;
                }
            }
            if (busy)
            {
                Log("prepare rejected: another session active");
                WriteResponse(ns, 409, null, null);
                return;
            }
            if (!WriteJson(ns, 200, resp))
            {
                // 发送方在确认期间已断开：不保留空会话，避免阻塞后续传输
                lock (_sessionLock) { if (_session == created) _session = null; }
                Log("prepare response failed; session released");
                return;
            }
            Log("prepare accepted session=" + created.Id + " from=" + alias + " files=" + files.Count + " bytes=" + total);
        }

        private void HandleUpload(NetworkStream ns, HttpReader rd, Dictionary<string, string> headers, Dictionary<string, string> query, string remoteIp)
        {
            string sessionId = QueryValue(query, "sessionId");
            string fileId = QueryValue(query, "fileId");
            string token = QueryValue(query, "token");
            if (string.IsNullOrEmpty(sessionId) || string.IsNullOrEmpty(fileId) || string.IsNullOrEmpty(token))
            {
                WriteResponse(ns, 400, null, null);
                return;
            }

            int expected = -1;
            string expectedSha = null;
            bool authOk = false;
            bool otherSession = false;
            lock (_sessionLock)
            {
                UploadSession s = _session;
                if (s == null) { otherSession = false; }
                else if (s.Id != sessionId) otherSession = true;
                else
                {
                    SessionFile sf;
                    if (s.Files.TryGetValue(fileId, out sf) && s.RemoteIp == remoteIp && sf.Token == token)
                    {
                        expected = (int)sf.Meta.Size;
                        expectedSha = sf.Meta.Sha256;
                        authOk = true;
                    }
                }
            }
            if (!authOk)
            {
                WriteResponse(ns, otherSession ? 409 : 403, null, null);
                return;
            }

            bool tooLarge;
            byte[] body = ReadBody(rd, headers, MaxIncomingBytes, out tooLarge);
            if (tooLarge) { WriteResponse(ns, 400, null, null); return; }
            if (body == null) { WriteResponse(ns, 400, null, null); return; }

            if (expected >= 0 && body.Length != expected)
            {
                Log("upload size mismatch expected=" + expected + " got=" + body.Length);
                WriteResponse(ns, 422, null, null);
                return;
            }
            if (!string.IsNullOrEmpty(expectedSha))
            {
                string actual = Sha256Hex(body);
                if (!string.Equals(actual, expectedSha.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    Log("upload sha256 mismatch file=" + fileId);
                    WriteResponse(ns, 422, null, null);
                    return;
                }
            }

            UploadSession deliver = null;
            int code = 200;
            lock (_sessionLock)
            {
                UploadSession s = _session;
                if (s == null || s.Id != sessionId) code = 409;
                else
                {
                    SessionFile sf;
                    if (!s.Files.TryGetValue(fileId, out sf) || s.RemoteIp != remoteIp || sf.Token != token) code = 403;
                    else
                    {
                        sf.Data = body;
                        bool allDone = true;
                        for (int i = 0; i < s.Order.Count; i++)
                        {
                            SessionFile x;
                            if (s.Files.TryGetValue(s.Order[i], out x) && x.Data == null) { allDone = false; break; }
                        }
                        if (allDone)
                        {
                            deliver = s;
                            _session = null;
                        }
                    }
                }
            }
            WriteResponse(ns, code, null, null);
            if (deliver != null) DeliverSession(deliver);
        }

        private void HandleCancel(NetworkStream ns, Dictionary<string, string> query)
        {
            string sessionId = QueryValue(query, "sessionId");
            lock (_sessionLock)
            {
                if (_session != null && (string.IsNullOrEmpty(sessionId) || _session.Id == sessionId))
                {
                    _session = null;
                    Log("session cancelled " + sessionId);
                }
            }
            WriteResponse(ns, 200, null, null);
        }

        private void DeliverSession(UploadSession s)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < s.Order.Count; i++)
                {
                    SessionFile sf = s.Files[s.Order[i]];
                    string txt = DecodeUtf8(sf.Data);
                    if (txt.Length == 0) continue;
                    if (sb.Length > 0) sb.Append("\n\n");
                    sb.Append(txt);
                }
                string text = sb.ToString();
                if (text.Length == 0) return;
                LocalSendIncoming inc = new LocalSendIncoming();
                inc.SenderAlias = s.SenderAlias;
                inc.SenderModel = s.SenderModel;
                inc.SenderDeviceType = s.SenderDeviceType;
                inc.SenderIp = s.RemoteIp;
                inc.Text = text;
                inc.FileCount = s.Order.Count;
                Log("received text from " + s.SenderAlias + " len=" + text.Length);
                Action<LocalSendIncoming> h = TextReceived;
                if (h != null)
                {
                    try { h(inc); }
                    catch (Exception ex) { Log("text delivery error: " + ex.Message); }
                }
            }
            catch (Exception ex) { Log("deliver error: " + ex.Message); }
        }

        // -----------------------------------------------------------------
        // HTTP 辅助
        // -----------------------------------------------------------------

        internal static bool IsTextFile(LsFileDto f)
        {
            if (f == null) return false;
            string t = (f.FileType ?? "").Trim().ToLowerInvariant();
            int semi = t.IndexOf(';');
            if (semi >= 0) t = t.Substring(0, semi).Trim();
            if (t.StartsWith("text/") || t == "text") return true;
            if (t.Length == 0 || t == "application/octet-stream")
            {
                string n = (f.FileName ?? "").Trim().ToLowerInvariant();
                return n.EndsWith(".txt") || n.EndsWith(".md") || n.EndsWith(".url") || n.EndsWith(".csv") || n.EndsWith(".json");
            }
            return false;
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " MB";
        }

        private static string DecodeUtf8(byte[] data)
        {
            if (data == null || data.Length == 0) return "";
            int offset = 0;
            if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF) offset = 3;
            try { return new UTF8Encoding(false, false).GetString(data, offset, data.Length - offset); }
            catch { return ""; }
        }

        internal static string Sha256Hex(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data ?? new byte[0]);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static string NormalizeIp(IPAddress addr)
        {
            if (addr == null) return "";
            if (addr.IsIPv4MappedToIPv6) addr = addr.MapToIPv4();
            return addr.ToString();
        }

        private static string HostForUrl(string ip)
        {
            if (ip == null) return "";
            if (ip.IndexOf(':') >= 0) return "[" + ip + "]";
            return ip;
        }

        internal static string SerializeJson<T>(T obj)
        {
            return SerializeJsonObject((object)obj);
        }

        private static string SerializeJsonObject(object obj)
        {
            if (obj is LsDeviceInfo) return MiniJson.Serialize(InfoToMap((LsDeviceInfo)obj, ((LsDeviceInfo)obj).Announce));
            if (obj is LsPrepareUploadRequest) return MiniJson.Serialize(PrepareRequestToMap((LsPrepareUploadRequest)obj));
            if (obj is LsPrepareUploadResponse) return MiniJson.Serialize(PrepareResponseToMap((LsPrepareUploadResponse)obj));
            return "{}";
        }

        internal static T ParseJson<T>(string json) where T : class
        {
            try
            {
                object root = MiniJson.Parse(json);
                if (typeof(T) == typeof(LsDeviceInfo)) return (T)(object)InfoFromMap(root);
                if (typeof(T) == typeof(LsPrepareUploadRequest)) return (T)(object)PrepareRequestFromMap(root);
                if (typeof(T) == typeof(LsPrepareUploadResponse)) return (T)(object)PrepareResponseFromMap(root);
                return null;
            }
            catch { return null; }
        }

        private static Dictionary<string, object> InfoToMap(LsDeviceInfo i, bool includeAnnounce)
        {
            Dictionary<string, object> m = new Dictionary<string, object>();
            m["alias"] = i.Alias ?? "";
            m["version"] = string.IsNullOrEmpty(i.Version) ? "2.0" : i.Version;
            if (i.DeviceModel != null) m["deviceModel"] = i.DeviceModel;
            if (!string.IsNullOrEmpty(i.DeviceType)) m["deviceType"] = i.DeviceType;
            m["fingerprint"] = i.Fingerprint ?? "";
            m["port"] = (long)i.Port;
            m["protocol"] = string.IsNullOrEmpty(i.Protocol) ? "http" : i.Protocol;
            m["download"] = i.Download;
            if (i.Announce) m["announce"] = true;
            else if (includeAnnounce) m["announce"] = false;
            return m;
        }

        private static LsDeviceInfo InfoFromMap(object root)
        {
            Dictionary<string, object> m = root as Dictionary<string, object>;
            if (m == null) return null;
            string alias;
            if (!MiniJson.TryString(m, "alias", out alias) || alias == null) return null;
            LsDeviceInfo i = new LsDeviceInfo();
            i.Alias = alias;
            i.Version = MiniJson.GetString(m, "version", "2.0");
            i.DeviceModel = MiniJson.GetString(m, "deviceModel", null);
            i.DeviceType = MiniJson.GetString(m, "deviceType", null);
            i.Fingerprint = MiniJson.GetString(m, "fingerprint", "");
            i.Port = (int)MiniJson.GetLong(m, "port", 0);
            i.Protocol = MiniJson.GetString(m, "protocol", "http");
            i.Download = MiniJson.GetBool(m, "download", false);
            i.Announce = MiniJson.GetBool(m, "announce", false);
            return i;
        }

        private static Dictionary<string, object> FileToMap(LsFileDto f)
        {
            Dictionary<string, object> m = new Dictionary<string, object>();
            m["id"] = f.Id ?? "";
            m["fileName"] = f.FileName ?? "";
            m["size"] = f.Size;
            m["fileType"] = f.FileType ?? "application/octet-stream";
            if (!string.IsNullOrEmpty(f.Sha256)) m["sha256"] = f.Sha256;
            if (f.Preview != null) m["preview"] = f.Preview;
            return m;
        }

        private static LsFileDto FileFromMap(string key, object value)
        {
            Dictionary<string, object> m = value as Dictionary<string, object>;
            if (m == null) return null;
            string fileName;
            if (!MiniJson.TryString(m, "fileName", out fileName) || string.IsNullOrEmpty(fileName)) return null;
            object sizeObj;
            if (!m.TryGetValue("size", out sizeObj) || !(sizeObj is long || sizeObj is double)) return null;
            LsFileDto f = new LsFileDto();
            f.Id = MiniJson.GetString(m, "id", key);
            if (string.IsNullOrEmpty(f.Id)) f.Id = key;
            f.FileName = fileName;
            f.Size = sizeObj is long ? (long)sizeObj : (long)(double)sizeObj;
            f.FileType = MiniJson.GetString(m, "fileType", "");
            f.Sha256 = MiniJson.GetString(m, "sha256", null);
            if (string.IsNullOrEmpty(f.Sha256)) f.Sha256 = MiniJson.GetString(m, "hash", null);
            f.Preview = MiniJson.GetString(m, "preview", null);
            return f;
        }

        private static Dictionary<string, object> PrepareRequestToMap(LsPrepareUploadRequest req)
        {
            Dictionary<string, object> m = new Dictionary<string, object>();
            m["info"] = InfoToMap(req.Info ?? new LsDeviceInfo(), false);
            Dictionary<string, object> files = new Dictionary<string, object>();
            if (req.Files != null)
            {
                foreach (KeyValuePair<string, LsFileDto> kv in req.Files)
                {
                    if (kv.Value == null) continue;
                    files[kv.Key] = FileToMap(kv.Value);
                }
            }
            m["files"] = files;
            return m;
        }

        private static LsPrepareUploadRequest PrepareRequestFromMap(object root)
        {
            Dictionary<string, object> m = root as Dictionary<string, object>;
            if (m == null) return null;
            object infoObj, filesObj;
            if (!m.TryGetValue("info", out infoObj) || !m.TryGetValue("files", out filesObj)) return null;
            LsDeviceInfo info = InfoFromMap(infoObj);
            if (info == null) return null;
            Dictionary<string, object> filesMap = filesObj as Dictionary<string, object>;
            if (filesMap == null) return null;
            LsPrepareUploadRequest req = new LsPrepareUploadRequest();
            req.Info = info;
            req.Files = new Dictionary<string, LsFileDto>();
            foreach (KeyValuePair<string, object> kv in filesMap)
            {
                LsFileDto f = FileFromMap(kv.Key, kv.Value);
                if (f == null) return null;
                req.Files[kv.Key] = f;
            }
            return req;
        }

        private static Dictionary<string, object> PrepareResponseToMap(LsPrepareUploadResponse resp)
        {
            Dictionary<string, object> m = new Dictionary<string, object>();
            m["sessionId"] = resp.SessionId ?? "";
            Dictionary<string, object> files = new Dictionary<string, object>();
            if (resp.Files != null)
            {
                foreach (KeyValuePair<string, string> kv in resp.Files) files[kv.Key] = kv.Value ?? "";
            }
            m["files"] = files;
            return m;
        }

        private static LsPrepareUploadResponse PrepareResponseFromMap(object root)
        {
            Dictionary<string, object> m = root as Dictionary<string, object>;
            if (m == null) return null;
            string sessionId;
            if (!MiniJson.TryString(m, "sessionId", out sessionId) || string.IsNullOrEmpty(sessionId)) return null;
            object filesObj;
            if (!m.TryGetValue("files", out filesObj)) return null;
            Dictionary<string, object> filesMap = filesObj as Dictionary<string, object>;
            if (filesMap == null) return null;
            LsPrepareUploadResponse resp = new LsPrepareUploadResponse();
            resp.SessionId = sessionId;
            resp.Files = new Dictionary<string, string>();
            foreach (KeyValuePair<string, object> kv in filesMap)
            {
                string token = kv.Value as string;
                if (token != null) resp.Files[kv.Key] = token;
            }
            return resp;
        }

        /// <summary>极简 JSON 读写器，保证 LocalSend 协议要求的 JSON 对象映射格式（而非 DataContract 的键值数组）。</summary>
        internal static class MiniJson
        {
            public static string Serialize(object value)
            {
                StringBuilder sb = new StringBuilder();
                WriteValue(sb, value);
                return sb.ToString();
            }

            private static void WriteValue(StringBuilder sb, object value)
            {
                if (value == null) { sb.Append("null"); return; }
                string s = value as string;
                if (s != null) { WriteString(sb, s); return; }
                if (value is bool) { sb.Append(((bool)value) ? "true" : "false"); return; }
                if (value is int || value is long) { sb.Append(Convert.ToInt64(value).ToString(System.Globalization.CultureInfo.InvariantCulture)); return; }
                if (value is double || value is float || value is decimal)
                {
                    sb.Append(Convert.ToDouble(value).ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                    return;
                }
                Dictionary<string, object> map = value as Dictionary<string, object>;
                if (map != null)
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (KeyValuePair<string, object> kv in map)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        WriteString(sb, kv.Key);
                        sb.Append(':');
                        WriteValue(sb, kv.Value);
                    }
                    sb.Append('}');
                    return;
                }
                List<object> list = value as List<object>;
                if (list != null)
                {
                    sb.Append('[');
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        WriteValue(sb, list[i]);
                    }
                    sb.Append(']');
                    return;
                }
                WriteString(sb, value.ToString());
            }

            private static void WriteString(StringBuilder sb, string s)
            {
                sb.Append('"');
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\b': sb.Append("\\b"); break;
                        case '\f': sb.Append("\\f"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < 0x20 || c == '\u2028' || c == '\u2029')
                                sb.Append("\\u").Append(((int)c).ToString("x4"));
                            else
                                sb.Append(c);
                            break;
                    }
                }
                sb.Append('"');
            }

            public static object Parse(string json)
            {
                if (string.IsNullOrEmpty(json)) throw new FormatException("empty json");
                int pos = 0;
                if (json[0] == '\uFEFF') pos = 1;
                object val = ParseValue(json, ref pos, 0);
                SkipWs(json, ref pos);
                if (pos != json.Length) throw new FormatException("trailing characters");
                return val;
            }

            private static void SkipWs(string s, ref int pos)
            {
                while (pos < s.Length && (s[pos] == ' ' || s[pos] == '\t' || s[pos] == '\r' || s[pos] == '\n')) pos++;
            }

            private static object ParseValue(string s, ref int pos, int depth)
            {
                if (depth > 64) throw new FormatException("too deep");
                SkipWs(s, ref pos);
                if (pos >= s.Length) throw new FormatException("unexpected end");
                char c = s[pos];
                if (c == '{') return ParseObject(s, ref pos, depth + 1);
                if (c == '[') return ParseArray(s, ref pos, depth + 1);
                if (c == '"') return ParseString(s, ref pos);
                if (c == 't') { Expect(s, ref pos, "true"); return true; }
                if (c == 'f') { Expect(s, ref pos, "false"); return false; }
                if (c == 'n') { Expect(s, ref pos, "null"); return null; }
                if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber(s, ref pos);
                throw new FormatException("unexpected character");
            }

            private static void Expect(string s, ref int pos, string lit)
            {
                if (pos + lit.Length > s.Length || string.CompareOrdinal(s, pos, lit, 0, lit.Length) != 0) throw new FormatException("bad literal");
                pos += lit.Length;
            }

            private static Dictionary<string, object> ParseObject(string s, ref int pos, int depth)
            {
                Dictionary<string, object> map = new Dictionary<string, object>();
                pos++; // {
                SkipWs(s, ref pos);
                if (pos < s.Length && s[pos] == '}') { pos++; return map; }
                while (true)
                {
                    SkipWs(s, ref pos);
                    if (pos >= s.Length || s[pos] != '"') throw new FormatException("expected key");
                    string key = ParseString(s, ref pos);
                    SkipWs(s, ref pos);
                    if (pos >= s.Length || s[pos] != ':') throw new FormatException("expected colon");
                    pos++;
                    map[key] = ParseValue(s, ref pos, depth);
                    SkipWs(s, ref pos);
                    if (pos >= s.Length) throw new FormatException("unterminated object");
                    if (s[pos] == ',') { pos++; continue; }
                    if (s[pos] == '}') { pos++; return map; }
                    throw new FormatException("expected comma or brace");
                }
            }

            private static List<object> ParseArray(string s, ref int pos, int depth)
            {
                List<object> list = new List<object>();
                pos++; // [
                SkipWs(s, ref pos);
                if (pos < s.Length && s[pos] == ']') { pos++; return list; }
                while (true)
                {
                    list.Add(ParseValue(s, ref pos, depth));
                    SkipWs(s, ref pos);
                    if (pos >= s.Length) throw new FormatException("unterminated array");
                    if (s[pos] == ',') { pos++; continue; }
                    if (s[pos] == ']') { pos++; return list; }
                    throw new FormatException("expected comma or bracket");
                }
            }

            private static string ParseString(string s, ref int pos)
            {
                StringBuilder sb = new StringBuilder();
                pos++; // "
                while (true)
                {
                    if (pos >= s.Length) throw new FormatException("unterminated string");
                    char c = s[pos++];
                    if (c == '"') return sb.ToString();
                    if (c < 0x20) throw new FormatException("control char in string");
                    if (c != '\\') { sb.Append(c); continue; }
                    if (pos >= s.Length) throw new FormatException("bad escape");
                    char e = s[pos++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (pos + 4 > s.Length) throw new FormatException("bad unicode escape");
                            int code;
                            if (!int.TryParse(s.Substring(pos, 4), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out code))
                                throw new FormatException("bad unicode escape");
                            sb.Append((char)code);
                            pos += 4;
                            break;
                        default: throw new FormatException("bad escape");
                    }
                }
            }

            private static object ParseNumber(string s, ref int pos)
            {
                int start = pos;
                bool isFloat = false;
                if (s[pos] == '-') pos++;
                while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9') pos++;
                if (pos < s.Length && s[pos] == '.') { isFloat = true; pos++; while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9') pos++; }
                if (pos < s.Length && (s[pos] == 'e' || s[pos] == 'E'))
                {
                    isFloat = true; pos++;
                    if (pos < s.Length && (s[pos] == '+' || s[pos] == '-')) pos++;
                    while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9') pos++;
                }
                string num = s.Substring(start, pos - start);
                if (!isFloat)
                {
                    long lv;
                    if (long.TryParse(num, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out lv)) return lv;
                }
                return double.Parse(num, System.Globalization.CultureInfo.InvariantCulture);
            }

            public static bool TryString(Dictionary<string, object> map, string key, out string value)
            {
                value = null;
                object o;
                if (map == null || !map.TryGetValue(key, out o)) return false;
                value = o as string;
                return value != null;
            }

            public static string GetString(Dictionary<string, object> map, string key, string fallback)
            {
                string v;
                if (TryString(map, key, out v)) return v;
                return fallback;
            }

            public static long GetLong(Dictionary<string, object> map, string key, long fallback)
            {
                object o;
                if (map == null || !map.TryGetValue(key, out o) || o == null) return fallback;
                if (o is long) return (long)o;
                if (o is double) return (long)(double)o;
                return fallback;
            }

            public static bool GetBool(Dictionary<string, object> map, string key, bool fallback)
            {
                object o;
                if (map == null || !map.TryGetValue(key, out o) || !(o is bool)) return fallback;
                return (bool)o;
            }
        }

        internal static bool HttpRequest(string method, string url, string contentType, byte[] body, int timeoutMs, out int status, out string responseBody)
        {
            return HttpRequestEx(method, url, contentType, body, timeoutMs, null, out status, out responseBody);
        }

        /// <summary>
        /// 发起 HTTP/HTTPS 请求。HTTPS 时按 LocalSend 规范用对端证书的 SHA-256 指纹（pinFingerprint）固定校验；
        /// pinFingerprint 为 "*" 表示仅用于首次探测，接受任意自签名证书。
        /// </summary>
        internal static bool HttpRequestEx(string method, string url, string contentType, byte[] body, int timeoutMs, string pinFingerprint, out int status, out string responseBody)
        {
            status = 0;
            responseBody = "";
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = method;
                req.Proxy = null;
                req.KeepAlive = false;
                req.AllowAutoRedirect = false;
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.ServicePoint.Expect100Continue = false;
                req.AutomaticDecompression = DecompressionMethods.None;
                bool https = url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                if (https)
                {
                    string pin = pinFingerprint;
                    req.ServerCertificateValidationCallback = delegate(object sender, X509Certificate certificate, X509Chain chain, SslPolicyErrors errors)
                    {
                        if (pin == "*") return true;
                        if (certificate == null || string.IsNullOrEmpty(pin)) return false;
                        try
                        {
                            string actual = Sha256Hex(certificate.GetRawCertData());
                            return string.Equals(actual, pin.Replace(":", "").Trim(), StringComparison.OrdinalIgnoreCase);
                        }
                        catch { return false; }
                    };
                }
                if (contentType != null) req.ContentType = contentType;
                if (body != null)
                {
                    req.ContentLength = body.Length;
                    using (Stream rs = req.GetRequestStream()) { rs.Write(body, 0, body.Length); }
                }
                else if (method == "POST")
                {
                    req.ContentLength = 0;
                }
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    status = (int)resp.StatusCode;
                    ReadResponseText(resp, out responseBody);
                    return true;
                }
            }
            catch (WebException ex)
            {
                HttpWebResponse resp = ex.Response as HttpWebResponse;
                if (resp != null)
                {
                    try
                    {
                        status = (int)resp.StatusCode;
                        ReadResponseText(resp, out responseBody);
                    }
                    catch { }
                    try { resp.Close(); } catch { }
                    // 收到了 HTTP 响应（即使是 4xx/5xx），返回 true，由调用方按状态码处理
                    return true;
                }
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void ReadResponseText(HttpWebResponse resp, out string text)
        {
            text = "";
            try
            {
                using (Stream s = resp.GetResponseStream())
                {
                    if (s == null) return;
                    using (StreamReader sr = new StreamReader(s, Encoding.UTF8)) { text = sr.ReadToEnd(); }
                }
            }
            catch { }
        }

        private static void SplitTarget(string target, out string path, out Dictionary<string, string> query)
        {
            path = target ?? "";
            query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            // 兼容绝对 URI 形式的请求目标
            int scheme = path.IndexOf("://", StringComparison.Ordinal);
            if (scheme >= 0)
            {
                int slash = path.IndexOf('/', scheme + 3);
                path = slash >= 0 ? path.Substring(slash) : "/";
            }
            int q = path.IndexOf('?');
            if (q < 0) return;
            string qs = path.Substring(q + 1);
            path = path.Substring(0, q);
            string[] pairs = qs.Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                if (pairs[i].Length == 0) continue;
                int eq = pairs[i].IndexOf('=');
                string k = eq >= 0 ? pairs[i].Substring(0, eq) : pairs[i];
                string v = eq >= 0 ? pairs[i].Substring(eq + 1) : "";
                try { k = Uri.UnescapeDataString(k.Replace('+', ' ')); v = Uri.UnescapeDataString(v.Replace('+', ' ')); } catch { }
                query[k] = v;
            }
        }

        private static string QueryValue(Dictionary<string, string> query, string key)
        {
            string v;
            if (query != null && query.TryGetValue(key, out v)) return v;
            return "";
        }

        private static Dictionary<string, string> ReadHeaders(HttpReader rd)
        {
            Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int count = 0;
            while (true)
            {
                string line = rd.ReadLine();
                if (line == null) return null;
                if (line.Length == 0) break;
                if (++count > 100) return null;
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string k = line.Substring(0, colon).Trim();
                string v = line.Substring(colon + 1).Trim();
                if (headers.ContainsKey(k)) headers[k] = headers[k] + ", " + v;
                else headers[k] = v;
            }
            return headers;
        }

        private static byte[] ReadBody(HttpReader rd, Dictionary<string, string> headers, int maxBytes, out bool tooLarge)
        {
            tooLarge = false;
            string te;
            if (headers.TryGetValue("transfer-encoding", out te) && te != null && te.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return rd.ReadChunked(maxBytes, out tooLarge);
            }
            int len = 0;
            string cl;
            if (headers.TryGetValue("content-length", out cl))
            {
                if (!int.TryParse(cl, out len) || len < 0) { tooLarge = true; return null; }
            }
            if (len > maxBytes) { tooLarge = true; return null; }
            return rd.ReadExact(len);
        }

        private static string ReasonPhrase(int code)
        {
            switch (code)
            {
                case 200: return "OK";
                case 204: return "No Content";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                case 409: return "Conflict";
                case 422: return "Unprocessable Entity";
                case 429: return "Too Many Requests";
                default: return "Internal Server Error";
            }
        }

        private static bool WriteJson<T>(NetworkStream ns, int status, T obj)
        {
            byte[] body = Encoding.UTF8.GetBytes(SerializeJson(obj));
            return WriteResponse(ns, status, body, "application/json; charset=utf-8");
        }

        private static bool WriteResponse(NetworkStream ns, int status, byte[] body, string contentType)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("HTTP/1.1 ").Append(status).Append(' ').Append(ReasonPhrase(status)).Append("\r\n");
                sb.Append("Server: oranotes\r\n");
                sb.Append("Connection: close\r\n");
                if (body != null && body.Length > 0 && contentType != null)
                {
                    sb.Append("Content-Type: ").Append(contentType).Append("\r\n");
                }
                sb.Append("Content-Length: ").Append(body != null ? body.Length : 0).Append("\r\n\r\n");
                byte[] head = Encoding.ASCII.GetBytes(sb.ToString());
                ns.Write(head, 0, head.Length);
                if (body != null && body.Length > 0) ns.Write(body, 0, body.Length);
                ns.Flush();
                return true;
            }
            catch { return false; }
        }

        private static void WriteRaw(NetworkStream ns, string text)
        {
            try
            {
                byte[] b = Encoding.ASCII.GetBytes(text);
                ns.Write(b, 0, b.Length);
                ns.Flush();
            }
            catch { }
        }

        /// <summary>极简 HTTP/1.1 请求读取器：支持 Content-Length 与 chunked，避免 HttpListener 的 URL ACL 限制。</summary>
        private class HttpReader
        {
            private readonly Stream _s;
            private readonly byte[] _buf = new byte[8192];
            private int _pos;
            private int _len;

            public HttpReader(Stream s) { _s = s; }

            private int ReadByte()
            {
                if (_pos >= _len)
                {
                    _len = _s.Read(_buf, 0, _buf.Length);
                    _pos = 0;
                    if (_len <= 0) return -1;
                }
                return _buf[_pos++];
            }

            public string ReadLine()
            {
                MemoryStream ms = new MemoryStream();
                while (true)
                {
                    int b = ReadByte();
                    if (b < 0) return ms.Length == 0 ? null : Encoding.ASCII.GetString(ms.ToArray());
                    if (b == '\n')
                    {
                        byte[] arr = ms.ToArray();
                        int n = arr.Length;
                        if (n > 0 && arr[n - 1] == '\r') n--;
                        return Encoding.ASCII.GetString(arr, 0, n);
                    }
                    if (ms.Length > 16384) throw new IOException("line too long");
                    ms.WriteByte((byte)b);
                }
            }

            public byte[] ReadExact(int count)
            {
                if (count <= 0) return new byte[0];
                byte[] data = new byte[count];
                int got = 0;
                while (got < count)
                {
                    if (_pos < _len)
                    {
                        int n = Math.Min(count - got, _len - _pos);
                        Buffer.BlockCopy(_buf, _pos, data, got, n);
                        _pos += n;
                        got += n;
                        continue;
                    }
                    int r = _s.Read(data, got, count - got);
                    if (r <= 0) throw new EndOfStreamException("unexpected end of request body");
                    got += r;
                }
                return data;
            }

            public byte[] ReadChunked(int maxBytes, out bool tooLarge)
            {
                tooLarge = false;
                MemoryStream ms = new MemoryStream();
                while (true)
                {
                    string sizeLine = ReadLine();
                    if (sizeLine == null) throw new EndOfStreamException("missing chunk size");
                    int semi = sizeLine.IndexOf(';');
                    if (semi >= 0) sizeLine = sizeLine.Substring(0, semi);
                    int size;
                    if (!int.TryParse(sizeLine.Trim(), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out size) || size < 0)
                        throw new IOException("bad chunk size");
                    if (size == 0)
                    {
                        // 读取 trailer 直到空行
                        while (true)
                        {
                            string trailer = ReadLine();
                            if (string.IsNullOrEmpty(trailer)) break;
                        }
                        break;
                    }
                    if (ms.Length + size > maxBytes) { tooLarge = true; return null; }
                    byte[] chunk = ReadExact(size);
                    ms.Write(chunk, 0, chunk.Length);
                    string crlf = ReadLine();
                    if (crlf == null) throw new EndOfStreamException("missing chunk terminator");
                }
                return ms.ToArray();
            }
        }
    }
}
