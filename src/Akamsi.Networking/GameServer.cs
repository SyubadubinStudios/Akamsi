using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Akamsi.Core;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.World;
using LiteNetLib;
using LiteNetLib.Utils;

namespace Akamsi.Networking;

/// <summary>Server-side player record.</summary>
public sealed class ServerPlayer
{
    public required int Id { get; init; }
    public required NetPeer Peer { get; init; }
    public string Name = "Warga";
    public Transform Transform;
    public CharacterBody Body;
    public readonly Queue<NetInput> Inputs = new();
    public uint LastProcessed;
    public NetInput LastInput;
}

/// <summary>
/// Authoritative dedicated server: clients only send inputs; the server simulates movement with the same
/// <see cref="CharacterMotor"/> and broadcasts snapshots. Rejects oversized input bursts (speed hacks) and filters chat.
/// </summary>
public sealed class GameServer : IDisposable
{
    private readonly EventBasedNetListener _listener = new();
    private readonly NetManager _net;
    private readonly Dictionary<int, ServerPlayer> _players = new();
    private readonly Terrain _terrain;
    private readonly CollisionWorld _collision;
    private readonly System.Numerics.Vector3 _spawn;
    private readonly NetDataWriter _writer = new();
    private int _nextId = 1;
    private uint _tick;
    private double _snapshotAccumulator;

    public string SceneName { get; }
    public int PlayerCount => _players.Count;
    public uint Tick => _tick;
    public Func<string, string>? ChatFilter { get; set; }

    public GameServer(string sceneName, Terrain terrain, CollisionWorld collision, System.Numerics.Vector3 spawn)
    {
        SceneName = sceneName;
        _terrain = terrain;
        _collision = collision;
        _spawn = spawn;
        _net = new NetManager(_listener) { AutoRecycle = true, UpdateTime = 5, DisconnectTimeout = 8000 };
        _listener.ConnectionRequestEvent += OnConnectionRequest;
        _listener.PeerConnectedEvent += peer => Log.Info("Server", $"Peer connected {peer}");
        _listener.PeerDisconnectedEvent += OnPeerDisconnected;
        _listener.NetworkReceiveEvent += OnReceive;
    }

    public bool Start(int port = Protocol.DefaultPort)
    {
        bool ok = _net.Start(port);
        Log.Info("Server", ok ? $"Listening on UDP {port} — scene '{SceneName}'" : $"Failed to bind UDP {port}");
        return ok;
    }

    private void OnConnectionRequest(ConnectionRequest request)
    {
        if (_players.Count >= Protocol.MaxPlayers) { request.Reject(); return; }
        request.AcceptIfKey(Protocol.ConnectionKey);
    }

    private void OnPeerDisconnected(NetPeer peer, DisconnectInfo info)
    {
        var p = _players.Values.FirstOrDefault(x => x.Peer == peer);
        if (p is null) return;
        _players.Remove(p.Id);
        _writer.Reset();
        _writer.Put((byte)MsgType.PlayerLeft);
        _writer.Put(p.Id);
        _net.SendToAll(_writer, DeliveryMethod.ReliableOrdered);
        Log.Info("Server", $"{p.Name} left ({info.Reason})");
    }

    private void OnReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod method)
    {
        if (reader.AvailableBytes < 1) return;
        var type = (MsgType)reader.GetByte();
        var player = _players.Values.FirstOrDefault(x => x.Peer == peer);
        switch (type)
        {
            case MsgType.Hello when player is null:
            {
                int version = reader.GetInt();
                string name = Protocol.SanitizeName(reader.GetString(64));
                if (version != Protocol.Version)
                {
                    _writer.Reset(); _writer.Put((byte)MsgType.Reject); _writer.Put("Protocol version mismatch");
                    peer.Send(_writer, 0, DeliveryMethod.ReliableOrdered);
                    peer.Disconnect();
                    return;
                }
                var sp = new ServerPlayer { Id = _nextId++, Peer = peer, Name = name, Transform = Transform.At(_terrain.Snap(_spawn + new System.Numerics.Vector3(_nextId % 5, 0, _nextId / 5))), Body = CharacterBody.Default() };
                // Tell the newcomer about existing players, then everyone about the newcomer
                _writer.Reset();
                _writer.Put((byte)MsgType.Welcome);
                _writer.Put(sp.Id); _writer.Put(_tick); _writer.Put(Protocol.TickRate); _writer.Put(SceneName);
                peer.Send(_writer, 0, DeliveryMethod.ReliableOrdered);
                foreach (var other in _players.Values)
                {
                    _writer.Reset(); _writer.Put((byte)MsgType.PlayerJoined); _writer.Put(other.Id); _writer.Put(other.Name);
                    peer.Send(_writer, 0, DeliveryMethod.ReliableOrdered);
                }
                _players[sp.Id] = sp;
                _writer.Reset(); _writer.Put((byte)MsgType.PlayerJoined); _writer.Put(sp.Id); _writer.Put(sp.Name);
                _net.SendToAll(_writer, DeliveryMethod.ReliableOrdered);
                Log.Info("Server", $"{name} joined as #{sp.Id}");
                break;
            }
            case MsgType.Input when player is not null:
            {
                int count = Math.Min((int)reader.GetByte(), 8);
                for (int i = 0; i < count; i++)
                {
                    var input = NetInput.Read(reader);
                    if (input.Sequence <= player.LastProcessed) continue;           // duplicate (redundant send)
                    if (player.Inputs.Count < Protocol.TickRate) player.Inputs.Enqueue(input); // cap: no speed-hack bursts
                }
                break;
            }
            case MsgType.Chat when player is not null:
            {
                string text = reader.GetString(Protocol.MaxChatLength * 2);
                text = text.Length > Protocol.MaxChatLength ? text[..Protocol.MaxChatLength] : text;
                text = ChatFilter?.Invoke(text) ?? text;
                _writer.Reset(); _writer.Put((byte)MsgType.Chat); _writer.Put(player.Id); _writer.Put(text);
                _net.SendToAll(_writer, DeliveryMethod.ReliableOrdered);
                break;
            }
        }
    }

    /// <summary>Advances one fixed server tick: polls network, simulates, and sends snapshots at <see cref="Protocol.SnapshotRate"/>.</summary>
    public void Step(float dt)
    {
        _net.PollEvents();
        _tick++;
        foreach (var p in _players.Values)
        {
            // Consume at most 2 inputs per tick (smooths jitter, prevents fast-forward cheating)
            int consumed = 0;
            while (p.Inputs.Count > 0 && consumed < 2)
            {
                var input = p.Inputs.Dequeue();
                p.LastInput = input;
                p.LastProcessed = input.Sequence;
                var s = input.ToInputState();
                CharacterMotor.Step(ref p.Transform, ref p.Body, in s, dt, _terrain, _collision);
                consumed++;
            }
            if (consumed == 0)
            {
                var idle = default(InputState);
                CharacterMotor.Step(ref p.Transform, ref p.Body, in idle, dt, _terrain, _collision);
            }
        }
        _snapshotAccumulator += dt;
        if (_snapshotAccumulator >= 1.0 / Protocol.SnapshotRate)
        {
            _snapshotAccumulator = 0;
            BroadcastSnapshot();
        }
    }

    private void BroadcastSnapshot()
    {
        foreach (var target in _players.Values)
        {
            _writer.Reset();
            _writer.Put((byte)MsgType.Snapshot);
            _writer.Put(_tick);
            _writer.Put(target.LastProcessed);
            _writer.Put((byte)_players.Count);
            foreach (var p in _players.Values)
            {
                new NetPlayerState
                {
                    Id = p.Id, Position = p.Transform.Position, Velocity = p.Body.Velocity, Yaw = Protocol.PackYaw(p.Body.Yaw),
                    AnimSpeed = (byte)(Math.Clamp(p.Body.AnimSpeed01, 0, 1) * 255), Flags = (byte)(p.Body.Grounded ? 1 : 0),
                }.Write(_writer);
            }
            target.Peer.Send(_writer, 1, DeliveryMethod.Sequenced);
        }
    }

    /// <summary>Blocking fixed-rate loop for the dedicated server executable.</summary>
    public void Run(CancellationToken ct)
    {
        float dt = 1f / Protocol.TickRate;
        var sw = Stopwatch.StartNew();
        double next = 0;
        while (!ct.IsCancellationRequested)
        {
            double now = sw.Elapsed.TotalSeconds;
            if (now < next) { Thread.Sleep(Math.Max(0, (int)((next - now) * 1000) - 1)); continue; }
            next += dt;
            if (now - next > 0.5) next = now; // fell far behind; don't spiral
            Step(dt);
        }
    }

    public void Dispose() => _net.Stop();
}
