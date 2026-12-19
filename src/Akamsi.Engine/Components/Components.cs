using System.Numerics;

namespace Akamsi.Engine;

/// <summary>World transform. Rotation is stored as yaw for characters (cheap) plus a full quaternion for props.</summary>
public struct Transform
{
    public Vector3 Position;
    public Quaternion Rotation;
    public Vector3 Scale;

    public static Transform At(Vector3 p, float yaw = 0, float scale = 1) => new()
    {
        Position = p,
        Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw),
        Scale = new Vector3(scale),
    };

    public readonly float Yaw
    {
        get
        {
            Vector3 f = Vector3.Transform(Vector3.UnitZ, Rotation);
            return MathF.Atan2(f.X, f.Z);
        }
    }

    public void SetYaw(float yaw) => Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);

    public readonly Matrix4x4 Matrix => Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateFromQuaternion(Rotation) * Matrix4x4.CreateTranslation(Position);
}

/// <summary>Kinematic character state used by players, AI players, companions and NPCs alike (same rules for everyone).</summary>
public struct CharacterBody
{
    public Vector3 Velocity;
    public float Yaw;
    public float Radius;
    public float Height;
    public float WalkSpeed;
    public float RunSpeed;
    public bool Grounded;
    public float AnimPhase;     // walk cycle phase (radians), advanced by speed
    public float AnimSpeed01;   // 0 idle .. 1 running, drives procedural animation blend
    public float EmoteTimer;    // >0 while playing an emote (wave, laugh, panic)
    public byte Emote;          // see Emotes

    public static CharacterBody Default(float yaw = 0) => new() { Yaw = yaw, Radius = 0.38f, Height = 1.75f, WalkSpeed = 2.2f, RunSpeed = 5.2f };
}

public static class Emotes
{
    public const byte None = 0, Wave = 1, Laugh = 2, Panic = 3, Cheer = 4, Shrug = 5, Think = 6, Pray = 7, Istilam = 8;
}

/// <summary>Visual reference: a prefab id resolved by the renderer, plus a per-instance tint.</summary>
public struct Renderable
{
    public int PrefabIndex;
    public Vector3 Tint;   // multiplies prefab colors (1,1,1 = unchanged)
    public bool Hidden;
    public float Bob;      // idle hover/bob amplitude (collectibles, ghosts)
}

public enum HairStyle : byte { Short, Long, Bun, Hijab, Bald, Spiky, Peci, Blangkon }
public enum OutfitStyle : byte { Casual, Uniform, Batik, Kebaya, Sarong, Jacket, Shroud, WhiteDress, Apron, Helmet, Ihram, ButoIjo, Spirit }
public enum BodyShape : byte { Average, Slim, Stout, Child, Elder, Tall }

/// <summary>Stylized humanoid appearance (smooth capsule-and-sphere rig, not blocky).</summary>
public struct Appearance
{
    public Vector3 Skin;
    public Vector3 Shirt;
    public Vector3 Pants;
    public Vector3 Hair;
    public Vector3 Accent;
    public HairStyle HairStyle;
    public OutfitStyle Outfit;
    public BodyShape Body;
    public byte Accessory; // 0 none, 1 whistle, 2 helmet, 3 apron, 4 glasses, 5 cap, 6 sash, 7 idhtiba (ihram: right shoulder bare), 8 ikat_kepala, 9 bandana+shades, 10 keris
    public bool IsGhost;
}

public struct Named { public string Value; public string? TitleKey; }

public enum Faction : byte { Player, Companion, Villager, Merchant, Ghost, Bot }

public struct Actor
{
    public Faction Faction;
    public bool IsAi;          // displayed with the "AI" label in the UI
    public int CharacterId;    // index into a game's character catalog (-1 none)
}

public struct PlayerTag { public int LocalIndex; public int NetworkId; }

public struct Health
{
    public float Current, Max;
    public bool IsDown => Current <= 0;
}

public enum InteractKind : byte { Talk, Pickup, Use, Shop, Ritual }

public struct Interactable
{
    public InteractKind Kind;
    public float Radius;
    public string PromptKey;
    public bool Enabled;
}

public struct Collectible
{
    public int ItemId;
    public int Amount;
    public bool Collected;
}

/// <summary>Light emitter (lamps, flashlights, banaspati fireballs). Up to 8 nearest are sent to the shader.</summary>
public struct PointLight
{
    public Vector3 Color;
    public float Radius;
    public float Intensity;
    public Vector3 Offset;
    public float Flicker;
}

/// <summary>Static obstacle footprint used by the collision world and nav grid.</summary>
public struct StaticCollider
{
    public Vector3 HalfExtents; // axis-aligned in local yaw space
    public float Yaw;
    public bool IsCircle;       // when true, uses HalfExtents.X as radius
}

/// <summary>Attached creator script instance index (see Akamsi.Scripting).</summary>
public struct ScriptRef { public int Instance; }

/// <summary>Stable id linking runtime entities back to their scene-document object.</summary>
public struct SceneId { public int Value; }
