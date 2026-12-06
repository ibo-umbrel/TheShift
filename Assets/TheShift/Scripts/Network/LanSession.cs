using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using TheShift.Audio;
using TheShift.Environment;
using TheShift.Player;
using TheShift.World;
using UnityEngine;

namespace TheShift.Network
{
    public enum LanMode
    {
        Offline,
        Host,
        Joining,
        Guest
    }

    /// <summary>
    /// LAN multiplayer in the spirit of Minecraft's "Open to LAN": a player opens their world from the pause menu and
    /// up to four others on the same network find it on the join screen. The host owns the world: it keeps every
    /// block edit so late arrivals see the same islands, relays each player's movement to the others and keeps the
    /// sunset and the whale in step for everyone.
    /// </summary>
    public sealed class LanSession : MonoBehaviour
    {
        public static LanSession Instance { get; private set; }

        /// <summary>Why the last game ended, shown on the title screen after it reloads.</summary>
        public static string LastDisconnectReason;
        /// <summary>A world picked from the list that is on another level: joined once the reload has built that level.</summary>
        public static IPEndPoint PendingJoin;

        private sealed class Peer
        {
            public LanConnection Connection;
            public byte Id;
            public string Name;
            public bool Welcomed;
            public bool Dropped;
            public float ConnectedAt;
        }

        public LanMode Mode { get; private set; } = LanMode.Offline;
        public bool Online => Mode == LanMode.Host || Mode == LanMode.Guest;
        public string LocalName { get; private set; }
        /// <summary>Host only: the TCP port this world listens on (the default, or the next free one).</summary>
        public int HostPort { get; private set; }
        /// <summary>Host only: this computer's address on the local network, for friends using Direct connect.</summary>
        public string HostAddress { get; private set; }
        public int PlayerCount => 1 + _avatars.Count;
        public IEnumerable<RemotePlayer> Remotes => _avatars.Values;

        /// <summary>Guest only: the world clock and whale position the host sent with the welcome.</summary>
        public float WelcomeTimeOfDay { get; private set; }
        public float WelcomeWhaleDistance { get; private set; }

        public event Action Joined;
        public event Action<string> JoinFailed;
        public event Action<string> Disconnected;
        public event Action<string> Notice;

        private GameWorld _world;
        private PlayerController _player;
        private PlayerInteraction _interaction;
        private PlayerTorch _torch;
        private DayNightCycle _cycle;
        private WhaleController _whale;
        private Material _avatarMaterial;

        private byte _localId;
        private readonly Dictionary<byte, RemotePlayer> _avatars = new Dictionary<byte, RemotePlayer>();
        // Final state of every cell changed since the game started, for players who join later.
        private readonly Dictionary<Vector3Int, BlockType> _edits = new Dictionary<Vector3Int, BlockType>();
        private bool _applyingRemote;

        // Host.
        private TcpListener _listener;
        private readonly ConcurrentQueue<TcpClient> _accepted = new ConcurrentQueue<TcpClient>();
        private readonly List<Peer> _peers = new List<Peer>();
        private LanDiscovery.Announcer _announcer;
        private float _nextAnnounce;
        private float _nextSync;
        private volatile bool _hosting;

        // Guest.
        private LanConnection _host;
        private TcpClient _connecting;
        private Task _connectTask;
        private float _connectStarted;

        private float _nextState;

        private const float ConnectTimeout = 5f;
        private const float HelloTimeout = 5f;
        private const float SyncInterval = 2f;

        private void Awake()
        {
            Instance = this;
            LocalName = LanProtocol.CleanName(System.Environment.UserName);
        }

        public void Initialise(GameWorld world, PlayerController player, PlayerInteraction interaction, PlayerTorch torch, DayNightCycle cycle, WhaleController whale)
        {
            _world = world;
            _player = player;
            _interaction = interaction;
            _torch = torch;
            _cycle = cycle;
            _whale = whale;
            _avatarMaterial = new Material(Resources.Load<Shader>("Shaders/ShiftVertexLit")) { name = "Climber" };
            _world.BlockChanged += OnWorldBlockChanged;
            _interaction.BlockBroken += (cell, _) => OnLocalEdit(cell, BlockType.Air);
            _interaction.BlockPlaced += OnLocalEdit;
        }

        // ---------------------------------------------------------------- starting

        /// <summary>Opens this world to the local network.</summary>
        public bool Host(out string error)
        {
            error = null;
            if (Mode != LanMode.Offline)
            {
                error = "Already online";
                return false;
            }
            // Like Minecraft, fall back to the next free port when the usual one is taken, so a second world can be
            // opened on the same computer.
            for (int port = GameConfig.LanGamePort; port < GameConfig.LanGamePort + GameConfig.LanPortRange; port++)
            {
                try
                {
                    _listener = new TcpListener(IPAddress.Any, port);
                    _listener.Start();
                    HostPort = port;
                    break;
                }
                catch (SocketException e)
                {
                    _listener?.Stop();
                    _listener = null;
                    if (e.SocketErrorCode != SocketError.AddressAlreadyInUse)
                    {
                        error = e.Message;
                        return false;
                    }
                }
            }
            if (_listener == null)
            {
                error = "No free network port to open the world on";
                return false;
            }
            _announcer = new LanDiscovery.Announcer();
            HostAddress = FindLocalAddress();
            _hosting = true;
            new Thread(AcceptLoop) { IsBackground = true, Name = "LAN accept" }.Start();
            _localId = 0;
            Mode = LanMode.Host;
            // Others depend on this machine now: keep simulating when the window loses focus.
            Application.runInBackground = true;
            _nextAnnounce = 0f;
            Debug.Log($"[TheShift] LAN world open at {HostAddress}:{HostPort}");
            return true;
        }

        /// <summary>Starts joining a world found on the network. Joined or JoinFailed follows.</summary>
        public void Join(IPEndPoint endPoint)
        {
            Join(endPoint.Address.ToString(), endPoint.Port);
        }

        /// <summary>Starts joining a world by address (an IP or a computer name) and port, as Direct connect does.</summary>
        public void Join(string host, int port)
        {
            if (Mode != LanMode.Offline)
            {
                return;
            }
            Mode = LanMode.Joining;
            Application.runInBackground = true;
            _connectStarted = Time.unscaledTime;
            _connecting = new TcpClient();
            // Resolves computer names too; runs off the main thread and is polled in UpdateJoining.
            _connectTask = _connecting.ConnectAsync(host, port);
            Debug.Log($"[TheShift] Joining LAN world at {host}:{port}");
        }

        /// <summary>
        /// Reads "address" or "address:port" the way Minecraft's Direct connect does; the port defaults to the game's.
        /// </summary>
        public static bool TryParseAddress(string text, out string host, out int port)
        {
            host = null;
            port = GameConfig.LanGamePort;
            text = (text ?? "").Trim();
            if (text.Length == 0)
            {
                return false;
            }
            int colon = text.LastIndexOf(':');
            if (colon >= 0)
            {
                if (!int.TryParse(text.Substring(colon + 1), out port) || port < 1 || port > 65535)
                {
                    return false;
                }
                text = text.Substring(0, colon);
            }
            if (text.Length == 0 || text.IndexOf(':') >= 0)
            {
                return false;
            }
            foreach (char c in text)
            {
                if (!char.IsLetterOrDigit(c) && c != '.' && c != '-' && c != '_')
                {
                    return false;
                }
            }
            host = text;
            return true;
        }

        /// <summary>
        /// This computer's IPv4 address on the local network. Prefers a connected adapter with a gateway, which
        /// skips virtual adapters (Hyper-V, WSL, VPN taps) that friends could not reach.
        /// </summary>
        public static string FindLocalAddress()
        {
            string fallback = null;
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }
                    var props = nic.GetIPProperties();
                    bool hasGateway = false;
                    foreach (var gateway in props.GatewayAddresses)
                    {
                        if (gateway.Address.AddressFamily == AddressFamily.InterNetwork && !gateway.Address.Equals(IPAddress.Any))
                        {
                            hasGateway = true;
                        }
                    }
                    foreach (var unicast in props.UnicastAddresses)
                    {
                        if (unicast.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(unicast.Address))
                        {
                            continue;
                        }
                        if (hasGateway)
                        {
                            return unicast.Address.ToString();
                        }
                        fallback = fallback ?? unicast.Address.ToString();
                    }
                }
            }
            catch (NetworkInformationException)
            {
                // Fall through to whatever was found.
            }
            return fallback ?? "127.0.0.1";
        }

        public void CancelJoin()
        {
            if (Mode == LanMode.Joining)
            {
                Shutdown();
            }
        }

        private void AcceptLoop()
        {
            while (_hosting)
            {
                try
                {
                    _accepted.Enqueue(_listener.AcceptTcpClient());
                }
                catch (Exception)
                {
                    if (!_hosting)
                    {
                        return;
                    }
                }
            }
        }

        // ---------------------------------------------------------------- per frame

        private void Update()
        {
            switch (Mode)
            {
                case LanMode.Host:
                    UpdateHost();
                    break;
                case LanMode.Joining:
                    UpdateJoining();
                    break;
                case LanMode.Guest:
                    UpdateGuest();
                    break;
            }
        }

        private void UpdateHost()
        {
            float now = Time.unscaledTime;
            while (_accepted.TryDequeue(out TcpClient client))
            {
                _peers.Add(new Peer { Connection = new LanConnection(client), ConnectedAt = now });
            }

            for (int i = _peers.Count - 1; i >= 0; i--)
            {
                Peer peer = _peers[i];
                while (!peer.Dropped && !peer.Connection.Closed && peer.Connection.TryReceive(out byte[] message))
                {
                    HandleFromGuest(peer, new PacketReader(message));
                }
                bool silent = !peer.Welcomed && now - peer.ConnectedAt > HelloTimeout;
                if (peer.Connection.Closed || silent || peer.Dropped)
                {
                    if (!peer.Dropped)
                    {
                        peer.Connection.Close();
                    }
                    _peers.RemoveAt(i);
                    if (peer.Welcomed)
                    {
                        RemoveAvatar(peer.Id);
                        Broadcast(new PacketWriter(LanMessage.PlayerLeft).Byte(peer.Id).ToFrame(), null);
                        Notice?.Invoke($"{peer.Name} left the world");
                    }
                }
            }

            if (now >= _nextAnnounce)
            {
                _nextAnnounce = now + 1f;
                _announcer.Announce(HostPort, LocalName, PlayerCount, GameConfig.LanMaxPlayers, _world.Layout.Level);
            }
            if (now >= _nextSync)
            {
                _nextSync = now + SyncInterval;
                Broadcast(WorldSyncFrame(), null);
            }
            if (now >= _nextState)
            {
                _nextState = now + 1f / GameConfig.LanStateRate;
                Broadcast(LocalStateFrame(), null);
            }
        }

        private void UpdateJoining()
        {
            if (_host == null)
            {
                if (_connectTask.IsCompleted)
                {
                    if (_connectTask.IsFaulted || !_connecting.Connected)
                    {
                        Debug.Log($"[TheShift] LAN connect failed: {_connectTask.Exception?.GetBaseException().Message}");
                        FailJoin(_connectTask.Exception?.GetBaseException() is SocketException se && se.SocketErrorCode == SocketError.HostNotFound
                            ? "No computer with that name was found"
                            : "Could not reach that world. Check the address and that it is open to LAN");
                        return;
                    }
                    _host = new LanConnection(_connecting);
                    _host.Send(new PacketWriter(LanMessage.Hello).Int(LanProtocol.Version).String(LocalName).Int(_world.Layout.Level).ToFrame());
                }
                else if (Time.unscaledTime - _connectStarted > ConnectTimeout)
                {
                    FailJoin("That world did not answer");
                    return;
                }
                return;
            }
            while (_host.TryReceive(out byte[] message))
            {
                var reader = new PacketReader(message);
                if (reader.Type == LanMessage.Reject)
                {
                    FailJoin(reader.String());
                    return;
                }
                if (reader.Type == LanMessage.Welcome)
                {
                    ReadWelcome(reader);
                    Mode = LanMode.Guest;
                    Joined?.Invoke();
                    return;
                }
            }
            if (_host.Closed || Time.unscaledTime - _connectStarted > ConnectTimeout + HelloTimeout)
            {
                FailJoin("The world closed the connection");
            }
        }

        private void UpdateGuest()
        {
            while (!_host.Closed && _host.TryReceive(out byte[] message))
            {
                HandleFromHost(new PacketReader(message));
            }
            if (_host.Closed)
            {
                Shutdown();
                Disconnected?.Invoke("The host closed the world");
                return;
            }
            float now = Time.unscaledTime;
            if (now >= _nextState)
            {
                _nextState = now + 1f / GameConfig.LanStateRate;
                _host.Send(LocalStateFrame());
            }
        }

        private void FailJoin(string reason)
        {
            Shutdown();
            JoinFailed?.Invoke(reason);
        }

        // ---------------------------------------------------------------- host side

        private void HandleFromGuest(Peer peer, PacketReader reader)
        {
            switch (reader.Type)
            {
                case LanMessage.Hello:
                    AcceptGuest(peer, reader);
                    break;
                case LanMessage.PlayerState when peer.Welcomed:
                {
                    reader.Byte();
                    Vector3 position = reader.Vector();
                    float yaw = reader.Float();
                    float pitch = reader.Float();
                    var flags = (LanPlayerFlags)reader.Byte();
                    if (_avatars.TryGetValue(peer.Id, out var avatar))
                    {
                        avatar.ApplyState(position, yaw, pitch, flags);
                    }
                    Broadcast(StateFrame(peer.Id, position, yaw, pitch, flags), peer);
                    break;
                }
                case LanMessage.BlockSet when peer.Welcomed:
                {
                    Vector3Int cell = reader.Cell();
                    var type = (BlockType)reader.Byte();
                    ApplyRemoteEdit(cell, type);
                    Broadcast(BlockFrame(cell, type), peer);
                    break;
                }
            }
        }

        private void AcceptGuest(Peer peer, PacketReader reader)
        {
            if (peer.Welcomed)
            {
                return;
            }
            int version = reader.Int();
            string name = LanProtocol.CleanName(reader.String());
            if (version != LanProtocol.Version)
            {
                Reject(peer, "That world runs a different version of the game");
                return;
            }
            int level = reader.Int();
            if (level != _world.Layout.Level)
            {
                Reject(peer, $"That world is on level {_world.Layout.Level}. Pick it from the list to switch levels and join");
                return;
            }
            if (PlayerCount >= GameConfig.LanMaxPlayers)
            {
                Reject(peer, $"That world is full ({GameConfig.LanMaxPlayers} climbers)");
                return;
            }
            peer.Id = NextFreeId();
            peer.Name = name;
            peer.Welcomed = true;

            var welcome = new PacketWriter(LanMessage.Welcome)
                .Byte(peer.Id)
                .Float(_cycle.TimeOfDay)
                .Float(_whale != null ? _whale.PathDistance : 0f);
            // Everyone already here, the host first.
            welcome.Byte((byte)(1 + _avatars.Count)).Byte(_localId).String(LocalName);
            foreach (var avatar in _avatars.Values)
            {
                welcome.Byte(avatar.Id).String(avatar.DisplayName);
            }
            welcome.Int(_edits.Count);
            foreach (var edit in _edits)
            {
                welcome.Cell(edit.Key).Byte((byte)edit.Value);
            }
            peer.Connection.Send(welcome.ToFrame());

            Broadcast(new PacketWriter(LanMessage.PlayerJoined).Byte(peer.Id).String(name).ToFrame(), peer);
            AddAvatar(peer.Id, name);
            Notice?.Invoke($"{name} joined the world");
            Debug.Log($"[TheShift] {name} joined as player {peer.Id}, sent {_edits.Count} block edits");
        }

        private void Reject(Peer peer, string reason)
        {
            peer.Connection.Send(new PacketWriter(LanMessage.Reject).String(reason).ToFrame());
            // Let the writer flush the reason before the socket closes.
            var connection = peer.Connection;
            Task.Delay(300).ContinueWith(_ => connection.Close());
            peer.Dropped = true;
        }

        private byte NextFreeId()
        {
            for (byte id = 1; id < 255; id++)
            {
                if (!_avatars.ContainsKey(id))
                {
                    return id;
                }
            }
            return 255;
        }

        private void Broadcast(byte[] frame, Peer except)
        {
            foreach (var peer in _peers)
            {
                if (peer.Welcomed && peer != except)
                {
                    peer.Connection.Send(frame);
                }
            }
        }

        private byte[] WorldSyncFrame()
        {
            return new PacketWriter(LanMessage.WorldSync)
                .Float(_cycle.TimeOfDay)
                .Float(_whale != null ? _whale.PathDistance : 0f)
                .ToFrame();
        }

        // ---------------------------------------------------------------- guest side

        private void ReadWelcome(PacketReader reader)
        {
            _localId = reader.Byte();
            WelcomeTimeOfDay = reader.Float();
            WelcomeWhaleDistance = reader.Float();
            int players = reader.Byte();
            for (int i = 0; i < players; i++)
            {
                byte id = reader.Byte();
                AddAvatar(id, reader.String());
            }
            int edits = reader.Int();
            for (int i = 0; i < edits; i++)
            {
                Vector3Int cell = reader.Cell();
                var type = (BlockType)reader.Byte();
                _applyingRemote = true;
                _world.SetBlock(cell, type);
                _applyingRemote = false;
            }
            Debug.Log($"[TheShift] Joined LAN world as player {_localId}: {players} climbers there, {edits} block edits applied");
        }

        private void HandleFromHost(PacketReader reader)
        {
            switch (reader.Type)
            {
                case LanMessage.PlayerJoined:
                {
                    byte id = reader.Byte();
                    string name = reader.String();
                    AddAvatar(id, name);
                    Notice?.Invoke($"{name} joined the world");
                    break;
                }
                case LanMessage.PlayerLeft:
                {
                    byte id = reader.Byte();
                    if (_avatars.TryGetValue(id, out var avatar))
                    {
                        Notice?.Invoke($"{avatar.DisplayName} left the world");
                    }
                    RemoveAvatar(id);
                    break;
                }
                case LanMessage.PlayerState:
                {
                    byte id = reader.Byte();
                    Vector3 position = reader.Vector();
                    float yaw = reader.Float();
                    float pitch = reader.Float();
                    var flags = (LanPlayerFlags)reader.Byte();
                    if (id != _localId && _avatars.TryGetValue(id, out var avatar))
                    {
                        avatar.ApplyState(position, yaw, pitch, flags);
                    }
                    break;
                }
                case LanMessage.BlockSet:
                    ApplyRemoteEdit(reader.Cell(), (BlockType)reader.Byte());
                    break;
                case LanMessage.WorldSync:
                {
                    float time = reader.Float();
                    float whale = reader.Float();
                    if (_cycle != null && _cycle.Running)
                    {
                        _cycle.TimeOfDay = time;
                    }
                    if (_whale != null && Mathf.Abs(_whale.PathDistance - whale) > 4f)
                    {
                        _whale.PathDistance = whale;
                    }
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- shared

        private byte[] LocalStateFrame()
        {
            var flags = LanPlayerFlags.None;
            if (_torch != null && _torch.On)
            {
                flags |= LanPlayerFlags.Torch;
            }
            if (_player.MovementEnabled && _player.Input.Sneak)
            {
                flags |= LanPlayerFlags.Sneaking;
            }
            if (_player.Grounded)
            {
                flags |= LanPlayerFlags.Grounded;
            }
            return StateFrame(_localId, _player.Position, _player.Yaw, _player.Pitch, flags);
        }

        private static byte[] StateFrame(byte id, Vector3 position, float yaw, float pitch, LanPlayerFlags flags)
        {
            return new PacketWriter(LanMessage.PlayerState).Byte(id).Vector(position).Float(yaw).Float(pitch).Byte((byte)flags).ToFrame();
        }

        private static byte[] BlockFrame(Vector3Int cell, BlockType type)
        {
            return new PacketWriter(LanMessage.BlockSet).Cell(cell).Byte((byte)type).ToFrame();
        }

        private void OnWorldBlockChanged(Vector3Int cell, BlockType before, BlockType after)
        {
            _edits[cell] = after;
        }

        private void OnLocalEdit(Vector3Int cell, BlockType type)
        {
            if (_applyingRemote || !Online)
            {
                return;
            }
            byte[] frame = BlockFrame(cell, type);
            if (Mode == LanMode.Host)
            {
                Broadcast(frame, null);
            }
            else
            {
                _host.Send(frame);
            }
        }

        private void ApplyRemoteEdit(Vector3Int cell, BlockType type)
        {
            BlockType before = _world.GetBlock(cell);
            _applyingRemote = true;
            bool changed = _world.SetBlock(cell, type);
            _applyingRemote = false;
            if (!changed)
            {
                return;
            }
            Vector3 center = cell + Vector3.one * 0.5f;
            if (type == BlockType.Air)
            {
                AudioManager.Instance?.PlayAt(AudioManager.BreakFor(Blocks.Get(before).Sound), center, 0.6f, 0.1f, 25f);
            }
            else
            {
                AudioManager.Instance?.PlayAt(SoundId.Place, center, 0.5f, 0.12f, 20f);
            }
        }

        private void AddAvatar(byte id, string name)
        {
            if (id == _localId || _avatars.ContainsKey(id))
            {
                return;
            }
            var go = new GameObject($"Climber {id} ({name})");
            go.transform.SetParent(transform, false);
            var avatar = go.AddComponent<RemotePlayer>();
            avatar.Initialise(id, name, _avatarMaterial);
            _avatars[id] = avatar;
        }

        private void RemoveAvatar(byte id)
        {
            if (_avatars.TryGetValue(id, out var avatar))
            {
                Destroy(avatar.gameObject);
                _avatars.Remove(id);
            }
        }

        /// <summary>Playtest hook: changes a block as if this player had mined or placed it.</summary>
        public void DebugLocalEdit(Vector3Int cell, BlockType type)
        {
            if (_world.SetBlock(cell, type))
            {
                OnLocalEdit(cell, type);
            }
        }

        // ---------------------------------------------------------------- shutting down

        public void Shutdown()
        {
            _hosting = false;
            try
            {
                _listener?.Stop();
            }
            catch (Exception)
            {
                // Already stopped.
            }
            _listener = null;
            _announcer?.Dispose();
            _announcer = null;
            foreach (var peer in _peers)
            {
                peer.Connection.Close();
            }
            _peers.Clear();
            while (_accepted.TryDequeue(out TcpClient pending))
            {
                pending.Close();
            }
            _host?.Close();
            _host = null;
            _connecting?.Close();
            _connecting = null;
            _connectTask = null;
            foreach (var avatar in _avatars.Values)
            {
                if (avatar != null)
                {
                    Destroy(avatar.gameObject);
                }
            }
            _avatars.Clear();
            Mode = LanMode.Offline;
        }

        private void OnDestroy()
        {
            Shutdown();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void OnApplicationQuit()
        {
            Shutdown();
        }
    }
}
