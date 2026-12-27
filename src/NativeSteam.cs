using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace SRCoop
{
    // Own minimal Steamworks flat-API bindings. No Steamworks.NET dependency:
    // functions are resolved with GetProcAddress on the steam_api module that is
    // already loaded in the process (the game's own copy), so interface versions
    // always match. On a copy of the game without Steam integration the mod can
    // load its own steam_api DLL (SpaceWar pattern, AppID 480, steam_appid.txt).
    //
    // Callbacks are registered through SteamAPI_RegisterCallback and dispatched
    // by whoever pumps SteamAPI_RunCallbacks: the game itself, or this mod in
    // standalone mode.

    public static class SteamNative
    {
        public enum Mode
        {
            Unavailable = 0,
            GameOwned = 1,   // steam_api already initialized by the game
            Standalone = 2   // mod initialized Steam itself (SpaceWar pattern)
        }

        // ---- kernel32 ----

        [DllImport("kernel32", CharSet = CharSet.Ansi, SetLastError = true)]
        static extern IntPtr GetModuleHandle(string name);

        [DllImport("kernel32", CharSet = CharSet.Ansi, SetLastError = true)]
        static extern IntPtr LoadLibrary(string name);

        [DllImport("kernel32", CharSet = CharSet.Ansi, SetLastError = true)]
        static extern IntPtr GetProcAddress(IntPtr module, string name);

        [DllImport("kernel32", CharSet = CharSet.Ansi, SetLastError = true)]
        public static extern bool SetDllDirectory(string path);

        // ---- function pointer delegate types ----

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate IntPtr FnGetInterface();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate bool FnInit();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void FnRunCallbacks();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void FnRegisterCallback(IntPtr callbackFunc, int callbackId);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int FnGetHSteamUser();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate UInt64 FnGetSteamID(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        delegate IntPtr FnGetPersonaName(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate UInt64 FnCreateLobby(IntPtr self, int lobbyType, int maxMembers);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate UInt64 FnJoinLobby(IntPtr self, UInt64 lobbyId);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void FnLeaveLobby(IntPtr self, UInt64 lobbyId);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        delegate bool FnSetLobbyData(IntPtr self, UInt64 lobbyId, string key, string value);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        delegate IntPtr FnGetLobbyData(IntPtr self, UInt64 lobbyId, string key);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate UInt64 FnGetLobbyOwner(IntPtr self, UInt64 lobbyId);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void FnSetLobbyMaxMembers(IntPtr self, UInt64 lobbyId, int maxMembers);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int FnGetLobbyMemberCount(IntPtr self, UInt64 lobbyId);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate UInt64 FnGetLobbyMemberByIndex(IntPtr self, UInt64 lobbyId, int index);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate bool FnSendP2P(IntPtr self, UInt64 remote, byte[] data, uint len, int sendType, int channel);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate bool FnReadP2P(IntPtr self, byte[] dest, uint destLen, out uint readLen, out UInt64 remote, int channel);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate bool FnAcceptP2P(IntPtr self, UInt64 remote);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate bool FnCloseP2P(IntPtr self, UInt64 remote);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate bool FnGetP2PState(IntPtr self, UInt64 remote, IntPtr stateStruct);

        // ---- resolved functions ----

        static FnCreateLobby fnCreateLobby;
        static FnJoinLobby fnJoinLobby;
        static FnLeaveLobby fnLeaveLobby;
        static FnSetLobbyData fnSetLobbyData;
        static FnGetLobbyData fnGetLobbyData;
        static FnGetLobbyOwner fnGetLobbyOwner;
        static FnSetLobbyMaxMembers fnSetLobbyMaxMembers;
        static FnGetLobbyMemberCount fnGetLobbyMemberCount;
        static FnGetLobbyMemberByIndex fnGetLobbyMemberByIndex;
        static FnSendP2P fnSendP2P;
        static FnReadP2P fnReadP2P;
        static FnAcceptP2P fnAcceptP2P;
        static FnCloseP2P fnCloseP2P;
        static FnGetP2PState fnGetP2PState;
        static FnGetPersonaName fnGetPersonaName;
        static FnRunCallbacks fnRunCallbacks;
        static FnGetHSteamUser fnGetHSteamUser;

        static IntPtr matchmaking;
        static IntPtr networking;
        static IntPtr friends;
        static IntPtr hSteamApiModule;

        static NativeCallback cbLobbyCreated;
        static NativeCallback cbLobbyEnter;
        static NativeCallback cbP2PRequest;
        static bool registered;

        public static Mode CurrentMode = Mode.Unavailable;
        public static UInt64 MySteamId;

        delegate void NativeCallback(IntPtr pvParam);

        // callback ids
        const int CB_P2PSessionRequest = 508;
        const int CB_LobbyCreated = 513;
        const int CB_LobbyEnter = 514;

        const int EResult_OK = 1;

        const int EP2PSend_Unreliable = 0;
        const int EP2PSend_UnreliableNoDelay = 1;
        const int EP2PSend_Reliable = 2;
        const int EP2PSend_ReliableWithBuffering = 3;

        public static void PumpCallbacks()
        {
            if (CurrentMode == Mode.Standalone && fnRunCallbacks != null) fnRunCallbacks();
        }

        public static bool TryInit(out string error)
        {
            error = null;
            if (CurrentMode != Mode.Unavailable) return true;

            hSteamApiModule = GetModuleHandle("steam_api64");
            if (hSteamApiModule == IntPtr.Zero) hSteamApiModule = GetModuleHandle("steam_api");

            bool ownLoad = false;
            if (hSteamApiModule == IntPtr.Zero)
            {
                // Optional native package: BepInEx/plugins/SRCoop/native/
                try
                {
                    string nativeDir = System.IO.Path.Combine(
                        System.IO.Path.GetDirectoryName(typeof(SteamNative).Assembly.Location), "native");
                    SetDllDirectory(nativeDir);
                    hSteamApiModule = LoadLibrary("steam_api64");
                    if (hSteamApiModule == IntPtr.Zero) hSteamApiModule = LoadLibrary("steam_api");
                }
                catch { }
                if (hSteamApiModule == IntPtr.Zero)
                {
                    error = "Steam-режим недоступен: запустите игру из Steam (или скачайте steam-пакет, см. README).";
                    return false;
                }
                ownLoad = true;
            }

            var fnInit = GetFn<FnInit>("SteamAPI_Init");
            var fnRegister = GetFn<FnRegisterCallback>("SteamAPI_RegisterCallback");
            fnRunCallbacks = GetFn<FnRunCallbacks>("SteamAPI_RunCallbacks");
            fnGetHSteamUser = GetFn<FnGetHSteamUser>("SteamAPI_GetHSteamUser");
            var fnGetSteamID = GetFn<FnGetSteamID>("SteamAPI_ISteamUser_GetSteamID");

            if (fnRegister == null)
            {
                error = "steam_api слишком старая (нет SteamAPI_RegisterCallback). Обновите игру.";
                return false;
            }

            if (ownLoad)
            {
                // SpaceWar pattern: the caller must have steam_appid.txt (480) next to the exe.
                if (fnInit == null || !fnInit())
                {
                    error = "Steam не инициализирован. Для отдельного запуска положите steam_appid.txt (число 480) в папку игры и запустите Steam.";
                    return false;
                }
                CurrentMode = Mode.Standalone;
            }
            else
            {
                CurrentMode = Mode.GameOwned; // the game owns initialization and pumps callbacks
            }

            // interfaces
            matchmaking = GetInterface("SteamAPI_SteamMatchmaking_v009");
            networking = GetInterface("SteamAPI_SteamNetworking_v001");
            friends = GetInterfaceAny("SteamAPI_SteamFriends_", new string[] { "v017", "v016", "v015", "v014" });
            var user = GetInterfaceAny("SteamAPI_SteamUser_", new string[] { "v021", "v020", "v019", "v018", "v017" });

            if (matchmaking == IntPtr.Zero || networking == IntPtr.Zero)
            {
                error = "steam_api без нужных интерфейсов. Обновите игру до актуальной версии.";
                return false;
            }

            if (fnGetSteamID != null && user != IntPtr.Zero)
            {
                try { MySteamId = fnGetSteamID(user); } catch { MySteamId = 0; }
            }

            if (friends != IntPtr.Zero)
            {
                var fn = GetFn<FnGetPersonaName>("SteamAPI_ISteamFriends_GetPersonaName");
                if (fn != null)
                {
                    try { PersonName = PtrToString(fn(friends)); } catch { }
                }
            }

            // matchmaking functions
            fnCreateLobby = GetFn<FnCreateLobby>("SteamAPI_ISteamMatchmaking_CreateLobby");
            fnJoinLobby = GetFn<FnJoinLobby>("SteamAPI_ISteamMatchmaking_JoinLobby");
            fnLeaveLobby = GetFn<FnLeaveLobby>("SteamAPI_ISteamMatchmaking_LeaveLobby");
            fnSetLobbyData = GetFn<FnSetLobbyData>("SteamAPI_ISteamMatchmaking_SetLobbyData");
            fnGetLobbyData = GetFn<FnGetLobbyData>("SteamAPI_ISteamMatchmaking_GetLobbyData");
            fnGetLobbyOwner = GetFn<FnGetLobbyOwner>("SteamAPI_ISteamMatchmaking_GetLobbyOwner");
            fnSetLobbyMaxMembers = GetFn<FnSetLobbyMaxMembers>("SteamAPI_ISteamMatchmaking_SetLobbyMaxMembers");
            fnGetLobbyMemberCount = GetFn<FnGetLobbyMemberCount>("SteamAPI_ISteamMatchmaking_GetNumLobbyMembers");
            fnGetLobbyMemberByIndex = GetFn<FnGetLobbyMemberByIndex>("SteamAPI_ISteamMatchmaking_GetLobbyMemberByIndex");

            // P2P functions
            fnSendP2P = GetFn<FnSendP2P>("SteamAPI_ISteamNetworking_SendP2PPacket");
            fnReadP2P = GetFn<FnReadP2P>("SteamAPI_ISteamNetworking_ReadP2PPacket");
            fnAcceptP2P = GetFn<FnAcceptP2P>("SteamAPI_ISteamNetworking_AcceptP2PSessionWithUser");
            fnCloseP2P = GetFn<FnCloseP2P>("SteamAPI_ISteamNetworking_CloseP2PSessionWithUser");
            fnGetP2PState = GetFn<FnGetP2PState>("SteamAPI_ISteamNetworking_GetP2PSessionState");

            if (fnCreateLobby == null || fnJoinLobby == null || fnSendP2P == null || fnReadP2P == null || fnAcceptP2P == null)
            {
                error = "steam_api без flat-API P2P. Обновите игру до версии 2020 года или новее.";
                CurrentMode = Mode.Unavailable;
                return false;
            }

            if (!registered)
            {
                registered = true;
                cbLobbyCreated = new NativeCallback(OnLobbyCreated);
                cbLobbyEnter = new NativeCallback(OnLobbyEnter);
                cbP2PRequest = new NativeCallback(OnP2PSessionRequest);
                fnRegister(Marshal.GetFunctionPointerForDelegate(cbLobbyCreated), CB_LobbyCreated);
                fnRegister(Marshal.GetFunctionPointerForDelegate(cbLobbyEnter), CB_LobbyEnter);
                fnRegister(Marshal.GetFunctionPointerForDelegate(cbP2PRequest), CB_P2PSessionRequest);
            }

            return true;
        }

        public static string PersonName = "";

        public static bool SendP2P(UInt64 remote, byte[] data, int len, bool reliable, int channel)
        {
            if (CurrentMode == Mode.Unavailable || fnSendP2P == null || remote == 0) return false;
            int sendType = reliable ? EP2PSend_Reliable : EP2PSend_Unreliable;
            try { return fnSendP2P(networking, remote, data, (uint)len, sendType, channel); }
            catch { return false; }
        }

        public static bool ReadP2P(byte[] dest, out uint readLen, out UInt64 remote, int channel)
        {
            readLen = 0;
            remote = 0;
            if (CurrentMode == Mode.Unavailable || fnReadP2P == null) return false;
            try { return fnReadP2P(networking, dest, (uint)dest.Length, out readLen, out remote, channel); }
            catch { return false; }
        }

        public static void AcceptP2P(UInt64 remote)
        {
            if (fnAcceptP2P != null && remote != 0)
            {
                try { fnAcceptP2P(networking, remote); } catch { }
            }
        }

        public static void CloseP2P(UInt64 remote)
        {
            if (fnCloseP2P != null && remote != 0)
            {
                try { fnCloseP2P(networking, remote); } catch { }
            }
        }

        public static UInt64 CreateLobby(int lobbyType, int maxMembers)
        {
            if (fnCreateLobby == null) return 0;
            try { return fnCreateLobby(matchmaking, lobbyType, maxMembers); }
            catch { return 0; }
        }

        public static UInt64 JoinLobby(UInt64 lobbyId)
        {
            if (fnJoinLobby == null || lobbyId == 0) return 0;
            try { return fnJoinLobby(matchmaking, lobbyId); }
            catch { return 0; }
        }

        public static void LeaveLobby(UInt64 lobbyId)
        {
            if (fnLeaveLobby != null && lobbyId != 0)
            {
                try { fnLeaveLobby(matchmaking, lobbyId); } catch { }
            }
        }

        public static void SetLobbyData(UInt64 lobbyId, string key, string value)
        {
            if (fnSetLobbyData != null && lobbyId != 0)
            {
                try { fnSetLobbyData(matchmaking, lobbyId, key, value); } catch { }
            }
        }

        public static string GetLobbyData(UInt64 lobbyId, string key)
        {
            if (fnGetLobbyData == null || lobbyId == 0) return null;
            try { return PtrToString(fnGetLobbyData(matchmaking, lobbyId, key)); }
            catch { return null; }
        }

        public static UInt64 GetLobbyOwner(UInt64 lobbyId)
        {
            if (fnGetLobbyOwner == null || lobbyId == 0) return 0;
            try { return fnGetLobbyOwner(matchmaking, lobbyId); }
            catch { return 0; }
        }

        public static void SetLobbyMaxMembers(UInt64 lobbyId, int maxMembers)
        {
            if (fnSetLobbyMaxMembers != null && lobbyId != 0)
            {
                try { fnSetLobbyMaxMembers(matchmaking, lobbyId, maxMembers); } catch { }
            }
        }

        public static List<ulong> GetLobbyMembers(UInt64 lobbyId)
        {
            var result = new List<ulong>();
            if (fnGetLobbyMemberCount == null || fnGetLobbyMemberByIndex == null || lobbyId == 0) return result;
            try
            {
                int n = fnGetLobbyMemberCount(matchmaking, lobbyId);
                for (int i = 0; i < n && i < 32; i++)
                {
                    result.Add(fnGetLobbyMemberByIndex(matchmaking, lobbyId, i));
                }
            }
            catch { }
            return result;
        }

        // Returns true while the session to `remote` is considered alive.
        static IntPtr p2pStateBuf = IntPtr.Zero;

        public static bool IsP2PAlive(UInt64 remote)
        {
            if (fnGetP2PState == null) return true; // no info available: rely on timeouts
            try
            {
                if (p2pStateBuf == IntPtr.Zero) p2pStateBuf = Marshal.AllocHGlobal(64);
                if (fnGetP2PState(networking, remote, p2pStateBuf))
                {
                    byte active = Marshal.ReadByte(p2pStateBuf, 0);
                    byte connecting = Marshal.ReadByte(p2pStateBuf, 1);
                    return active != 0 || connecting != 0;
                }
                return true;
            }
            catch { return true; }
        }
        }

        // ---- callbacks ----

        static void OnLobbyCreated(IntPtr p)
        {
            try
            {
                uint result = (uint)Marshal.ReadInt32(p, 0);
                ulong lobby = (ulong)Marshal.ReadInt64(p, 8);
                SteamEvents.LobbyCreated(result, lobby);
            }
            catch { }
        }

        static void OnLobbyEnter(IntPtr p)
        {
            try
            {
                ulong lobby = (ulong)Marshal.ReadInt64(p, 0);
                ulong owner = (ulong)Marshal.ReadInt64(p, 16);
                SteamEvents.LobbyEnter(lobby, owner);
            }
            catch { }
        }

        static void OnP2PSessionRequest(IntPtr p)
        {
            try
            {
                ulong remote = (ulong)Marshal.ReadInt64(p, 0);
                SteamEvents.P2PSessionRequest(remote);
            }
            catch { }
        }

        // ---- helpers ----

        static T GetFn<T>(string name) where T : class
        {
            if (hSteamApiModule == IntPtr.Zero) return null;
            IntPtr addr = GetProcAddress(hSteamApiModule, name);
            if (addr == IntPtr.Zero) return null;
            return Marshal.GetDelegateForFunctionPointer(addr, typeof(T)) as T;
        }

        static IntPtr GetInterface(string flatName)
        {
            var fn = GetFn<FnGetInterface>(flatName);
            if (fn == null) return IntPtr.Zero;
            try { return fn(); } catch { return IntPtr.Zero; }
        }

        static IntPtr GetInterfaceAny(string prefix, string[] versions)
        {
            foreach (var v in versions)
            {
                IntPtr p = GetInterface(prefix + v);
                if (p != IntPtr.Zero) return p;
            }
            return IntPtr.Zero;
        }

        static string PtrToString(IntPtr p)
        {
            if (p == IntPtr.Zero) return "";
            return Marshal.PtrToStringAnsi(p) ?? "";
        }
    }

    // Events delivered by native callbacks; drained by SteamTransport on the main thread.
    public static class SteamEvents
    {
        public struct LobbyCreatedEv { public uint Result; public ulong LobbyId; }
        public struct LobbyEnterEv { public ulong LobbyId; public ulong OwnerId; }
        public struct P2PReqEv { public ulong RemoteId; }

        static readonly object sync = new object();
        static readonly Queue<LobbyCreatedEv> lobbyCreated = new Queue<LobbyCreatedEv>();
        static readonly Queue<LobbyEnterEv> lobbyEnter = new Queue<LobbyEnterEv>();
        static readonly Queue<P2PReqEv> p2pRequests = new Queue<P2PReqEv>();

        public static void LobbyCreated(uint result, ulong lobbyId)
        {
            lock (sync) lobbyCreated.Enqueue(new LobbyCreatedEv { Result = result, LobbyId = lobbyId });
        }

        public static void LobbyEnter(ulong lobbyId, ulong ownerId)
        {
            lock (sync) lobbyEnter.Enqueue(new LobbyEnterEv { LobbyId = lobbyId, OwnerId = ownerId });
        }

        public static void P2PSessionRequest(ulong remoteId)
        {
            lock (sync) p2pRequests.Enqueue(new P2PReqEv { RemoteId = remoteId });
        }

        public static bool TryDrain(out LobbyCreatedEv lc, out LobbyEnterEv le, out P2PReqEv pr)
        {
            lock (sync)
            {
                if (lobbyCreated.Count > 0) { lc = lobbyCreated.Dequeue(); le = new LobbyEnterEv(); pr = new P2PReqEv(); return true; }
                if (lobbyEnter.Count > 0) { lc = new LobbyCreatedEv(); le = lobbyEnter.Dequeue(); pr = new P2PReqEv(); return true; }
                if (p2pRequests.Count > 0) { lc = new LobbyCreatedEv(); le = new LobbyEnterEv(); pr = p2pRequests.Dequeue(); return true; }
                lc = new LobbyCreatedEv(); le = new LobbyEnterEv(); pr = new P2PReqEv();
                return false;
            }
        }
    }

    // Steam-based transport: lobby for discovery, legacy P2P packets for traffic.
    public class SteamTransport : ITransport
    {
        class Peer
        {
            public int key;
            public ulong steamId;
            public byte[] frameBuf = new byte[MaxPacket.Size + Framer.HeaderSize + 8];
        }

        public event Action<int> OnPeerConnected;
        public event Action<int> OnPeerDisconnected;
        public event Action<int, byte[]> OnPacket;
        public event Action<string> OnError;

        readonly Dictionary<int, Peer> peersByKey = new Dictionary<int, Peer>();
        readonly Dictionary<ulong, Peer> peersBySteamId = new Dictionary<ulong, Peer>();
        readonly object sync = new object();

        public const int Channel = 3;
        public bool IsActive { get { return active; } }

        public string ConnectionInfo
        {
            get { return lobbyReady && isHost ? lobbyId.ToString() : ""; }
        }

        bool active;
        bool isHost;
        ulong lobbyId;
        ulong ownerId;
        int nextKey = 1;
        string pendingError;
        bool waitingLobbyEnter;
        bool lobbyReady;

        public void StartHost(int lobbyType)
        {
            if (!SteamNative.TryInit(out pendingError))
            {
                Fail(pendingError);
                return;
            }
            isHost = true;
            connectTimeout = Time.time + 15f;
            ulong id = SteamNative.CreateLobby(lobbyType, 8);
            if (id == 0)
            {
                Fail("Steam не смог создать комнату.");
                return;
            }
            lobbyId = id;
            waitingLobbyEnter = true;
            active = true;
        }

        public void StartGuest(string lobbyCode, int port)
        {
            if (!SteamNative.TryInit(out pendingError))
            {
                Fail(pendingError);
                return;
            }
            isHost = false;
            ulong lobby;
            if (!ulong.TryParse((lobbyCode ?? "").Trim(), out lobby) || lobby == 0)
            {
                Fail("Неверный код комнаты. Код — это число, которое показывает хост.");
                return;
            }
            ulong handle = SteamNative.JoinLobby(lobby);
            if (handle == 0)
            {
                Fail("Steam отклонил подключение к комнате.");
                return;
            }
            waitingLobbyEnter = true;
            active = true;
            connectTimeout = Time.time + 20f;
        }

        float connectTimeout;
        public void Send(int peer, byte[] payload, bool reliable)
        {
            Peer p;
            lock (sync) peersByKey.TryGetValue(peer, out p);
            if (p != null) SendP2P(p.steamId, payload, reliable);
        }

        public void Broadcast(byte[] payload, bool reliable, int exceptPeer)
        {
            Peer[] list;
            lock (sync)
            {
                list = new Peer[peersBySteamId.Count];
                peersBySteamId.Values.CopyTo(list, 0);
            }
            foreach (var p in list)
            {
                if (p.key != exceptPeer) SendP2P(p.steamId, payload, reliable);
            }
        }

        public void Dispose()
        {
            if (lobbyId != 0)
            {
                SteamNative.LeaveLobby(lobbyId);
                lobbyId = 0;
            }
            Peer[] list;
            lock (sync)
            {
                list = new Peer[peersBySteamId.Count];
                peersBySteamId.Values.CopyTo(list, 0);
                peersBySteamId.Clear();
                peersByKey.Clear();
            }
            foreach (var p in list)
            {
                SteamNative.CloseP2P(p.steamId);
            }
            active = false;
        }

        public void Tick()
        {
            if (!active) return;

            // Pump our own callbacks only if we initialized Steam ourselves.
            SteamNative.PumpCallbacks();

            SteamEvents.LobbyCreatedEv lc;
            SteamEvents.LobbyEnterEv le;
            SteamEvents.P2PReqEv pr;
            while (SteamEvents.TryDrain(out lc, out le, out pr))
            {
                if (lc.Result != 0)
                {
                    if (lc.Result == 1)
                    {
                        lobbyId = lc.LobbyId;
                        lobbyReady = true;
                        SteamNative.SetLobbyData(lobbyId, "srcoop", MaxPacket.ProtocolVersion.ToString());
                        SteamNative.SetLobbyMaxMembers(lobbyId, 8);
                        waitingLobbyEnter = false;
                    }
                    else
                    {
                        Fail("Steam отклонил создание комнаты (код ошибки " + lc.Result + ").");
                        return;
                    }
                }
                if (le.LobbyId != 0)
                {
                    waitingLobbyEnter = false;
                    lobbyId = le.LobbyId;
                    lobbyReady = true;
                    ownerId = le.OwnerId;
                    if (isHost)
                    {
                        // Re-apply roster limits once the lobby is ours.
                        SteamNative.SetLobbyMaxMembers(lobbyId, 8);
                    }
                }
                if (pr.RemoteId != 0)
                {
                    SteamNative.AcceptP2P(pr.RemoteId);
                }
            }

            if (waitingLobbyEnter && Time.time > connectTimeout)
            {
                Fail("Не удалось подключиться к Steam-комнате (таймаут). Проверьте код и запущенный Steam.");
                return;
            }

            // Guest: once in the lobby, open a P2P channel to the host.
            if (!isHost && lobbyReady && ownerId != 0 && GetPeer(ownerId) == null)
            {
                RegisterPeer(ownerId);
                if (OnPeerConnected != null) OnPeerConnected(GetPeer(ownerId).key);
                SRCoopLog.Info("Steam: connected to host " + ownerId);
            }

            // Drain P2P packets.
            byte[] buf = new byte[MaxPacket.Size];
            for (int i = 0; i < 64; i++)
            {
                uint read;
                UInt64 remote;
                if (!SteamNative.ReadP2P(buf, out read, out remote, Channel)) break;
                if (read > MaxPacket.Size) continue;

                if (remote == 0) continue;
                Peer p = GetPeer(remote);
                if (p == null)
                {
                    // Packet from a new peer (host accepting a guest session).
                    if (isHost)
                    {
                        RegisterPeer(remote);
                        p = GetPeer(remote);
                        if (OnPeerConnected != null && p != null) OnPeerConnected(p.key);
                    }
                    else
                    {
                        continue;
                    }
                }

                var payload = new byte[read];
                Buffer.BlockCopy(buf, 0, payload, 0, (int)read);
                if (OnPacket != null) OnPacket(p.key, payload);
            }
        }

        Peer GetPeer(ulong steamId)
        {
            Peer p;
            lock (sync) peersBySteamId.TryGetValue(steamId, out p);
            return p;
        }

        void RegisterPeer(ulong steamId)
        {
            lock (sync)
            {
                if (peersBySteamId.ContainsKey(steamId)) return;
                var p = new Peer { key = nextKey++, steamId = steamId };
                peersBySteamId[steamId] = p;
                peersByKey[p.key] = p;
            }
        }

        void SendP2P(ulong steamId, byte[] payload, bool reliable)
        {
            // Build the frame into a fresh buffer: P2P is async, the buffer must stay valid.
            int total = payload.Length + Framer.HeaderSize;
            byte[] frame = new byte[total];
            Framer.Encode(payload, frame, out total);
            SteamNative.SendP2P(steamId, frame, total, reliable, Channel);
        }

        void Fail(string message)
        {
            SRCoopLog.Info("Steam error: " + message);
            Dispose();
            if (OnError != null) OnError(message);
        }
    }
}
