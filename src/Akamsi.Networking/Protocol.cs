using System.Numerics;
using LiteNetLib.Utils;

namespace Akamsi.Networking;

public enum MsgType : byte { Hello = 1, Welcome, Input, Snapshot, PlayerJoined, PlayerLeft, Chat, Reject }

[Flags]
public enum InputButtons : byte { None = 0, Sprint = 1, Jump = 2, Interact = 4, Primary = 8 }

/// <summary>Wire format constants and helpers. All messages start with a <see cref="MsgType"/> byte.</summary>
public static class Protocol
{
    public const int Version = 1;
    public const string ConnectionKey = "akamsi-v1";
    public const int DefaultPort = 27015;
    public const int TickRate = 30;
    public const int SnapshotRate = 20;
    public const int MaxPlayers = 24;
    public const int MaxNameLength = 20;
    public const int MaxChatLength = 140;

    public static ushort PackYaw(float yaw) => (ushort)((yaw % MathF.Tau + MathF.Tau) % MathF.Tau / MathF.Tau * ushort.MaxValue);
    public static float UnpackYaw(ushort v) => v / (float)ushort.MaxValue * MathF.Tau;
    public static sbyte PackAxis(float v) => (sbyte)Math.Clamp(MathF.Round(v * 127f), -127, 127);
    public static float UnpackAxis(sbyte v) => v / 127f;

    public static void Put(this NetDataWriter w, Vector3 v) { w.Put(v.X); w.Put(v.Y); w.Put(v.Z); }
    public static Vector3 GetVector3(this NetDataReader r) => new(r.GetFloat(), r.GetFloat(), r.GetFloat());

    public static string SanitizeName(string? name)
    {
        string n = new string((name ?? "").Where(c => char.IsLetterOrDigit(c) || c is ' ' or '_' or '-').ToArray()).Trim();
        if (n.Length == 0) n = "Warga";
        return n.Length > MaxNameLength ? n[..MaxNameLength] : n;
    }
}

/// <summary>One input frame sent by a client (tiny: 8 bytes payload).</summary>
public struct NetInput
{
    public uint Sequence;
    public sbyte MoveX, MoveY;
    public ushort CameraYaw;
    public InputButtons Buttons;

    public void Write(NetDataWriter w) { w.Put(Sequence); w.Put(MoveX); w.Put(MoveY); w.Put(CameraYaw); w.Put((byte)Buttons); }
    public static NetInput Read(NetDataReader r) => new() { Sequence = r.GetUInt(), MoveX = r.GetSByte(), MoveY = r.GetSByte(), CameraYaw = r.GetUShort(), Buttons = (InputButtons)r.GetByte() };

    public readonly Akamsi.Engine.Gameplay.InputState ToInputState() => new()
    {
        Move = new Vector2(Protocol.UnpackAxis(MoveX), Protocol.UnpackAxis(MoveY)),
        CameraYaw = Protocol.UnpackYaw(CameraYaw),
        Sprint = (Buttons & InputButtons.Sprint) != 0,
        Jump = (Buttons & InputButtons.Jump) != 0,
        Interact = (Buttons & InputButtons.Interact) != 0,
        Primary = (Buttons & InputButtons.Primary) != 0,
    };

    public static NetInput From(in Akamsi.Engine.Gameplay.InputState s, uint seq) => new()
    {
        Sequence = seq,
        MoveX = Protocol.PackAxis(s.Move.X),
        MoveY = Protocol.PackAxis(s.Move.Y),
        CameraYaw = Protocol.PackYaw(s.CameraYaw),
        Buttons = (s.Sprint ? InputButtons.Sprint : 0) | (s.Jump ? InputButtons.Jump : 0) | (s.Interact ? InputButtons.Interact : 0) | (s.Primary ? InputButtons.Primary : 0),
    };
}

/// <summary>Replicated state of one player in a snapshot.</summary>
public struct NetPlayerState
{
    public int Id;
    public Vector3 Position;
    public Vector3 Velocity;
    public ushort Yaw;
    public byte AnimSpeed; // 0..255
    public byte Flags;     // bit0 grounded

    public void Write(NetDataWriter w) { w.Put(Id); w.Put(Position); w.Put(Velocity); w.Put(Yaw); w.Put(AnimSpeed); w.Put(Flags); }
    public static NetPlayerState Read(NetDataReader r) => new() { Id = r.GetInt(), Position = r.GetVector3(), Velocity = r.GetVector3(), Yaw = r.GetUShort(), AnimSpeed = r.GetByte(), Flags = r.GetByte() };
}
