using System.Numerics;
using Akamsi.Core;
using Akamsi.Engine.World;

namespace Akamsi.Engine.Gameplay;

/// <summary>
/// Kinematic character movement shared by every actor: acceleration, turning, gravity, jumping,
/// terrain following and obstacle push-out. Deterministic for a given input sequence (used by netcode prediction).
/// </summary>
public static class CharacterMotor
{
    public const float Gravity = 22f;
    public const float JumpSpeed = 7.2f;
    public const float Accel = 18f;
    public const float AirControl = 0.35f;
    public const float TurnSharpness = 12f;

    public static void Step(ref Transform t, ref CharacterBody body, in InputState input, float dt, Terrain terrain, CollisionWorld collision, float speedMultiplier = 1f)
    {
        Vector3 wish = input.WorldMove();
        float maxSpeed = (input.Sprint ? body.RunSpeed : body.WalkSpeed) * speedMultiplier;
        Vector3 targetVel = wish * maxSpeed;
        float control = body.Grounded ? 1f : AirControl;
        float k = MathX.Damp(Accel * control / MathF.Max(maxSpeed, 0.1f) * 1.5f, dt);
        body.Velocity.X = MathX.Lerp(body.Velocity.X, targetVel.X, k);
        body.Velocity.Z = MathX.Lerp(body.Velocity.Z, targetVel.Z, k);

        if (wish.LengthSquared() > 0.01f)
        {
            float targetYaw = MathF.Atan2(wish.X, wish.Z);
            body.Yaw = MathX.LerpAngle(body.Yaw, targetYaw, MathX.Damp(TurnSharpness, dt));
        }

        if (body.Grounded && input.Jump)
        {
            body.Velocity.Y = JumpSpeed;
            body.Grounded = false;
        }
        body.Velocity.Y -= Gravity * dt;

        Vector3 p = t.Position + body.Velocity * dt;
        collision.Resolve(ref p, body.Radius, p.Y, body.Height);

        float ground = terrain.HeightAt(p.X, p.Z);
        if (terrain.IsWater(p.X, p.Z)) ground = MathF.Max(ground, terrain.WaterLevel - 0.9f); // wade
        if (p.Y <= ground)
        {
            p.Y = ground;
            if (body.Velocity.Y < 0) body.Velocity.Y = 0;
            body.Grounded = true;
        }
        else if (p.Y - ground < 0.08f && body.Velocity.Y <= 0)
        {
            p.Y = ground; // stick to slopes when walking down
            body.Velocity.Y = 0;
            body.Grounded = true;
        }
        else body.Grounded = false;

        t.Position = p;
        t.SetYaw(body.Yaw);

        // Procedural animation drivers
        float planar = MathF.Sqrt(body.Velocity.X * body.Velocity.X + body.Velocity.Z * body.Velocity.Z);
        body.AnimSpeed01 = MathX.Lerp(body.AnimSpeed01, MathX.Clamp01(planar / MathF.Max(body.RunSpeed, 0.1f)), MathX.Damp(10, dt));
        body.AnimPhase += planar * dt * 2.4f;
        if (body.AnimPhase > 1000) body.AnimPhase -= MathF.Tau * 100;
        if (body.EmoteTimer > 0) body.EmoteTimer -= dt;
        else body.Emote = Emotes.None;
    }

    public static void PlayEmote(ref CharacterBody body, byte emote, float seconds = 2.2f)
    {
        body.Emote = emote;
        body.EmoteTimer = seconds;
    }
}
