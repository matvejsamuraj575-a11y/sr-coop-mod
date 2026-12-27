using System;
using System.Collections.Generic;
using UnityEngine;

namespace SRCoop
{
    public enum SessionState
    {
        Idle = 0,
        Hosting = 1,
        Connecting = 2,
        Connected = 3
    }

    // Central session logic. Host is the authority: it owns the roster and
    // relays everything. Guests send to the host only; the host retags and
    // broadcasts. No game internals are touched: the world itself is NOT
    // synchronized in v0.1 — each player sees their own ranch.

    public class CoopCore : MonoBehaviour
    {
        public static CoopCore Instance;

        ITransport transport;
        public SessionState State { get; private set; }
        public bool IsHost { get; private set; }
        public int MyId;

        string hostCode = "";
        public string HostCode { get { return hostCode; } }

        public readonly Dictionary<int, PlayerInfo> players = new Dictionary<int, PlayerInfo>();
        int nextPlayerId = 1;

        readonly Dictionary<int, int> peerToPlayer = new Dictionary<int, int>();
        readonly Dictionary<int, int> playerToPeer = new Dictionary<int, int>();

        public event Action<string> OnStatus;
        public event Action OnRosterChanged;
        public event Action<string, string> OnChat; // (name, text)

        int hostPeer = -1;
        float lastPosSent;
        float lastHeartbeat;
        float connectDeadline;
        Camera localCam;
        float nextCamRefresh;
        float chatRateLimit;
        bool kicked;

        void Awake()
        {
            Instance = this;
            State = SessionState.Idle;
            UnityEngine.Object.DontDestroyOnLoad(gameObject);
            Application.runInBackground = true;
        }

        public void RaiseStatus(string message)
        {
            SRCoopLog.Info(message);
            if (OnStatus != null) OnStatus(message);
        }

        // ---- public API for UI ----

        public void StartHostTcp(int port)
        {
            ResetSession();
            var t = new TcpTransport();
            transport = t;
            SubscribeTransport(t);
            t.StartHost(port);
            if (State != SessionState.Idle)
            {
                IsHost = true;
                MyId = 1;
                nextPlayerId = 2;
                State = SessionState.Hosting;
                AddSelfPlayer();
                RaiseStatus("Сервер создан. Ждём игроков...");
            }
        }

        public void StartHostSteam(int lobbyType)
        {
            ResetSession();
            var t = new SteamTransport();
            transport = t;
            SubscribeTransport(t);
            t.StartHost(lobbyType);
            State = SessionState.Hosting;
            IsHost = true;
            MyId = 1;
            nextPlayerId = 2;
            AddSelfPlayer();
            RaiseStatus("Создание Steam-комнаты...");
        }

        public void StartJoinTcp(string address, int port)
        {
            ResetSession();
            var t = new TcpTransport();
            transport = t;
            SubscribeTransport(t);
            t.StartGuest(address, port);
            State = SessionState.Connecting;
            IsHost = false;
            MyId = 0;
            connectDeadline = Time.time + 15f;
            RaiseStatus("Подключение к " + address + ":" + port + "...");
        }

        public void StartJoinSteam(string lobbyCode)
        {
            ResetSession();
            var t = new SteamTransport();
            transport = t;
            SubscribeTransport(t);
            t.StartGuest(lobbyCode, 0);
            State = SessionState.Connecting;
            IsHost = false;
            MyId = 0;
            connectDeadline = Time.time + 25f;
            RaiseStatus("Подключение к Steam-комнате " + lobbyCode + "...");
        }

        public void SendChat(string text)
        {
            if (State != SessionState.Connected) return;
            if (Time.time - chatRateLimit < 0.4f) return;
            text = NameSanitizer.Clean(text, "");
            if (text.Length == 0) return;
            chatRateLimit = Time.time;

            if (OnChat != null) OnChat(SelfName(), text);

            var w = new NetWriter((byte)PacketType.Chat);
            w.Write(MyId);
            w.Write(text);
            var payload = w.ToArray();
            if (IsHost)
            {
                transport.Broadcast(payload, true, -1);
            }
            else if (hostPeer >= 0)
            {
                transport.Send(hostPeer, payload, true);
            }
        }

        public void Disconnect()
        {
            ResetSession();
            RaiseStatus("Отключено.");
        }

        public string SelfName()
        {
            PlayerInfo p;
            if (players.TryGetValue(MyId, out p) && p != null) return p.Name;
            return NameSanitizer.Clean(Settings.PlayerName.Value, "Ранчер");
        }

        public bool SteamAvailable()
        {
            string err;
            return SteamNative.TryInit(out err);
        }

        // ---- lifecycle ----

        void ResetSession()
        {
            if (transport != null)
            {
                try { transport.Dispose(); } catch { }
                transport = null;
            }
            foreach (var kv in players)
            {
                if (kv.Value != null && kv.Value.Avatar != null)
                {
                    UnityEngine.Object.Destroy(kv.Value.Avatar.gameObject);
                }
            }
            players.Clear();
            peerToPlayer.Clear();
            playerToPeer.Clear();
            nextPlayerId = 1;
            MyId = 0;
            IsHost = false;
            hostPeer = -1;
            hostCode = "";
            State = SessionState.Idle;
            if (OnRosterChanged != null) OnRosterChanged();
        }

        void AddSelfPlayer()
        {
            var self = new PlayerInfo
            {
                Id = MyId,
                Name = NameSanitizer.Clean(Settings.PlayerName.Value, SteamNative.PersonName.Length > 0 ? SteamNative.PersonName : "Ранчер"),
                Color = Palette.ForId(MyId),
                LastSeen = Time.time
            };
            players[MyId] = self;
            nextPlayerId = Mathf.Max(nextPlayerId, MyId + 1);
            if (OnRosterChanged != null) OnRosterChanged();
        }

        void SubscribeTransport(ITransport t)
        {
            t.OnPeerConnected += OnPeerConnected;
            t.OnPeerDisconnected += OnPeerDisconnected;
            t.OnPacket += OnPacketReceived;
            t.OnError += OnTransportError;
        }

        void Update()
        {
            if (transport != null)
            {
                transport.Tick();
                string ci = transport.ConnectionInfo;
                if (ci != null && ci.Length > 0 && hostCode != ci) hostCode = ci;
            }

            if (State == SessionState.Connecting && Time.time > connectDeadline)
            {
                ResetSession();
                RaiseStatus("Не удалось подключиться (таймаут).");
            }

            if (State == SessionState.Connected)
            {
                if (Time.time - lastPosSent >= 1f / Mathf.Max(1f, Settings.UpdateRate.Value))
                {
                    lastPosSent = Time.time;
                    SendLocalPos();
                }
                if (Time.time - lastHeartbeat >= 5f)
                {
                    lastHeartbeat = Time.time;
                    var w = new NetWriter((byte)PacketType.Heartbeat);
                    w.Write(MyId);
                    SendFrame(w.ToArray());
                }

                // timeouts
                var ids = new List<int>(players.Keys);
                foreach (int id in ids)
                {
                    if (id == MyId) continue;
                    PlayerInfo p;
                    if (!players.TryGetValue(id, out p) || p == null) continue;
                    if (Time.time - p.LastSeen > 15f)
                    {
                        RemovePlayer(id, "таймаут");
                        if (IsHost) BroadcastLeave(id);
                    }
                }
            }
        }

        Camera GetLocalCamera()
        {
            if (Time.time >= nextCamRefresh)
            {
                nextCamRefresh = Time.time + 2f;
                localCam = Camera.main;
                if (localCam == null) localCam = Camera.current;
            }
            return localCam;
        }

        void SendLocalPos()
        {
            Camera cam = GetLocalCamera();
            if (cam == null) return;
            Vector3 pos = cam.transform.position;
            float yaw = cam.transform.rotation.eulerAngles.y;

            PlayerInfo self;
            if (players.TryGetValue(MyId, out self) && self != null)
            {
                self.TargetPos = pos;
                self.TargetYaw = yaw;
                self.HasTarget = true;
                self.LastSeen = Time.time;
            }

            var w = new NetWriter((byte)PacketType.Pos);
            w.Write(MyId);
            w.Write(pos.x);
            w.Write(pos.y);
            w.Write(pos.z);
            w.Write(yaw);
            SendFrame(w.ToArray());
        }

        void SendFrame(byte[] payload)
        {
            if (transport == null) return;
            if (IsHost)
            {
                transport.Broadcast(payload, false, -1);
            }
            else if (hostPeer >= 0)
            {
                transport.Send(hostPeer, payload, false);
            }
        }

        // ---- transport events ----

        void OnPeerConnected(int peer)
        {
            if (transport == null) return;
            if (!IsHost)
            {
                hostPeer = peer;
                var w = new NetWriter((byte)PacketType.Hello);
                w.Write(SelfName());
                try { transport.Send(peer, w.ToArray(), true); }
                catch { }
            }
        }

        void OnPeerDisconnected(int peer)
        {
            if (transport == null) return;
            if (IsHost)
            {
                int id;
                if (peerToPlayer.TryGetValue(peer, out id))
                {
                    peerToPlayer.Remove(peer);
                    playerToPeer.Remove(id);
                    RemovePlayer(id, "отключился");
                    BroadcastLeave(id);
                }
            }
            else
            {
                ResetSession();
                RaiseStatus("Соединение потеряно.");
            }
        }

        void OnTransportError(string message)
        {
            ResetSession();
            RaiseStatus(message);
        }

        // ---- packet handling ----

        void OnPacketReceived(int transportPeer, byte[] payload)
        {
            if (transport == null || payload == null || payload.Length == 0) return;
            var r = new NetReader(payload);
            byte type;
            if (!r.ReadByte(out type)) return;
            lastHeartbeat = Time.time;

            try
            {
                switch ((PacketType)type)
                {
                    case PacketType.Hello: HandleHello(transportPeer, r); break;
                    case PacketType.Welcome: HandleWelcome(transportPeer, r); break;
                    case PacketType.Join: HandleJoin(r); break;
                    case PacketType.Leave: HandleLeave(r); break;
                    case PacketType.Pos: HandlePos(transportPeer, payload, r); break;
                    case PacketType.Chat: HandleChat(transportPeer, r); break;
                    case PacketType.Heartbeat: HandleHeartbeat(r); break;
                    case PacketType.Kick: HandleKick(r); break;
                }
            }
            catch (Exception e)
            {
                SRCoopLog.Info("Packet error: " + e.Message);
            }
        }

        void HandleHello(int peer, NetReader r)
        {
            if (!IsHost || transport == null) return;
            if (peerToPlayer.ContainsKey(peer)) return;

            string name;
            if (!r.ReadString(MaxPacket.NameLen, out name)) return;

            int id = nextPlayerId++;
            var info = new PlayerInfo
            {
                Id = id,
                Name = NameSanitizer.Clean(name, "Ранчер"),
                Color = Palette.ForId(id),
                LastSeen = Time.time
            };
            players[id] = info;
            peerToPlayer[peer] = id;
            playerToPeer[id] = peer;

            // welcome with roster
            var w = new NetWriter((byte)PacketType.Welcome);
            w.Write(id);
            w.Write((ushort)players.Count);
            foreach (var kv in players)
            {
                w.Write(kv.Value.Id);
                w.Write(kv.Value.Name);
            }
            SendTo(peer, w.ToArray(), true);

            // broadcast join to others
            var j = new NetWriter((byte)PacketType.Join);
            j.Write(id);
            j.Write(info.Name);
            transport.Broadcast(j.ToArray(), true, peer);

            RaiseStatus(info.Name + " присоединился.");
            if (OnRosterChanged != null) OnRosterChanged();
        }

        void HandleWelcome(int peer, NetReader r)
        {
            if (IsHost || State != SessionState.Connecting) return;

            int myId;
            ushort count;
            if (!r.ReadInt32(out myId) || !r.ReadUInt16(out count)) return;

            MyId = myId;
            players.Clear();
            bool ok = true;
            for (int i = 0; i < count; i++)
            {
                int id;
                string name;
                if (!r.ReadInt32(out id) || !r.ReadString(MaxPacket.NameLen, out name)) { ok = false; break; }
                var info = new PlayerInfo
                {
                    Id = id,
                    Name = NameSanitizer.Clean(name, "Ранчер"),
                    Color = Palette.ForId(id),
                    LastSeen = Time.time
                };
                players[id] = info;
            }
            if (!ok)
            {
                ResetSession();
                RaiseStatus("Повреждённый ответ сервера.");
                return;
            }

            State = SessionState.Connected;
            lastHeartbeat = Time.time;
            if (OnRosterChanged != null) OnRosterChanged();
            RaiseStatus("Подключено! Игроков: " + (players.Count + 1));
        }

        void HandleJoin(NetReader r)
        {
            int id;
            string name;
            if (!r.ReadInt32(out id) || !r.ReadString(MaxPacket.NameLen, out name)) return;
            if (players.ContainsKey(id) || id == MyId) return;

            var info = new PlayerInfo
            {
                Id = id,
                Name = NameSanitizer.Clean(name, "Ранчер"),
                Color = Palette.ForId(id),
                LastSeen = Time.time
            };
            players[id] = info;
            RaiseStatus(info.Name + " присоединился.");
            if (OnRosterChanged != null) OnRosterChanged();
        }

        void HandleLeave(NetReader r)
        {
            int id;
            if (!r.ReadInt32(out id)) return;
            if (IsHost) return; // host manages its own roster
            RemovePlayer(id, "покинул сервер");
            if (OnRosterChanged != null) OnRosterChanged();
        }

        void HandlePos(int transportPeer, byte[] payload, NetReader r)
        {
            int origin;
            if (!r.ReadInt32(out origin)) return;
            if (origin == MyId) return;

            float x, y, z, yaw;
            if (!r.ReadFloat(out x) || !r.ReadFloat(out y) || !r.ReadFloat(out z) || !r.ReadFloat(out yaw)) return;

            PlayerInfo p;
            if (!players.TryGetValue(origin, out p) || p == null) return;
            p.LastSeen = Time.time;
            p.TargetPos = new Vector3(x, y, z);
            p.TargetYaw = yaw;
            p.HasTarget = true;
            if (p.Avatar != null) p.Avatar.SetTarget(p.TargetPos, p.TargetYaw);

            if (IsHost && transport != null)
            {
                int peer;
                if (playerToPeer.TryGetValue(origin, out peer))
                {
                    // Relay the packet unchanged: the origin id is already correct.
                    transport.Broadcast(payload, false, peer);
                }
            }
        }

        void HandleChat(int transportPeer, NetReader r)
        {
            int origin;
            if (!r.ReadInt32(out origin)) return;
            string text;
            if (!r.ReadString(MaxPacket.ChatLen, out text)) return;

            PlayerInfo p;
            players.TryGetValue(origin, out p);
            string name = p != null ? p.Name : ("Игрок " + origin);
            if (OnChat != null) OnChat(name, text);

            if (IsHost && transport != null)
            {
                int peer;
                if (playerToPeer.TryGetValue(origin, out peer))
                {
                    var w = new NetWriter((byte)PacketType.Chat);
                    w.Write(origin);
                    w.Write(text);
                    transport.Broadcast(w.ToArray(), true, peer);
                }
            }
        }

        void HandleHeartbeat(NetReader r)
        {
            int origin;
            if (!r.ReadInt32(out origin)) return;
            PlayerInfo p;
            if (players.TryGetValue(origin, out p) && p != null) p.LastSeen = Time.time;
        }

        void HandleKick(NetReader r)
        {
            string reason;
            if (!r.ReadString(MaxPacket.ChatLen, out reason)) reason = "Вас отключил хост.";
            kicked = true;
            ResetSession();
            RaiseStatus(reason);
        }

        // ---- relay helpers ----

        void SendTo(int peer, byte[] payload, bool reliable)
        {
            if (transport == null) return;
            try { transport.Send(peer, payload, reliable); }
            catch { }
        }

        void BroadcastLeave(int id)
        {
            if (transport == null) return;
            var w = new NetWriter((byte)PacketType.Leave);
            w.Write(id);
            try { transport.Broadcast(w.ToArray(), true, -1); } catch { }
        }

        void RemovePlayer(int id, string reason)
        {
            PlayerInfo p;
            if (!players.TryGetValue(id, out p) || p == null) return;
            if (p.Avatar != null)
            {
                try { UnityEngine.Object.Destroy(p.Avatar.gameObject); } catch { }
            }
            players.Remove(id);
            RaiseStatus(p.Name + " " + reason + ".");
            if (OnRosterChanged != null) OnRosterChanged();
        }
    }
}
