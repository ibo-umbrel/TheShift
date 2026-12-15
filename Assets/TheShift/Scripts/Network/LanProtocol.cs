using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace TheShift.Network
{
    /// <summary>Messages exchanged over a LAN game's TCP connection. The host is authoritative and relays to guests.</summary>
    public enum LanMessage : byte
    {
        /// <summary>Guest to host: protocol version and player name.</summary>
        Hello = 1,
        /// <summary>Host to guest: assigned id, world clock, whale position, players present and every block edit so far.</summary>
        Welcome = 2,
        /// <summary>Host to guest: the join was refused (world full, wrong version).</summary>
        Reject = 3,
        PlayerJoined = 4,
        PlayerLeft = 5,
        /// <summary>Either way: where a player is and what they are doing. The host relays guests' states.</summary>
        PlayerState = 6,
        /// <summary>Either way: a block was mined or placed.</summary>
        BlockSet = 7,
        /// <summary>Host to guests: the world clock and the whale's place on its loop, every few seconds.</summary>
        WorldSync = 8
    }

    [Flags]
    public enum LanPlayerFlags : byte
    {
        None = 0,
        Torch = 1,
        Sneaking = 2,
        Grounded = 4
    }

    public static class LanProtocol
    {
        // 2: the discovery beacon and the hello carry the level, since host and guest must build the same world.
        // 3: level 2 is the rime spindle, and a world on level 2 holds levels 1 and 2 as one continuous world.
        // 4: the rime spindle is gone; the climb has only the levels in the current catalog.
        public const int Version = 4;
        public const string DiscoveryTag = "THESHIFT";
        /// <summary>Largest message accepted from the network; the welcome with a big edit log stays far below it.</summary>
        public const int MaxMessageBytes = 4 * 1024 * 1024;
        public const int MaxNameLength = 16;

        /// <summary>Keeps names printable in the pixel font and short enough for a name tag.</summary>
        public static string CleanName(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in name ?? "")
            {
                if (sb.Length >= MaxNameLength)
                {
                    break;
                }
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == ' ' || c == '-' || c == '_')
                {
                    sb.Append(c);
                }
            }
            string clean = sb.ToString().Trim();
            return clean.Length > 0 ? clean : "Climber";
        }
    }

    /// <summary>Builds one framed message: a 4-byte length, the message type, then the payload.</summary>
    public sealed class PacketWriter
    {
        private readonly MemoryStream _stream = new MemoryStream(64);
        private readonly BinaryWriter _writer;

        public PacketWriter(LanMessage type)
        {
            _writer = new BinaryWriter(_stream, Encoding.UTF8);
            _writer.Write(0);
            _writer.Write((byte)type);
        }

        public PacketWriter Byte(byte v) { _writer.Write(v); return this; }
        public PacketWriter Int(int v) { _writer.Write(v); return this; }
        public PacketWriter Short(short v) { _writer.Write(v); return this; }
        public PacketWriter Float(float v) { _writer.Write(v); return this; }
        public PacketWriter String(string v) { _writer.Write(v ?? ""); return this; }

        public PacketWriter Vector(Vector3 v)
        {
            _writer.Write(v.x);
            _writer.Write(v.y);
            _writer.Write(v.z);
            return this;
        }

        public PacketWriter Cell(Vector3Int c)
        {
            _writer.Write((short)c.x);
            _writer.Write((short)c.y);
            _writer.Write((short)c.z);
            return this;
        }

        public byte[] ToFrame()
        {
            _writer.Flush();
            byte[] frame = _stream.ToArray();
            int length = frame.Length - 4;
            frame[0] = (byte)length;
            frame[1] = (byte)(length >> 8);
            frame[2] = (byte)(length >> 16);
            frame[3] = (byte)(length >> 24);
            return frame;
        }
    }

    /// <summary>Reads one received message (type byte followed by payload).</summary>
    public sealed class PacketReader
    {
        private readonly BinaryReader _reader;

        public LanMessage Type { get; }

        public PacketReader(byte[] message)
        {
            _reader = new BinaryReader(new MemoryStream(message), Encoding.UTF8);
            Type = (LanMessage)_reader.ReadByte();
        }

        public byte Byte() => _reader.ReadByte();
        public int Int() => _reader.ReadInt32();
        public short Short() => _reader.ReadInt16();
        public float Float() => _reader.ReadSingle();
        public string String() => _reader.ReadString();
        public Vector3 Vector() => new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
        public Vector3Int Cell() => new Vector3Int(_reader.ReadInt16(), _reader.ReadInt16(), _reader.ReadInt16());
    }
}
