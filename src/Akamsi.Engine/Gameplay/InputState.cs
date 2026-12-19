using System.Numerics;

namespace Akamsi.Engine.Gameplay;

/// <summary>
/// Device-independent input for one frame. Keyboard/mouse, gamepad, touch and AI all produce this same struct,
/// so AI players obey exactly the same movement rules as humans.
/// </summary>
public struct InputState
{
    public Vector2 Move;        // x = strafe right, y = forward (camera relative for players)
    public float CameraYaw;     // world yaw the Move vector is relative to
    public bool Sprint;
    public bool Jump;
    public bool Interact;
    public bool Primary;        // throw / use / flashlight toggle
    public bool Secondary;
    public int CompanionCommand; // 0 none, 1..7 = AiCommand
    public int EmoteRequest;

    public readonly Vector3 WorldMove()
    {
        if (Move.LengthSquared() < 1e-4f) return Vector3.Zero;
        Vector2 m = Move.LengthSquared() > 1 ? Vector2.Normalize(Move) : Move;
        float s = MathF.Sin(CameraYaw), c = MathF.Cos(CameraYaw);
        // Right-handed, Y up: forward(yaw) = (sin, 0, cos); screen-right = forward x up = (-cos, 0, sin).
        Vector3 fwd = new(s, 0, c);
        Vector3 right = new(-c, 0, s);
        return fwd * m.Y + right * m.X;
    }
}
