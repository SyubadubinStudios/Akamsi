using System.Numerics;
using Akamsi.Core;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.World;
using LiteNetLib;
using LiteNetLib.Utils;

namespace Akamsi.Networking;

/// <summary>Remote player as seen by a client, interpolated ~100 ms in the past for smooth motion.</summary>
public sealed class RemotePlayer
{
    public int Id;
    public string Name = "";
    public Transform Transform = Transform.At(Vector3.Zero);
    public float AnimSpeed01;
    public float AnimPhase;
    internal readonly List<(double Time, NetPlayerState State)> Buffer = [];
}

public enum ClientStatus { Disconnected, Connecting, Connected, Rejected }

/// <summary>
/// Client networking: sends inputs every tick (with 3-frame redundancy against packet loss), predicts the local
/// player immediately, reconciles against authoritative snapshots by replaying unacknowledged inputs,
/// and interpolates remote players.
/// </summary>
public sealed class GameClient : IDisposable
{
    private readonly EventBasedNetListener _listener = new();
    private readonly NetManager _net;
    private readonly NetDataWriter _writer = new();
    private readonly List<NetInput> _pending = [];
    private readonly Dictionary<int, RemotePlayer> _remotes = new();
    private NetPeer? _server;
    private uint _seq;
    private double _clock;
    private const double InterpolationDelay = 0.1;

    public ClientStatus Status { get; private set; } = ClientStatus.Disconnected;
    public int LocalId { get; private set; }
    public string? ServerScene { get; private set; }
    public string? RejectReason { get; private set; }
    public IReadOnlyDictionary<int, RemotePlayer> Remotes => _remotes;
    public int PingMs => _server?.Ping ?? 0;
    public event Action<int, string>? ChatReceived;
    public string PlayerName { get; set; } = "Warga";

    public GameClient()
    {
        _net = new NetManager(_listener) { AutoRecycle = true, UpdateTime = 5, DisconnectTimeout = 8000 };
        _listener.PeerConnectedEvent += peer =>
        {
            _writer.Reset(); _writer.Put((byte)MsgType.Hello); _writer.Put(Protocol.Version); _writer.Put(PlayerName);
            peer.Send(_writer, 0, DeliveryMethod.ReliableOrdered);
        };
        _listener.PeerDisconnectedEvent += (_, info) =>
        {
            if (Status != ClientStatus.Rejected) Status = ClientStatus.Disconnected;
            Log.Info("Client", $"Disconnected: {info.Reason}");
        };
        _listener.NetworkReceiveEvent += OnReceive;
    }

    public void Connect(string host, int port = Protocol.DefaultPort)
    {
        _net.Start();
        _server = _net.Connect(host, port, Protocol.ConnectionKey);
        Status = ClientStatus.Connecting;
    }

    private void OnReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod method)
    {
        var type = (MsgType)reader.GetByte();
        switch (type)
        {
            case MsgType.Welcome:
                LocalId = reader.GetInt(); reader.GetUInt(); reader.GetInt(); ServerScene = reader.GetString(128);
                Status = ClientStatus.Connected;
                break;
            case MsgType.Reject:
                RejectReason = reader.GetString(256);
                Status = ClientStatus.Rejected;
                break;
            case MsgType.PlayerJoined:
            {
                int id = reader.GetInt(); string name = reader.GetString(64);
                if (id != LocalId) _remotes[id] = new RemotePlayer { Id = id, Name = name };
                break;
            }
            case MsgType.PlayerLeft:
                _remotes.Remove(reader.GetInt());
                break;
            case MsgType.Chat:
            {
                int id = reader.GetInt(); string text = reader.GetString(512);
                ChatReceived?.Invoke(id, text);
                break;
            }
            case MsgType.Snapshot:
                ReadSnapshot(reader);
                break;
        }
    }

    private NetPlayerState? _authoritative;
    private uint _ackedSeq;

    private void ReadSnapshot(NetPacketReader r)
    {
        r.GetUInt();
        _ackedSeq = r.GetUInt();
        int count = r.GetByte();
        for (int i = 0; i < count; i++)
        {
            var s = NetPlayerState.Read(r);
            if (s.Id == LocalId) { _authoritative = s; continue; }
            if (!_remotes.TryGetValue(s.Id, out var rp)) _remotes[s.Id] = rp = new RemotePlayer { Id = s.Id, Name = $"#{s.Id}" };
            rp.Buffer.Add((_clock, s));
            if (rp.Buffer.Count > 20) rp.Buffer.RemoveAt(0);
        }
    }

    /// <summary>
    /// Call once per fixed tick with the local input. Applies prediction to the given local transform/body,
    /// sends the input, and reconciles if an authoritative state arrived.
    /// </summary>
    public void Tick(in InputState input, ref Transform localT, ref CharacterBody localBody, float dt, Terrain terrain, CollisionWorld collision)
    {
        _clock += dt;
        _net.PollEvents();
        if (Status != ClientStatus.Connected || _server is null) return;

        // Reconcile: snap to server state, then replay inputs the server hasn't processed yet
        if (_authoritative is { } auth)
        {
            _authoritative = null;
            _pending.RemoveAll(p => p.Sequence <= _ackedSeq);
            var t = localT; var b = localBody;
            t.Position = auth.Position;
            b.Velocity = auth.Velocity;
            b.Yaw = Protocol.UnpackYaw(auth.Yaw);
            b.Grounded = (auth.Flags & 1) != 0;
            foreach (var p in _pending)
            {
                var s = p.ToInputState();
                CharacterMotor.Step(ref t, ref b, in s, dt, terrain, collision);
            }
            // Smooth small corrections, snap large ones
            float err = Vector3.Distance(t.Position, localT.Position);
            localT.Position = err > 2f ? t.Position : Vector3.Lerp(localT.Position, t.Position, 0.35f);
            localBody.Velocity = b.Velocity;
        }

        var net = NetInput.From(input, ++_seq);
        _pending.Add(net);
        CharacterMotor.Step(ref localT, ref localBody, in input, dt, terrain, collision);

        _writer.Reset();
        _writer.Put((byte)MsgType.Input);
        int redundant = Math.Min(3, _pending.Count);
        _writer.Put((byte)redundant);
        for (int i = _pending.Count - redundant; i < _pending.Count; i++) _pending[i].Write(_writer);
        _server.Send(_writer, 1, DeliveryMethod.Unreliable);

        InterpolateRemotes(dt);
    }

    private void InterpolateRemotes(float dt)
    {
        double renderTime = _clock - InterpolationDelay;
        foreach (var rp in _remotes.Values)
        {
            var buf = rp.Buffer;
            if (buf.Count == 0) continue;
            int i = buf.FindLastIndex(b => b.Time <= renderTime);
            NetPlayerState a, b; float t;
            if (i < 0) { a = b = buf[0].State; t = 0; }
            else if (i >= buf.Count - 1) { a = b = buf[^1].State; t = 0; }
            else
            {
                a = buf[i].State; b = buf[i + 1].State;
                t = (float)((renderTime - buf[i].Time) / Math.Max(1e-4, buf[i + 1].Time - buf[i].Time));
            }
            rp.Transform.Position = Vector3.Lerp(a.Position, b.Position, Math.Clamp(t, 0, 1));
            rp.Transform.SetYaw(MathX.LerpAngle(Protocol.UnpackYaw(a.Yaw), Protocol.UnpackYaw(b.Yaw), t));
            rp.AnimSpeed01 = MathX.Lerp(a.AnimSpeed / 255f, b.AnimSpeed / 255f, t);
            rp.AnimPhase += rp.AnimSpeed01 * 5.2f * dt * 2.4f;
        }
    }

    /// <summary>Processes network events while not yet connected (handshake, rejection).</summary>
    public void Poll() => _net.PollEvents();

    public void SendChat(string text)
    {
        if (_server is null || Status != ClientStatus.Connected) return;
        _writer.Reset(); _writer.Put((byte)MsgType.Chat); _writer.Put(text.Length > Protocol.MaxChatLength ? text[..Protocol.MaxChatLength] : text);
        _server.Send(_writer, 0, DeliveryMethod.ReliableOrdered);
    }

    public void Dispose() => _net.Stop();
}
