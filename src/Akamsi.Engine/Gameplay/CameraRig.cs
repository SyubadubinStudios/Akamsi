using System.Numerics;
using Akamsi.Core;
using Akamsi.Engine.World;

namespace Akamsi.Engine.Gameplay;

public enum CameraMode : byte { ThirdPerson, FirstPerson, Orbit, Cinematic }

/// <summary>Renderer-agnostic camera state with a smooth third-person follow that avoids sinking into terrain.</summary>
public sealed class CameraRig
{
    public Vector3 Position = new(0, 8, -12);
    public Vector3 Target;
    public float Yaw;            // orbit yaw around target (also the movement reference frame)
    public float Pitch = 0.32f;  // radians, positive looks down
    public float Distance = 7.5f;
    public float FovY = 55f;
    public CameraMode Mode = CameraMode.ThirdPerson;
    public bool ReduceMotion;
    private float _shake;

    public void AddShake(float amount) { if (!ReduceMotion) _shake = MathF.Max(_shake, amount); }

    public void Rotate(float dYaw, float dPitch)
    {
        Yaw += dYaw;
        Pitch = Math.Clamp(Pitch + dPitch, -0.35f, 1.35f);
    }

    public void Zoom(float delta) => Distance = Math.Clamp(Distance - delta, 2.5f, 40f);

    /// <summary>The camera looks from behind along +forward(Yaw).</summary>
    public void Follow(Vector3 focus, float dt, Terrain? terrain, CollisionWorld? collision = null)
    {
        Vector3 desiredTarget = focus + new Vector3(0, 1.45f, 0);
        float follow = ReduceMotion ? 1f : MathX.Damp(14f, dt);
        Target = Vector3.Lerp(Target, desiredTarget, follow);
        if (Mode == CameraMode.FirstPerson)
        {
            Position = focus + new Vector3(0, 1.62f, 0);
            Target = Position + new Vector3(MathF.Sin(Yaw) * MathF.Cos(Pitch), -MathF.Sin(Pitch), MathF.Cos(Yaw) * MathF.Cos(Pitch));
            return;
        }
        Vector3 back = new(-MathF.Sin(Yaw) * MathF.Cos(Pitch), MathF.Sin(Pitch), -MathF.Cos(Yaw) * MathF.Cos(Pitch));
        Vector3 desired = Target + back * Distance;
        if (terrain is not null)
        {
            float minY = terrain.HeightAt(desired.X, desired.Z) + 0.6f;
            if (desired.Y < minY) desired.Y = minY;
        }
        // Pull in when a wall, gate or tree is between the player and the camera (snap in, ease out).
        bool clipped = false;
        if (collision is not null)
        {
            float f = collision.CameraClip(Target, desired);
            if (f < 1f) { desired = Target + (desired - Target) * f; clipped = true; }
        }
        bool closer = Vector3.DistanceSquared(desired, Target) < Vector3.DistanceSquared(Position, Target);
        Position = clipped && closer ? desired : Vector3.Lerp(Position, desired, ReduceMotion ? 1f : MathX.Damp(clipped ? 30f : 18f, dt));
        if (_shake > 0)
        {
            float t = (float)Environment.TickCount64 * 0.05f;
            Position += new Vector3(MathF.Sin(t * 1.7f), MathF.Sin(t * 2.3f), MathF.Cos(t * 1.3f)) * _shake * 0.12f;
            _shake = MathF.Max(0, _shake - dt * 2.5f);
        }
    }

    public Vector3 Forward => Vector3.Normalize(Target - Position);
}
