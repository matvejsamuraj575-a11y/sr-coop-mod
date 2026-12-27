using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace SRCoop
{
    // Plain TCP star topology: host listens, guests connect.
    // Works over LAN, Radmin VPN, Hamachi and port forwarding.
    // All events are marshalled to the Unity main thread in Tick().

    public class TcpTransport : ITransport
    {
        class Peer
        {
            public int key;
            public TcpClient client;
            public NetworkStream stream;
            public byte[] readBuf = new byte[MaxPacket.Size + Framer.HeaderSize];
            public int readLen;
            public byte[] frameBuf = new byte[MaxPacket.Size + Framer.HeaderSize];
            public readonly object writeLock = new object();
        }

        class QueuedItem
        {
            public int type; // 0 connect, 1 disconnect, 2 packet
            public int peer;
            public byte[] payload;
        }

        readonly object sync = new object();
        readonly Queue<QueuedItem> incoming = new Queue<QueuedItem>();
        readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();

        public event Action<int> OnPeerConnected;
        public event Action<int> OnPeerDisconnected;
        public event Action<int, byte[]> OnPacket;
        public event Action<string> OnError;

        TcpListener listener;
        Peer guestPeer;
        int nextKey = 1;
        int hostPort;
        bool isHost;
        bool active;

        public bool IsActive { get { return active; } }

        public string ConnectionInfo
        {
            get
            {
                if (!active || !isHost) return "";
                return DescribeLocalAddresses() + ":" + hostPort;
            }
        }

        public static string DescribeLocalAddresses()
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork)
                    {
                        if (sb.Length > 0) sb.Append(", ");
                        sb.Append(ip.ToString());
                    }
                }
                return sb.Length > 0 ? sb.ToString() : "не найден";
            }
            catch
            {
                return "не найден";
            }
        }

        public void StartHost(int port)
        {
            try
            {
                listener = new TcpListener(IPAddress.Any, port);
                listener.Start(8);
                hostPort = port;
                isHost = true;
                active = true;
                BeginAccept();
                SRCoopLog.Info("TCP host listening on port " + port);
            }
            catch (Exception e)
            {
                Fail("Не удалось открыть порт " + port + ": " + e.Message);
            }
        }

        public void StartGuest(string address, int port)
        {
            try
            {
                isHost = false;
                IPAddress ip;
                if (!IPAddress.TryParse(address, out ip))
                {
                    var entry = Dns.GetHostEntry(address);
                    if (entry == null || entry.AddressList.Length == 0)
                    {
                        Fail("Не удалось найти адрес: " + address);
                        return;
                    }
                    ip = entry.AddressList[0];
                }

                var client = new TcpClient();
                client.NoDelay = true;
                var peer = new Peer { key = nextKey++, client = client };
                guestPeer = peer;
                active = true;
                client.BeginConnect(ip, port, delegate(IAsyncResult ar)
                {
                    Peer p = (Peer)ar.AsyncState;
                    try
                    {
                        p.client.EndConnect(ar);
                        p.stream = p.client.GetStream();
                        BeginRead(p);
                        lock (sync) incoming.Enqueue(new QueuedItem { type = 0, peer = p.key });
                        SRCoopLog.Info("TCP connected to " + address + ":" + port);
                    }
                    catch (Exception e)
                    {
                        lock (sync) incoming.Enqueue(new QueuedItem { type = 1, peer = p.key });
                        Fail("Не удалось подключиться: " + e.Message);
                    }
                }, peer);
            }
            catch (Exception e)
            {
                Fail("Ошибка подключения: " + e.Message);
            }
        }

        public void Send(int peer, byte[] payload, bool reliable)
        {
            Peer p;
            lock (sync) peers.TryGetValue(peer, out p);
            if (p != null) SendTo(p, payload);
        }

        public void Broadcast(byte[] payload, bool reliable, int exceptPeer)
        {
            Peer[] list;
            lock (sync)
            {
                list = new Peer[peers.Count];
                peers.Values.CopyTo(list, 0);
            }
            foreach (var p in list)
            {
                if (p.key != exceptPeer) SendTo(p, payload);
            }
        }

        public void Kick(int peer)
        {
            Peer p;
            lock (sync) peers.TryGetValue(peer, out p);
            if (p != null) ClosePeer(p);
        }

        public void Tick()
        {
            while (true)
            {
                QueuedItem item;
                lock (sync)
                {
                    if (incoming.Count == 0) return;
                    item = incoming.Dequeue();
                }
                if (item.type == 0) { if (OnPeerConnected != null) OnPeerConnected(item.peer); }
                else if (item.type == 1) { if (OnPeerDisconnected != null) OnPeerDisconnected(item.peer); }
                else if (item.type == 2)
                {
                    if (OnPacket != null) OnPacket(item.peer, item.payload);
                }
            }
        }

        public void Dispose()
        {
            active = false;
            if (listener != null)
            {
                try { listener.Stop(); } catch { }
                listener = null;
            }
            Peer[] list;
            lock (sync)
            {
                list = new Peer[peers.Count];
                peers.Values.CopyTo(list, 0);
                peers.Clear();
            }
            foreach (var p in list) ClosePeer(p);
            guestPeer = null;
        }

        // ---- internals ----

        void BeginAccept()
        {
            if (!active || listener == null) return;
            try
            {
                listener.BeginAcceptTcpClient(delegate(IAsyncResult ar)
                {
                    TcpListener l = (TcpListener)ar.AsyncState;
                    TcpClient client = null;
                    try
                    {
                        client = l.EndAcceptTcpClient(ar);
                    }
                    catch (ObjectDisposedException) { return; }
                    catch (Exception e)
                    {
                        SRCoopLog.Info("Accept failed: " + e.Message);
                        return;
                    }

                    if (!active)
                    {
                        try { client.Close(); } catch { }
                        return;
                    }

                    client.NoDelay = true;
                    var peer = new Peer { key = nextKey++, client = client };
                    bool full;
                    lock (sync)
                    {
                        full = peers.Count >= 15;
                        if (!full) peers[peer.key] = peer;
                    }
                    if (full)
                    {
                        try { client.Close(); } catch { }
                        SRCoopLog.Info("Rejected connection: too many players");
                    }
                    else
                    {
                        SRCoopLog.Info("TCP client connected, key=" + peer.key);
                        BeginRead(peer);
                        lock (sync) incoming.Enqueue(new QueuedItem { type = 0, peer = peer.key });
                    }

                    if (active) BeginAccept();
                }, listener);
            }
            catch (Exception e)
            {
                Fail("Ошибка приёма подключений: " + e.Message);
            }
        }

        void BeginRead(Peer p)
        {
            if (!active) return;
            try
            {
                p.stream.BeginRead(p.readBuf, p.readLen, p.readBuf.Length - p.readLen, delegate(IAsyncResult ar)
                {
                    Peer peer = (Peer)ar.AsyncState;
                    int n;
                    try
                    {
                        n = peer.stream.EndRead(ar);
                    }
                    catch (Exception)
                    {
                        DisconnectPeer(peer);
                        return;
                    }
                    if (n == 0)
                    {
                        DisconnectPeer(peer);
                        return;
                    }
                    peer.readLen += n;

                    // extract complete frames
                    int pos = 0;
                    while (peer.readLen - pos >= Framer.HeaderSize)
                    {
                        int len = peer.readBuf[pos] | (peer.readBuf[pos + 1] << 8);
                        if (len > MaxPacket.Size)
                        {
                            DisconnectPeer(peer);
                            return;
                        }
                        if (peer.readLen - pos < Framer.HeaderSize + len) break;
                        var payload = new byte[len];
                        Buffer.BlockCopy(peer.readBuf, pos + Framer.HeaderSize, payload, 0, len);
                        lock (sync) incoming.Enqueue(new QueuedItem { type = 2, peer = peer.key, payload = payload });
                        pos += Framer.HeaderSize + len;
                    }
                    if (pos > 0)
                    {
                        Array.Copy(peer.readBuf, pos, peer.readBuf, 0, peer.readLen - pos);
                        peer.readLen -= pos;
                    }

                    BeginRead(peer);
                }, p);
            }
            catch (Exception)
            {
                DisconnectPeer(p);
            }
        }

        void SendTo(Peer p, byte[] payload)
        {
            try
            {
                Framer.Encode(payload, p.frameBuf, out int total);
                lock (p.writeLock)
                {
                    p.stream.BeginWrite(p.frameBuf, 0, total, delegate(IAsyncResult ar)
                    {
                        try { ((NetworkStream)ar.AsyncState).EndWrite(ar); }
                        catch { }
                    }, p.stream);
                }
            }
            catch (Exception)
            {
                DisconnectPeer(p);
            }
        }

        void DisconnectPeer(Peer p)
        {
            bool removed;
            lock (sync) removed = peers.Remove(p.key);
            if (!removed) return;
            ClosePeer(p);
            lock (sync) incoming.Enqueue(new QueuedItem { type = 1, peer = p.key });
        }

        void ClosePeer(Peer p)
        {
            if (p == null) return;
            if (p.stream != null) { try { p.stream.Close(); } catch { } }
            if (p.client != null) { try { p.client.Close(); } catch { } }
        }

        void Fail(string message)
        {
            SRCoopLog.Info("TCP error: " + message);
            if (OnError != null) OnError(message);
            Dispose();
        }
    }
}
