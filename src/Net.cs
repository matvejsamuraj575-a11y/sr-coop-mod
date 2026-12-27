using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace SRCoop
{
    // ---- packet types ----

    public enum PacketType : byte
    {
        Hello = 1,        // guest -> host: player name
        Welcome = 2,      // host  -> new guest: assigned id + roster
        Join = 3,         // host  -> everyone: new player
        Leave = 4,        // host  -> everyone: player left (payload: id + reason)
        Pos = 5,          // any   -> everyone (host relays): x,y,z,yaw
        Chat = 6,         // any   -> everyone (host relays): senderId + text
        Heartbeat = 7,    // keepalive
        Kick = 8          // host -> guest: deny (reason)
    }

    public static class MaxPacket
    {
        public const int Size = 4096;      // hard cap on a single frame payload
        public const int NameLen = 24;
        public const int ChatLen = 120;
        public const byte ProtocolVersion = 1;
    }

    // ---- binary helpers ----

    public class NetReader
    {
        public readonly byte[] data;
        public int pos;

        public NetReader(byte[] data, int pos = 0)
        {
            this.data = data;
            this.pos = pos;
        }

        public int Remaining { get { return data.Length - pos; } }

        public bool ReadByte(out byte v)
        {
            if (pos + 1 > data.Length) { v = 0; return false; }
            v = data[pos++];
            return true;
        }

        public bool ReadUInt16(out ushort v)
        {
            if (pos + 2 > data.Length) { v = 0; return false; }
            v = (ushort)(data[pos] | (data[pos + 1] << 8));
            pos += 2;
            return true;
        }

        public bool ReadInt32(out int v)
        {
            uint u;
            if (!ReadUInt32(out u)) { v = 0; return false; }
            v = (int)u;
            return true;
        }

        public bool ReadUInt32(out uint v)
        {
            if (pos + 4 > data.Length) { v = 0; return false; }
            v = (uint)(data[pos] | (data[pos + 1] << 8) | (data[pos + 2] << 16) | (data[pos + 3] << 24));
            pos += 4;
            return true;
        }

        public bool ReadUInt64(out ulong v)
        {
            if (pos + 8 > data.Length) { v = 0; return false; }
            v = (ulong)data[pos]
              | ((ulong)data[pos + 1] << 8)
              | ((ulong)data[pos + 2] << 16)
              | ((ulong)data[pos + 3] << 24)
              | ((ulong)data[pos + 4] << 32)
              | ((ulong)data[pos + 5] << 40)
              | ((ulong)data[pos + 6] << 48)
              | ((ulong)data[pos + 7] << 56);
            pos += 8;
            return true;
        }

        public bool ReadFloat(out float f)
        {
            uint u;
            if (!ReadUInt32(out u)) { f = 0f; return false; }
            f = BitConverter.ToSingle(BitConverter.GetBytes(u), 0);
            return true;
        }

        // Length-prefixed UTF-8 string, hard-capped.
        public bool ReadString(int maxLen, out string s)
        {
            ushort len;
            if (!ReadUInt16(out len) || len > maxLen || len > Remaining) { s = null; return false; }
            s = Encoding.UTF8.GetString(data, pos, len);
            pos += len;
            return true;
        }
    }

    public class NetWriter
    {
        readonly MemoryStream ms;
        readonly BinaryWriter bw;

        public NetWriter()
        {
            ms = new MemoryStream(MaxPacket.Size);
            bw = new BinaryWriter(ms);
        }

        public NetWriter(byte type)
        {
            ms = new MemoryStream(MaxPacket.Size);
            bw = new BinaryWriter(ms);
            bw.Write(type);
        }

        public byte[] ToArray() { return ms.ToArray(); }
        public int Length { get { return (int)ms.Length; } }

        public void Write(byte v) { bw.Write(v); }
        public void Write(ushort v) { bw.Write(v); }
        public void Write(int v) { bw.Write(v); }
        public void Write(uint v) { bw.Write(v); }
        public void Write(ulong v) { bw.Write(v); }
        public void Write(float v) { bw.Write(v); }

        public void Write(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s == null ? "" : s);
            ushort len = (ushort)Mathf.Min(b.Length, MaxPacket.ChatLen);
            bw.Write(len);
            bw.Write(b, 0, len);
        }
    }

    // ---- transport interface ----

    public interface ITransport : IDisposable
    {
        // All events are raised on the Unity main thread inside Tick().
        event Action<int> OnPeerConnected;      // transport-local key
        event Action<int> OnPeerDisconnected;   // transport-local key
        event Action<int, byte[]> OnPacket;     // transport-local key, framed payload
        event Action<string> OnError;           // fatal, transport shuts down after this

        bool IsActive { get; }

        // Human-readable info to share with friends (address:port or lobby code).
        // Empty while the transport is not ready.
        string ConnectionInfo { get; }

        void StartHost(int port);
        void StartGuest(string address, int port);

        void Send(int peer, byte[] payload, bool reliable);
        void Broadcast(byte[] payload, bool reliable, int exceptPeer);

        // Poll from Unity Update; flushes queued events from background threads.
        void Tick();
    }

    // ---- frame codec (2-byte little-endian length + payload) ----

    public static class Framer
    {
        public const int HeaderSize = 2;

        public static void Encode(byte[] payload, byte[] outBuf, out int outLen)
        {
            outLen = payload.Length + HeaderSize;
            outBuf[0] = (byte)(payload.Length & 0xFF);
            outBuf[1] = (byte)((payload.Length >> 8) & 0xFF);
            Buffer.BlockCopy(payload, 0, outBuf, HeaderSize, payload.Length);
        }

        public static int PeekLength(byte[] buf, int offset, int available)
        {
            if (available < HeaderSize) return 0;
            int len = buf[offset] | (buf[offset + 1] << 8);
            return len;
        }
    }

    // ---- player registry ----

    public class PlayerInfo
    {
        public int Id;
        public string Name;
        public Color Color;
        public RemoteAvatar Avatar;
        public float LastSeen;
        public Vector3 TargetPos;
        public float TargetYaw;
        public bool HasTarget;
    }

    public static class Palette
    {
        static readonly Color[] colors = new Color[]
        {
            new Color(0.25f, 0.90f, 0.35f),
            new Color(1.00f, 0.55f, 0.10f),
            new Color(0.30f, 0.65f, 1.00f),
            new Color(0.95f, 0.30f, 0.90f),
            new Color(1.00f, 0.90f, 0.20f),
            new Color(0.30f, 1.00f, 1.00f),
            new Color(1.00f, 0.35f, 0.35f),
            new Color(0.60f, 0.40f, 1.00f)
        };

        public static Color ForId(int id)
        {
            return colors[Mathf.Abs(id - 1) % colors.Length];
        }
    }

    public static class NameSanitizer
    {
        public static string Clean(string raw, string fallback)
        {
            if (string.IsNullOrEmpty(raw)) return fallback;
            var sb = new StringBuilder();
            foreach (char c in raw)
            {
                if (c == '\n' || c == '\r' || c == '\t' || char.IsControl(c)) continue;
                sb.Append(c);
                if (sb.Length >= MaxPacket.NameLen) break;
            }
            string s = sb.ToString().Trim();
            return s.Length == 0 ? fallback : s;
        }
    }
}
