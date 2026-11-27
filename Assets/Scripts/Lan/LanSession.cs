using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace MiniHelldivers
{
    [DefaultExecutionOrder(-100)]
    internal sealed partial class LanSession : MonoBehaviour
    {
        internal const int Port = 47777, Protocol = 3;
        private const float Tick = .05f, ResumeWindow = 120f, LoadWindow = 180f, LinkTimeout = 15f;
        private const int RemoteSlots = 3;

        // A seat survives a transport failure; unverified sockets are kept outside the roster.
        private sealed class Peer
        {
            internal LanLink link;
            internal string ticket;
            internal int id, layout;
            internal bool ready, synced, leaving;
            internal float seen, readyBy, offlineUntil, rejectBy;
            internal LanInput input;
            internal PlayerController soldier;
            internal LanKit kit;
            internal bool building;
            internal bool ReceivingWorld => synced && link != null && !link.Closed;
        }

        private readonly List<Peer> peers = new List<Peer>(RemoteSlots);
        private readonly List<Peer> handshakes = new List<Peer>(6);
        private readonly List<PlayerController> soldiers = new List<PlayerController>(4);
        private TcpListener listener;
        private TcpClient connecting;
        private Task connectTask;
        private Peer server;
        private GameManager game;
        private MissionContext context;
        private LanDeployment deployment, plan;
        private LanKit localKit;
        private bool submittedKit;
        private bool begun, reconnecting, leaving, suspended;
        private int mapLayout;
        private float nextSend, nextHeartbeat, connectDeadline, deployDeadline, retryAt, retryUntil, leaveBy;
        private LanInput outgoing;
        private IPAddress hostIp;
        private int hostPort;
        private string clientTicket;
        private int remoteCount = 1, remotePrepared;
        private string resumeKey = "MiniHelldivers.Lan.Resume.v3";

        internal int LocalId { get; private set; }
        internal bool Hosting => listener != null;
        internal bool Client => server != null || reconnecting || suspended;
        internal bool Online => Client || Hosting;
        internal bool Connecting => connecting != null || (Client && LocalId == 0);
        internal bool InMission => deployment != null;
        internal bool Suspended => suspended;
        internal bool HasPlan => plan != null;
        internal bool KitSubmitted => submittedKit;
        internal int PreparedCount => Hosting ? peers.Count(p => p.kit != null) : remotePrepared;
        internal Vector2? WorldLanding => deployment?.landing;
        internal bool Reconnecting => reconnecting;
        internal bool Leaving => leaving;
        internal bool MayRetry => reconnecting && (server == null || !server.ready);
        internal int RetrySeconds => Mathf.Max(0, Mathf.CeilToInt(retryUntil - Time.realtimeSinceStartup));
        internal bool AllowLateJoin { get; set; } = true;
        internal int MapLayout => mapLayout;
        internal string Status { get; private set; } = string.Empty;
        internal int Count => Hosting ? (begun ? soldiers.Count : 1 + peers.Count)
            : Client ? Mathf.Clamp(remoteCount,1,4) : 1;
        internal IReadOnlyList<PlayerController> Soldiers => soldiers;
        internal bool IsLocal(PlayerController player) => player != null && player == game.Player;
        internal void Initialize(GameManager manager) { game = manager; }

        internal sealed class HostAddress
        {
            internal string Value, Adapter;
            internal bool IsVpn, IsRadmin;
            internal int Priority;
        }

        internal static HostAddress[] Addresses()
        {
            NetworkInterface[] adapters;
            try { adapters = NetworkInterface.GetAllNetworkInterfaces(); }
            catch (NetworkInformationException) { return Array.Empty<HostAddress>(); }

            var addresses = new List<HostAddress>();
            foreach (var adapter in adapters)
            {
                var type = adapter.NetworkInterfaceType;
                if (adapter.OperationalStatus != OperationalStatus.Up || type == NetworkInterfaceType.Loopback) continue;
                string identity = adapter.Name + " " + adapter.Description;
                if (HasAdapterName(identity, "VMnet", "Host-Only", "vEthernet (Default Switch)", "vEthernet (WSL")) continue;
                bool isRadmin = HasAdapterName(identity, "Radmin VPN");
                bool isVpn = isRadmin || type == NetworkInterfaceType.Tunnel || type == NetworkInterfaceType.Ppp
                    || HasAdapterName(identity, "Tailscale", "ZeroTier", "WireGuard", "Wintun", "Hamachi", "OpenVPN", "TAP-Windows");
                try
                {
                    var properties = adapter.GetIPProperties();
                    bool hasGateway = properties.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork
                        && !IPAddress.Any.Equals(g.Address));
                    int priority = isRadmin ? 0 : (hasGateway ? 1 : 3) + (type == NetworkInterfaceType.Wireless80211 ? 1 : 0);
                    foreach (var address in properties.UnicastAddresses)
                    {
                        var ip = address.Address;
                        if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip) || IPAddress.Any.Equals(ip)) continue;
                        var bytes = ip.GetAddressBytes();
                        if (bytes[0] == 169 && bytes[1] == 254) continue;
                        addresses.Add(new HostAddress
                        {
                            Value = ip.ToString(), Adapter = adapter.Name,
                            IsVpn = isVpn, IsRadmin = isRadmin, Priority = priority
                        });
                    }
                }
                catch (NetworkInformationException) { /* The adapter may disconnect during enumeration. */ }
            }
            return addresses.OrderBy(a => a.IsVpn).ThenBy(a => a.Priority).ThenBy(a => a.Adapter, StringComparer.Ordinal)
                .ThenBy(a => a.Value, StringComparer.Ordinal).GroupBy(a => a.Value).Select(g => g.First()).ToArray();
        }

        private static bool HasAdapterName(string identity, params string[] names)
            => names.Any(name => identity.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);

        internal void Host(int port = Port)
        {
            Stop();
            try
            {
                listener = new TcpListener(IPAddress.Any, port);
                listener.Start(8); LocalId = 1; Status = "房间已创建，等待队友加入";
            }
            catch (SocketException) { Stop("无法创建房间：端口已被占用或不可用。"); }
        }

        internal void Join(string address, int port = Port)
        {
            if (suspended) { ResumeSavedRoom(); return; }
            Stop();
            if (!IPAddress.TryParse(address.Trim(), out hostIp) || hostIp.AddressFamily != AddressFamily.InterNetwork)
            { Status = "请输入房主的 IPv4 地址，例如 192.168.1.10。"; return; }
            hostPort = port;
            float now = Time.realtimeSinceStartup;
            if (TryReadRoom(out var prior) && prior.address == hostIp.ToString() && prior.port == hostPort)
            {
                clientTicket = prior.ticket;
                BeginReconnect(now); retryAt = now;
            }
            else OpenConnection(now);
        }

        internal bool HasSavedRoom => TryReadRoom(out _);

        internal void ResumeSavedRoom()
        {
            if (!TryReadRoom(out var room)) return;
            if (!suspended) Stop();
            suspended = false;
            hostIp = IPAddress.Parse(room.address); hostPort = room.port; clientTicket = room.ticket;
            float now = Time.realtimeSinceStartup;
            BeginReconnect(now); retryAt = now;
        }

        private bool TryReadRoom(out LanResumeRoom room)
        {
            string json = PlayerPrefs.GetString(resumeKey, string.Empty);
            room = null;
            if (json.Length == 0 || json.Length > 256) return false;
            try { room = JsonUtility.FromJson<LanResumeRoom>(json); }
            catch (ArgumentException) { return false; }
            return room != null && Guid.TryParseExact(room.ticket,"N",out _) && room.port > 0 && room.port <= 65535
                && IPAddress.TryParse(room.address,out var ip) && ip.AddressFamily == AddressFamily.InterNetwork;
        }

        private void RememberRoom()
        {
            if (clientTicket == null || hostIp == null || !InMission) return;
            if (TryReadRoom(out var current) && current.ticket == clientTicket && current.address == hostIp.ToString() && current.port == hostPort) return;
            PlayerPrefs.SetString(resumeKey,JsonUtility.ToJson(new LanResumeRoom { address = hostIp.ToString(), port = hostPort, ticket = clientTicket }));
            PlayerPrefs.Save();
        }

        private void ForgetRoom()
        {
            if (clientTicket != null && TryReadRoom(out var current) && current.ticket == clientTicket)
            { PlayerPrefs.DeleteKey(resumeKey); PlayerPrefs.Save(); }
        }

        internal void RetryNow()
        {
            if (!MayRetry) return;
            CloseClientLink(); retryAt = Time.realtimeSinceStartup;
        }

        internal void Suspend()
        {
            if (!Client || !InMission || !HasSavedRoom) { game.ReturnToMenu(); game.ShowLanLobby(); return; }
            // Closing the transport reserves the same authoritative soldier; keep this client's map in memory.
            CloseClientLink();
            suspended = true; reconnecting = false; outgoing = default;
            Status = "已返回大厅 · 战场已保留，可返回上次对局";
            game.ShowLanLobby(true);
        }

        internal void RequestLeave()
        {
            if (leaving) return;
            ForgetRoom();
            if (server == null || server.link.Closed) { game.ReturnToMenu(); return; }
            leaving = true; leaveBy = Time.realtimeSinceStartup + 1.5f;
            outgoing = default; SendClient(new LanClientMessage { type = "leave" });
        }

        private void OpenConnection(float now)
        {
            if (hostIp == null) return;
            try
            {
                connecting = new TcpClient(AddressFamily.InterNetwork);
                connectTask = connecting.ConnectAsync(hostIp, hostPort);
                connectDeadline = now + (reconnecting ? 4f : 8f);
                Status = reconnecting ? "正在联系房主…" : "正在连接房主…";
            }
            catch (SocketException) { ConnectionFailed(now); }
        }

        private void CloseClientLink()
        {
            server?.link?.Dispose(); server = null;
            if (connectTask != null)
            {
                // Observe an asynchronous failure even if the connection was cancelled first.
                _ = connectTask.ContinueWith(task => { _ = task.Exception; },TaskContinuationOptions.OnlyOnFaulted);
            }
            connecting?.Close(); connecting = null; connectTask = null;
        }

        private void BeginReconnect(float now)
        {
            CloseClientLink(); outgoing = default;
            if (!reconnecting) retryUntil = now + ResumeWindow;
            reconnecting = true; retryAt = now + 1f;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            retryAt = Mathf.Max(retryAt,testRetryAfter);
#endif
            Status = "连接中断，正在尝试返回行动";
        }

        private void ConnectionFailed(float now)
        {
            if (reconnecting) { CloseClientLink(); retryAt = now + 2f; Status = "暂时联系不到房主，稍后重试"; }
            else game.EndLanSession("连接失败：请确认房主已建房，并允许游戏访问专用网络。");
        }

        internal void Stop(string message = "")
        {
            listener?.Stop(); listener = null;
            CloseClientLink();
            foreach (var peer in peers) peer.link?.Dispose();
            foreach (var peer in handshakes) peer.link?.Dispose();
            peers.Clear(); handshakes.Clear(); soldiers.Clear(); context = null; deployment = null;
            begun = reconnecting = leaving = suspended = submittedKit = false;
            plan = null; localKit = null; LocalId = 0; hostIp = null; hostPort = 0; clientTicket = null;
            remoteCount = 1; remotePrepared = 0; outgoing = default; nextSend = nextHeartbeat = 0f; Status = message; ClearReplicas();
        }
        private void OnDestroy() => Stop();
        private static void Send(Peer peer, LanMessage message, bool latest = false)
            => peer?.link?.Send(Encoding.UTF8.GetBytes(JsonUtility.ToJson(message)), latest);
        private static void Send(Peer peer, string type, int id = 0, int count = 0)
            => Send(peer, new LanMessage { type = type, id = id, count = count, version = Protocol });
        private void SendClient(LanClientMessage message)
            => server?.link?.Send(Encoding.UTF8.GetBytes(JsonUtility.ToJson(message)));

        private void BroadcastRoom()
        {
            foreach (var peer in peers) Send(peer,new LanMessage { type = "room", count = Count, prepared = PreparedCount });
        }

        internal void PublishPlan(LanDeployment value)
        {
            plan = value;
            foreach (var peer in peers)
            {
                peer.kit = null;
                Send(peer,new LanMessage { type = "plan", deployment = plan });
            }
            BroadcastRoom();
        }

        private void ReceivePlan(LanDeployment value)
        {
            if (InMission) return;
            if (plan != null && GameManager.ValidLanPlan(value) && plan.seed == value.seed) return;
            // JsonUtility can materialize absent nested objects; only a plausible plan may open the map.
            plan = GameManager.ValidLanPlan(value) ? value : null;
            localKit = null; submittedKit = false;
            Status = plan != null ? "选择你自己的落点和配装" : "已加入房间，等待房主选择任务";
            if (plan != null) game.OpenLanPlan(plan,true); else game.ShowLanLobby();
        }

        internal void EditKit()
        {
            if (plan == null || InMission || !Client) return;
            submittedKit = false;
            SendClient(new LanClientMessage { type = "editKit", layout = plan.seed });
            game.OpenLanPlan(plan,false);
        }

        internal void SubmitKit(LanKit kit)
        {
            if (InMission || !GameManager.ValidLanKit(kit,plan))
            { Status = "落点或装备不可用，请重新选择。"; return; }
            localKit = kit; submittedKit = true;
            SendClient(new LanClientMessage { type = "kit", layout = plan.seed, kit = kit });
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (LanSmoke.Running) Debug.Log($"LAN_KIT_SENT player={LocalId} plan={plan.seed} loadout={kit.primary}/{kit.secondary}/{kit.tactical}");
#endif
            Status = "已确认个人配装，等待房主部署";
            game.ShowLanLobby();
        }

        private void Update()
        {
            if (game == null) return;
            float now = Time.realtimeSinceStartup;
            if (Hosting) UpdateHost(now);
            else UpdateClient(now);
        }

        private void UpdateHost(float now)
        {
            try
            {
                for (int i = 0; handshakes.Count < 6 && i < 4 && listener.Pending(); i++)
                    handshakes.Add(new Peer { link = new LanLink(listener.AcceptTcpClient()), seen = now });
            }
            catch (SocketException) { game.EndLanSession("房间监听失败。"); return; }

            for (int i = peers.Count - 1; i >= 0; i--)
            {
                var peer = peers[i];
                if (peer.link != null)
                {
                    ReadPeer(peer,now);
                    if (peer.leaving || (peer.rejectBy > 0f && now >= peer.rejectBy)) { ReleaseSeat(i); continue; }
                    if (peer.link.Closed || now - peer.seen > LinkTimeout || (InMission && !peer.synced && now >= peer.readyBy))
                    {
                        if (!InMission || peer.kit == null || peer.rejectBy > 0f) { ReleaseSeat(i); continue; }
                        DisconnectSeat(peer,now);
                    }
                }
                else if (now >= peer.offlineUntil) ReleaseSeat(i);
            }
            ReadHandshakes(now);

            if (InMission && context != null && !begun && (peers.All(p => p.link == null || (p.ready && p.soldier != null)) || now >= deployDeadline))
            {
                for (int i = peers.Count-1; i >= 0; i--)
                {
                    var peer = peers[i];
                    if (peer.link == null || (peer.ready && peer.soldier != null)) continue;
                    if (peer.kit == null) ReleaseSeat(i); else DisconnectSeat(peer,now);
                }
                begun = true;
                game.FinishLanDeployment();
            }
            if (context != null)
            {
                foreach (var peer in peers)
                {
                    if (peer.link == null || !peer.ready || peer.synced || peer.rejectBy > 0f) continue;
                    if (peer.layout != mapLayout)
                    {
                        Debug.LogWarning($"LAN_LAYOUT_MISMATCH id={peer.id} host={mapLayout} guest={peer.layout}");
                        Send(peer,new LanMessage { type = "reject", text = "地图校验不一致，请确认房主与队友使用同一版本。" });
                        // Let the response flush before releasing the seat.
                        peer.ready = false; peer.rejectBy = now + 1f;
                        continue;
                    }
                    if (peer.soldier == null && (!begun || game.State == GameState.Playing))
                    {
                        if (!peer.building) StartCoroutine(AddSoldier(peer));
                        continue;
                    }
                    if (!begun) continue;
                    if (peer.soldier == null)
                    {
                        Reject(peer,"本次行动已结算，无法再部署。",now);
                        peer.ready = false;
                        continue;
                    }
                    peer.soldier.gameObject.SetActive(true);
                    peer.synced = true;
                    if (context.Player.Stratagem.ExtractionBeaconAvailable && !peer.soldier.Stratagem.ExtractionBeaconAvailable)
                        peer.soldier.Stratagem.EnableExtractionBeacon();
                    SendCurrentWorld(peer);
                    if (!peer.soldier.IsAlive && game.State == GameState.Playing) StartCoroutine(Redeploy(peer.soldier));
                }
            }
            if (now >= nextSend)
            {
                nextSend = now + (begun && game.State == GameState.Playing ? Tick : 1f);
                if (begun && context != null) SendWorld();
            }
            if (now >= nextHeartbeat)
            {
                nextHeartbeat = now + 1f;
                foreach (var peer in peers) if (!peer.synced) Send(peer,"ping");
            }
        }

        private void ReadHandshakes(float now)
        {
            for (int i = handshakes.Count - 1; i >= 0; i--)
            {
                var candidate = handshakes[i];
                if (candidate.link.Closed || now - candidate.seen > 8f || (candidate.rejectBy > 0f && now >= candidate.rejectBy))
                { candidate.link.Dispose(); handshakes.RemoveAt(i); continue; }
                if (candidate.rejectBy > 0f) continue;
                var msg = ReadMessage(candidate.link,true);
                if (msg == null) continue;
                if (msg.type != "hello" || msg.version != Protocol)
                { Reject(candidate,"联机版本不同，请让房主和队友都使用同一个新版。",now); continue; }

                Peer seat;
                bool resume = !string.IsNullOrEmpty(msg.ticket);
                if (resume)
                {
                    seat = peers.Find(p => p.ticket == msg.ticket);
                    if (seat == null || seat.kit == null || !InMission || (seat.link == null && seat.offlineUntil <= now)
                        || game.State == GameState.Victory || game.State == GameState.Evacuated)
                    { Reject(candidate,"原对局已结束或角色已放弃，无法恢复。",now); continue; }
                }
                else
                {
                    if (InMission && (!begun || game.State != GameState.Playing || !AllowLateJoin))
                    { Reject(candidate,!begun ? "房主正在加载地图，请等战斗开始后再加入。" :
                        game.State != GameState.Playing ? "本次行动已结算。" : "房主已关闭中途加入。",now); continue; }
                    if (peers.Count >= RemoteSlots)
                    { Reject(candidate,"房间已满（含等待重连的队友）。",now); continue; }
                    seat = new Peer { id = Enumerable.Range(2,RemoteSlots).First(id => peers.All(p => p.id != id)), ticket = Guid.NewGuid().ToString("N") };
                    peers.Add(seat);
                }
                handshakes.RemoveAt(i);
                seat.link?.Dispose(); seat.link = candidate.link; seat.seen = now; seat.input = default;
                if (resume && seat.soldier != null) seat.soldier.gameObject.SetActive(false);
                seat.ready = seat.synced = false; seat.readyBy = now + LoadWindow; seat.offlineUntil = seat.rejectBy = 0f;
                Send(seat,new LanMessage { type = "welcome", version = Protocol, id = seat.id, count = Count,
                    ticket = seat.ticket, hasDeployment = resume, deployment = deployment ?? plan, kit = resume ? seat.kit : null });
                BroadcastRoom();
            }
        }

        private static void Reject(Peer candidate, string text, float now)
        {
            Send(candidate,new LanMessage { type = "reject", text = text }); candidate.rejectBy = now + 1f;
        }

        private void ReadPeer(Peer peer, float now)
        {
            for (int i = 0; i < 64; i++)
            {
                var message = ReadMessage(peer.link,true);
                if (message == null) break;
                peer.seen = now;
                if (message.type == "leave") { peer.leaving = true; return; }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
                if (LanSmoke.Running && message.type == "kit") Debug.Log($"LAN_KIT_RECEIVED player={peer.id} plan={message.layout}/{plan?.seed} prior={peer.kit != null}");
#endif
                if (message.type == "kit" && peer.kit == null && plan != null && message.layout == plan.seed)
                {
                    if (!GameManager.ValidLanKit(message.kit,plan))
                    { Send(peer,new LanMessage { type = "kitRejected", text = "落点或装备不可用，请重新选择。" }); continue; }
                    peer.kit = message.kit;
                    if (InMission) SendDeployment(peer);
                    BroadcastRoom();
                }
                else if (message.type == "editKit" && !InMission && plan != null && message.layout == plan.seed)
                { peer.kit = null; BroadcastRoom(); }
                else if (message.type == "ready" && InMission && peer.kit != null && !peer.synced)
                { peer.layout = message.layout; peer.ready = true; }
                else if (message.type == "input" && peer.synced && begun && game.State == GameState.Playing)
                    peer.input.Accumulate(message.input);
            }
        }

        private static LanMessage ReadMessage(LanLink link, bool fromClient)
        {
            byte[] bytes = link.Receive();
            if (bytes == null) return null;
            try
            {
                if (fromClient && bytes.Length > 1024)
                {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
                    if (LanSmoke.Running) Debug.LogWarning("LAN_OVERSIZE bytes=" + bytes.Length);
#endif
                    link.Dispose(); return null;
                }
                var message = JsonUtility.FromJson<LanMessage>(Encoding.UTF8.GetString(bytes));
                if (message == null) link.Dispose();
                return message;
            }
            catch (ArgumentException) { link.Dispose(); return null; }
        }

        private void DisconnectSeat(Peer peer, float now)
        {
            peer.link?.Dispose(); peer.link = null; peer.input = default;
            peer.ready = peer.synced = false;
            if (peer.soldier != null)
            {
                peer.soldier.gameObject.SetActive(false);
                peer.offlineUntil = float.PositiveInfinity;
            }
            else peer.offlineUntil = now + LoadWindow;
        }

        private void ReleaseSeat(int index)
        {
            var peer = peers[index]; peer.link?.Dispose(); peers.RemoveAt(index);
            if (peer.soldier != null)
            { soldiers.Remove(peer.soldier); peer.soldier.gameObject.SetActive(false); Destroy(peer.soldier.gameObject); }
            BroadcastRoom();
        }

        private void UpdateClient(float now)
        {
            if (suspended) return;
            if (leaving)
            {
                if (server == null || server.link.Closed || now >= leaveBy) game.ReturnToMenu();
                return;
            }
            if (reconnecting && server == null && now >= retryUntil)
            {
                if (InMission) Suspend(); else { Stop(); game.ShowLanLobby(); }
                Status = "暂时联系不到房主。可稍后点击「返回上次对局」。";
                return;
            }
            if (reconnecting && server == null && connecting == null && now >= retryAt) OpenConnection(now);
            if (connecting != null)
            {
                if (connectTask.Status == TaskStatus.RanToCompletion)
                {
                    server = new Peer { link = new LanLink(connecting), seen = now };
                    connecting = null; connectTask = null; nextSend = 0f;
                    SendClient(new LanClientMessage { type = "hello", version = Protocol, ticket = clientTicket });
                }
                else if (connectTask.IsCompleted || now > connectDeadline) ConnectionFailed(now);
            }
            if (server == null) return;
            var peer = server;
            ReadServer(peer,now);
            if (peer != server) return;
            if (peer.link.Closed || now - peer.seen > LinkTimeout)
            {
                if (game.State == GameState.Victory || game.State == GameState.Evacuated) { CloseClientLink(); return; }
                if (reconnecting && !peer.ready) ConnectionFailed(now);
                else if (InMission && clientTicket != null) BeginReconnect(now);
                else game.EndLanSession("与房主的连接已断开，请确认游戏版本相同后重新加入。");
                return;
            }
            bool hasControl = begun && !reconnecting && game.State == GameState.Playing;
            if (hasControl) outgoing.Accumulate(game.CaptureLanInput());
            if (now >= nextSend)
            {
                nextSend = now + (hasControl ? Tick : 1f);
                if (hasControl) { SendClient(new LanClientMessage { type = "input", input = outgoing }); outgoing.ClearEdges(); }
                else SendClient(new LanClientMessage { type = "ping" });
            }
        }

        private void ReadServer(Peer peer, float now)
        {
            LanWorld newest = null;
            for (int i = 0; i < 64; i++)
            {
                var message = ReadMessage(peer.link,false);
                if (message == null) break;
                peer.seen = now;
                switch (message.type)
                {
                    case "welcome":
                        if (peer.ready || message.version != Protocol || message.id < 2 || message.id > 4
                            || !Guid.TryParseExact(message.ticket,"N",out _) || (reconnecting && (message.ticket != clientTicket || !message.hasDeployment)))
                        { game.EndLanSession("房主返回的联机信息无效。"); return; }
                        peer.ready = true; LocalId = message.id; clientTicket = message.ticket; remoteCount = Mathf.Clamp(message.count,1,4);
                        if (message.hasDeployment) ReceiveDeployment(message.deployment,message.kit);
                        else ReceivePlan(message.deployment);
                        break;
                    case "room":
                        if (peer.ready) { remoteCount = Mathf.Clamp(message.count,1,4); remotePrepared = Mathf.Clamp(message.prepared,0,3); }
                        break;
                    case "plan": if (peer.ready) ReceivePlan(message.deployment); break;
                    case "kitRejected":
                        submittedKit = false; Status = message.text ?? "配装需要重新确认。"; break;
                    case "deploy":
                        if (peer.ready && LocalId > 0) ReceiveDeployment(message.deployment,message.kit);
                        break;
                    case "sync":
                        if (context == null || !peer.ready || !ValidWorld(message.world)
                            || !message.world.players.Any(p => p.id == LocalId)) break;
                        bool resumed = reconnecting;
                        begun = true; reconnecting = false; outgoing = default; newest = null; nextSend = 0f;
                        ApplyWorld(message.world,true);
                        if (game.State == GameState.Deploying || game.State == GameState.MainMenu) game.FinishLanDeployment();
                        game.ApplyLanResult((GameState)message.world.state);
                        if (resumed && game.State == GameState.Playing) game.Hud.ShowBanner("已重连，继续当前行动",3f);
                        Status = string.Empty;
                        if (game.State == GameState.Victory || game.State == GameState.Evacuated) ForgetRoom();
                        break;
                    case "reject":
                        if (reconnecting || InMission) ForgetRoom();
                        game.EndLanSession(message.text ?? "无法加入房间。"); return;
                    case "world": if (begun && !reconnecting && context != null) newest = message.world; break;
                    case "result":
                        if (begun && !reconnecting && context != null && ValidWorld(message.world))
                        { ApplyWorld(message.world); newest = null; ForgetRoom(); }
                        break;
                    case "effect": if (begun && !reconnecting && context != null) PlayEffect(message.effect); break;
                }
                if (server != peer) return;
            }
            if (newest != null)
            {
                ApplyWorld(newest);
                if (game.State == GameState.Victory || game.State == GameState.Evacuated) ForgetRoom();
            }
        }

        private void ReceiveDeployment(LanDeployment value, LanKit kit)
        {
            if (!GameManager.ValidLanKit(kit,value)
                || !(Mathf.Abs(value.landing.x) <= MissionBuilder.MapHalfExtent && Mathf.Abs(value.landing.y) <= MissionBuilder.MapHalfExtent)
                || (deployment != null && deployment.seed != value.seed))
            {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
                if (LanSmoke.Running) Debug.LogWarning("LAN_DEPLOYMENT_REJECTED invalid deployment or kit");
#endif
                ForgetRoom(); game.EndLanSession("房主返回的行动配置无效，无法恢复这次行动。"); return;
            }
            if (deployment != null)
            {
                if (context != null) SendClient(new LanClientMessage { type = "ready", layout = mapLayout });
                return;
            }
            deployment = value; localKit = kit; RememberRoom();
            game.StartLanClientDeployment(value,localKit);
        }

        internal int StartDeployment(Vector2 landing)
        {
            deployment = plan;
            deployment.landing = landing;
            deployDeadline = Time.realtimeSinceStartup + LoadWindow;
            foreach (var peer in peers)
            {
                peer.readyBy = deployDeadline;
                if (peer.kit != null) SendDeployment(peer);
            }
            return deployment.seed;
        }

        private void SendDeployment(Peer peer)
            => Send(peer,new LanMessage { type = "deploy", deployment = deployment, kit = peer.kit });

        internal void MapReady(MissionContext mission)
        {
            context = mission; BuildReplicaIndexes(); mapLayout = LayoutHash();
            context.Player.LanId = LocalId; soldiers.Add(context.Player);
            if (!Client) return;
            context.Player.ConfigureLanReplica(true);
            if (server != null && server.ready) SendClient(new LanClientMessage { type = "ready", layout = mapLayout });
        }

        private System.Collections.IEnumerator AddSoldier(Peer peer)
        {
            peer.building = true;
            var current = context;
            PlayerController player = null;
            var point = peer.kit.landing;
            if (soldiers.Any(p => p != null && p.gameObject.activeInHierarchy
                && (new Vector2(p.transform.position.x,p.transform.position.z)-point).sqrMagnitude < 4f))
                point += new Vector2(peer.id % 2 == 0 ? 3f : -3f,peer.id == 4 ? 3f : 0f);
            Vector3 spawn = MissionBuilder.FindRedeploymentSpawn(context,game.CurrentDifficulty.Level,point);
            var supports = (peer.kit.supports ?? Array.Empty<int>()).Select(x => (StratagemType)x);
            foreach (object step in MissionBuilder.CreatePlayerSteps(context,ToLoadout(peer.kit.primary,peer.kit.secondary,peer.kit.tactical),
                spawn,true,p => player = p,supports,startInactive:true))
            {
                yield return step;
                if (!Hosting || current != context) yield break;
            }
            peer.building = false;
            if (!peers.Contains(peer)) { Destroy(player.gameObject); yield break; }
            player.LanId = peer.id;
            peer.soldier = player; soldiers.Add(player);
            player.gameObject.SetActive(false);
            if (!begun) yield break;
            RuntimeEffects.PheromoneSmoke(spawn,.7f,true);
            game.Hud.ShowBanner("新队友已部署",3f);
        }

        private static WeaponLoadout ToLoadout(int primary,int secondary,int tactical)
            => new WeaponLoadout { Primary = (WeaponType)primary, Secondary = (WeaponType)secondary, Tactical = (WeaponType)tactical };

        private Vector3 SpawnFor(Vector3 origin, int id)
        {
            Vector2 xz = new Vector2(origin.x, origin.z);
            if (id > 1)
            {
                Vector2 offset = id == 2 ? new Vector2(3.5f, 0f) : id == 3 ? new Vector2(-3.5f, 0f) : new Vector2(0f, 3.5f);
                xz += offset;
            }
            return MissionBuilder.FindRedeploymentSpawn(context, game.CurrentDifficulty.Level, xz);
        }

        internal LanInput InputFor(PlayerController player)
        {
            foreach (var peer in peers) if (peer.soldier == player)
                return peer.ReceivingWorld && Time.realtimeSinceStartup - peer.seen < .65f ? peer.input : default;
            return default;
        }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        private float testRetryAfter;
        internal void TestRoomKey(int port) => resumeKey += ".Smoke." + port;
        internal bool TestOffline(int id) => peers.Any(p => p.id == id && p.link == null);
        internal bool TestSynced(int id) => peers.Any(p => p.id == id && p.ReceivingWorld);
        internal void TestDisconnect(float seconds)
        {
            testRetryAfter = Time.realtimeSinceStartup + seconds;
            server.link.Dispose();
        }
#endif
        private void LateUpdate()
        {
            if (Hosting) foreach (var peer in peers) peer.input.ClearEdges();
        }
        internal void OnDeath(PlayerController player)
        {
            if (Hosting && begun && IsConnected(player)) StartCoroutine(Redeploy(player));
        }
        private bool IsConnected(PlayerController player)
            => player == context?.Player || peers.Any(p => p.soldier == player && p.ReceivingWorld);
        private System.Collections.IEnumerator Redeploy(PlayerController player)
        {
            var current = context;
            yield return new WaitForSeconds(4f);
            if (!Hosting || current != context || game.State != GameState.Playing || player == null
                || player.IsAlive || !IsConnected(player) || !soldiers.Contains(player)) yield break;
            PlayerController teammate = NearestAlive(player.transform.position);
            Vector3 origin = teammate != null ? teammate.transform.position : new Vector3(deployment.landing.x,0f,deployment.landing.y);
            player.LanRespawn(SpawnFor(origin,player.LanId));
        }
        internal PlayerController NearestAlive(Vector3 point, PlayerController current = null)
        {
            PlayerController best = current != null && current.IsAlive && current.gameObject.activeInHierarchy ? current : null;
            float distance = best != null ? (best.transform.position - point).sqrMagnitude * .72f : float.PositiveInfinity;
            foreach (var player in soldiers)
                if (player != null && player.IsAlive && player.gameObject.activeInHierarchy && player != best)
                {
                    float d = (player.transform.position - point).sqrMagnitude;
                    if (d < distance) { best = player; distance = d; }
                }
            return best;
        }
    }
}
