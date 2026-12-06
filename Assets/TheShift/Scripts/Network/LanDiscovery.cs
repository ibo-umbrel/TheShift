using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace TheShift.Network
{
    /// <summary>A game found on the local network.</summary>
    public sealed class LanHostInfo
    {
        public IPEndPoint EndPoint;
        public string WorldName;
        public int Level;
        public int Players;
        public int MaxPlayers;
        public long LastSeenMs;

        public bool Full => Players >= MaxPlayers;
    }

    /// <summary>
    /// Finds games on the local network the way Minecraft does: an open world broadcasts a small UDP beacon every
    /// second, and the join screen listens for them.
    /// </summary>
    public static class LanDiscovery
    {
        private const long ForgetAfterMs = 4000;
        private static readonly Stopwatch Clock = Stopwatch.StartNew();

        // ---------------------------------------------------------------- announcing

        public sealed class Announcer : IDisposable
        {
            private readonly UdpClient _udp;
            private readonly IPEndPoint _broadcast = new IPEndPoint(IPAddress.Broadcast, GameConfig.LanDiscoveryPort);
            private readonly IPEndPoint _loopback = new IPEndPoint(IPAddress.Loopback, GameConfig.LanDiscoveryPort);

            public Announcer()
            {
                _udp = new UdpClient { EnableBroadcast = true };
            }

            public void Announce(int gamePort, string hostName, int players, int maxPlayers, int level)
            {
                string text = $"{LanProtocol.DiscoveryTag}|{LanProtocol.Version}|{gamePort}|{players}|{maxPlayers}|{level}|{hostName}";
                byte[] data = Encoding.UTF8.GetBytes(text);
                try
                {
                    _udp.Send(data, data.Length, _broadcast);
                    // Also announce on this machine, so a second copy of the game here can join for testing.
                    _udp.Send(data, data.Length, _loopback);
                }
                catch (SocketException)
                {
                    // No network right now; keep trying on the next beat.
                }
            }

            public void Dispose()
            {
                _udp.Close();
            }
        }

        // ---------------------------------------------------------------- listening

        public sealed class Listener : IDisposable
        {
            private readonly UdpClient _udp;
            private readonly Dictionary<string, LanHostInfo> _hosts = new Dictionary<string, LanHostInfo>();
            private readonly object _lock = new object();
            private volatile bool _stopped;

            public string Error { get; }

            public Listener()
            {
                try
                {
                    _udp = new UdpClient { ExclusiveAddressUse = false };
                    _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    _udp.Client.Bind(new IPEndPoint(IPAddress.Any, GameConfig.LanDiscoveryPort));
                    new Thread(ReceiveLoop) { IsBackground = true, Name = "LAN discovery" }.Start();
                }
                catch (SocketException e)
                {
                    Error = e.Message;
                    _stopped = true;
                }
            }

            public List<LanHostInfo> Snapshot()
            {
                long now = Clock.ElapsedMilliseconds;
                var list = new List<LanHostInfo>();
                lock (_lock)
                {
                    foreach (var host in _hosts.Values)
                    {
                        if (now - host.LastSeenMs < ForgetAfterMs)
                        {
                            list.Add(host);
                        }
                    }
                }
                list.Sort((a, b) => string.Compare(a.WorldName, b.WorldName, StringComparison.OrdinalIgnoreCase));
                return list;
            }

            private void ReceiveLoop()
            {
                var from = new IPEndPoint(IPAddress.Any, 0);
                while (!_stopped)
                {
                    try
                    {
                        byte[] data = _udp.Receive(ref from);
                        Parse(Encoding.UTF8.GetString(data), from.Address);
                    }
                    catch (Exception)
                    {
                        if (_stopped)
                        {
                            return;
                        }
                    }
                }
            }

            private void Parse(string text, IPAddress address)
            {
                string[] parts = text.Split(new[] { '|' }, 7);
                if (parts.Length < 7 || parts[0] != LanProtocol.DiscoveryTag)
                {
                    return;
                }
                if (!int.TryParse(parts[1], out int version) || version != LanProtocol.Version)
                {
                    return;
                }
                if (!int.TryParse(parts[2], out int port) || !int.TryParse(parts[3], out int players) || !int.TryParse(parts[4], out int max) ||
                    !int.TryParse(parts[5], out int level))
                {
                    return;
                }
                // The same world heard on loopback and on the network card is one entry.
                string key = parts[6] + "|" + port;
                bool loopback = IPAddress.IsLoopback(address);
                lock (_lock)
                {
                    if (!_hosts.TryGetValue(key, out var host))
                    {
                        host = new LanHostInfo();
                        _hosts[key] = host;
                    }
                    if (host.EndPoint == null || !loopback || IPAddress.IsLoopback(host.EndPoint.Address))
                    {
                        host.EndPoint = new IPEndPoint(address, port);
                    }
                    host.WorldName = $"{LanProtocol.CleanName(parts[6])}'s sky  ·  level {level}";
                    host.Level = level;
                    host.Players = players;
                    host.MaxPlayers = max;
                    host.LastSeenMs = Clock.ElapsedMilliseconds;
                }
            }

            public void Dispose()
            {
                _stopped = true;
                _udp?.Close();
            }
        }
    }
}
