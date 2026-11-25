using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace MiniHelldivers
{
    [DefaultExecutionOrder(-100)]
    internal sealed partial class LanSession : MonoBehaviour
    {
        internal const int Port = 47777, Protocol = 2;
        private const float Tick = .05f, ResumeWindow = 120f, LoadWindow = 180f, LinkTimeout = 15f;
        private const int RemoteSlots = 3, ResumeUnavailable = 1;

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
        private LanDeployment deployment;
        private bool begun, reconnecting, leaving, resumeViaAddress;
        private int mapLayout;
        private float nextSend, nextHeartbeat, connectDeadline, deployDeadline, retryAt, retryUntil, leaveBy;
        private LanInput outgoing;
        private IPAddress hostIp;
        private int hostPort;
        private string clientTicket;
        private int remoteCount = 1;
        private string resumeKey = "MiniHelldivers.Lan.Resume.v2";

        internal int LocalId { get; private set; }
        internal bool Hosting => listener != null;
        internal bool Client => server != null || reconnecting;
        internal bool Online => Client || Hosting;
        internal bool Connecting => connecting != null || (Client && LocalId == 0);
        internal bool InMission => deployment != null;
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

        internal static string Addresses()
        {
            try
            {
                var addresses = Dns.GetHostAddresses(Dns.GetHostName()).Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a));
                return string.Join(" / ", addresses.Select(a => a.ToString()));
            }
            catch (SocketException) { return string.Empty; }
        }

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
            Stop();
            if (!IPAddress.TryParse(address.Trim(), out hostIp) || hostIp.AddressFamily != AddressFamily.InterNetwork)
            { Status = "请输入房主的 IPv4 地址，例如 192.168.1.10。"; return; }
            hostPort = port;
            float now = Time.realtimeSinceStartup;
            if (TryReadRoom(out var prior) && prior.address == hostIp.ToString() && prior.port == hostPort)
            {
                clientTicket = prior.ticket; resumeViaAddress = true;
                BeginReconnect(now); retryAt = now;
            }
            else OpenConnection(now);
        }

        internal bool HasSavedRoom => TryReadRoom(out _);

        internal void ResumeSavedRoom()
        {
            if (!TryReadRoom(out var room)) return;
            Stop();
            hostIp = IPAddress.Parse(room.address); hostPort = room.port; clientTicket = room.ticket;
            BeginReconnect(Time.realtimeSinceStartup);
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

        internal void RequestLeave()
        {
            if (leaving) return;
            ForgetRoom();
            if (server == null || server.link.Closed) { game.ReturnToMenu(); return; }
            leaving = true; leaveBy = Time.realtimeSinceStartup + 1.5f;
            outgoing = default; Send(server,"leave");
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
            begun = reconnecting = leaving = resumeViaAddress = false; LocalId = 0; hostIp = null; hostPort = 0; clientTicket = null;
            remoteCount = 1; outgoing = default; nextSend = nextHeartbeat = 0f; Status = message; ClearReplicas();
        }
        private void OnDestroy() => Stop();
        private static void Send(Peer peer, LanMessage message, bool latest = false)
            => peer?.link?.Send(Encoding.UTF8.GetBytes(JsonUtility.ToJson(message)), latest);
        private static void Send(Peer peer, string type, int id = 0, int count = 0)
            => Send(peer, new LanMessage { type = type, id = id, count = count, version = Protocol });
        private void BroadcastRoom()
        {
            if (InMission) return;
            foreach (var peer in peers) Send(peer,"room",peer.id,Count);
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
                        if (!InMission || peer.rejectBy > 0f) { ReleaseSeat(i); continue; }
                        DisconnectSeat(peer,now);
                    }
                }
                else if (now >= peer.offlineUntil) ReleaseSeat(i);
            }
            ReadHandshakes(now);

            if (InMission && context != null && !begun && (peers.All(p => p.link == null || p.ready) || now >= deployDeadline))
            {
                foreach (var peer in peers.Where(p => p.link != null && !p.ready)) DisconnectSeat(peer,now);
                begun = true;
                game.FinishLanDeployment();
            }
            if (begun && context != null)
            {
                foreach (var peer in peers)
                {
                    if (peer.link == null || !peer.ready || peer.synced || peer.rejectBy > 0f) continue;
                    if (peer.layout != mapLayout)
                    {
                        Send(peer,new LanMessage { type = "reject", text = "地图校验不一致，请确认房主与队友使用同一版本。" });
                        // Let the response flush before releasing the seat.
                        peer.ready = false; peer.rejectBy = now + 1f;
                        continue;
                    }
                    if (peer.soldier == null && game.State == GameState.Playing) AddSoldier(peer);
                    if (peer.soldier == null)
                    {
                        Send(peer,new LanMessage { type = "reject", text = "本次行动已结算，无法再部署。" });
                        peer.ready = false; peer.rejectBy = now + 1f;
                        continue;
                    }
                    peer.synced = true;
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
                    if (seat == null || !InMission || (seat.link == null && seat.offlineUntil <= now))
                    { Reject(candidate,"原对局没有可恢复的角色，重连名额可能已过期。",now,ResumeUnavailable); continue; }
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
                seat.ready = seat.synced = false; seat.readyBy = now + LoadWindow; seat.offlineUntil = seat.rejectBy = 0f;
                Send(seat,new LanMessage { type = "welcome", version = Protocol, id = seat.id, count = Count,
                    ticket = seat.ticket, hasDeployment = InMission, deployment = deployment });
                if (!InMission) BroadcastRoom();
            }
        }

        private static void Reject(Peer candidate, string text, float now, int reason = 0)
        {
            Send(candidate,new LanMessage { type = "reject", text = text, reason = reason }); candidate.rejectBy = now + 1f;
        }

        private void ReadPeer(Peer peer, float now)
        {
            for (int i = 0; i < 64; i++)
            {
                var message = ReadMessage(peer.link,true);
                if (message == null) break;
                peer.seen = now;
                if (message.type == "leave") { peer.leaving = true; return; }
                if (message.type == "ready" && InMission && !peer.synced)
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
                if (fromClient && bytes.Length > 1024) { link.Dispose(); return null; }
                var message = JsonUtility.FromJson<LanMessage>(Encoding.UTF8.GetString(bytes));
                if (message == null) link.Dispose();
                return message;
            }
            catch (ArgumentException) { link.Dispose(); return null; }
        }

        private void DisconnectSeat(Peer peer, float now)
        {
            peer.link?.Dispose(); peer.link = null; peer.input = default;
            peer.ready = peer.synced = false; peer.offlineUntil = now + ResumeWindow;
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
            if (leaving)
            {
                if (server == null || server.link.Closed || now >= leaveBy) game.ReturnToMenu();
                return;
            }
            if (reconnecting && server == null && now >= retryUntil)
            { ForgetRoom(); game.EndLanSession("重连超时。若房主仍在且允许中途加入，可以重新输入 IP。"); return; }
            if (reconnecting && server == null && connecting == null && now >= retryAt) OpenConnection(now);
            if (connecting != null)
            {
                if (connectTask.Status == TaskStatus.RanToCompletion)
                {
                    server = new Peer { link = new LanLink(connecting), seen = now };
                    connecting = null; connectTask = null; nextSend = 0f;
                    Send(server,new LanMessage { type = "hello", version = Protocol, ticket = clientTicket });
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
                if (hasControl) { Send(server,new LanMessage { type = "input", input = outgoing }); outgoing.ClearEdges(); }
                else Send(server,"ping");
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
                        resumeViaAddress = false; peer.ready = true; LocalId = message.id; clientTicket = message.ticket; remoteCount = Mathf.Clamp(message.count,1,4);
                        Status = "已加入房间，等待房主部署";
                        if (message.hasDeployment && message.deployment != null) ReceiveDeployment(message.deployment);
                        break;
                    case "room":
                        if (peer.ready && !InMission) remoteCount = Mathf.Clamp(message.count,1,4);
                        break;
                    case "deploy":
                        if (InMission || LocalId == 0 || message.deployment == null)
                        { game.EndLanSession("房主的部署信息无效。"); return; }
                        ReceiveDeployment(message.deployment); break;
                    case "sync":
                        if (context == null || !peer.ready || !ValidWorld(message.world)
                            || !message.world.players.Any(p => p.id == LocalId)) break;
                        bool resumed = reconnecting;
                        begun = true; reconnecting = false; outgoing = default; newest = null; nextSend = 0f;
                        ApplyWorld(message.world,true);
                        if (game.State == GameState.Deploying) game.FinishLanDeployment();
                        game.ApplyLanResult((GameState)message.world.state);
                        if (resumed && game.State == GameState.Playing) game.Hud.ShowBanner("已重连，继续当前行动",3f);
                        Status = string.Empty;
                        if (game.State == GameState.Victory || game.State == GameState.Evacuated) ForgetRoom();
                        break;
                    case "reject":
                        if (resumeViaAddress && message.reason == ResumeUnavailable)
                        {
                            // An explicit Join can enter a new room at this IP once the old seat is gone.
                            string address = hostIp.ToString(); int port = hostPort;
                            ForgetRoom(); Join(address,port); return;
                        }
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

        private void ReceiveDeployment(LanDeployment value)
        {
            if (deployment != null)
            {
                if (deployment.seed != value.seed) { ForgetRoom(); game.EndLanSession("房主已切换对局，无法恢复这次行动。"); return; }
                if (context != null) Send(server,new LanMessage { type = "ready", layout = mapLayout });
                return;
            }
            deployment = value; RememberRoom();
            game.StartLanClientDeployment(value);
        }

        internal void StartDeployment(LanDeployment value)
        {
            deployment = value; deployDeadline = Time.realtimeSinceStartup + LoadWindow;
            foreach (var peer in peers)
            { peer.readyBy = deployDeadline; Send(peer,new LanMessage { type = "deploy", deployment = value }); }
        }

        internal void MapReady(MissionContext mission)
        {
            context = mission; BuildReplicaIndexes(); mapLayout = LayoutHash();
            context.Player.LanId = LocalId; soldiers.Add(context.Player);
            if (Client)
            {
                context.Player.ConfigureLanReplica(true);
                if (server != null && server.ready) Send(server,new LanMessage { type = "ready", layout = mapLayout });
            }
            else foreach (var peer in peers) AddSoldier(peer);
        }

        private void AddSoldier(Peer peer)
        {
            PlayerController anchor = NearestAlive(context.Player.transform.position,context.Player);
            Vector3 origin = anchor != null ? anchor.transform.position : new Vector3(deployment.landing.x,0f,deployment.landing.y);
            peer.soldier = CreateSoldier(peer.id,SpawnFor(origin,peer.id),false);
            soldiers.Add(peer.soldier);
            if (!begun) return;
            if (context.Player.Stratagem.ExtractionBeaconAvailable) peer.soldier.Stratagem.EnableExtractionBeacon();
            RuntimeEffects.PheromoneSmoke(peer.soldier.transform.position,.7f,true);
            game.Hud.ShowBanner("新队友已增援 · " + Count + " 人小队",3f);
        }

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

        private PlayerController CreateSoldier(int id, Vector3 spawn, bool replica)
        {
            var player = MissionBuilder.CreateSquadPlayer(context, context.Player.Loadout, spawn);
            player.LanId = id;
            if (replica) player.ConfigureLanReplica(false);
            return player;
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
