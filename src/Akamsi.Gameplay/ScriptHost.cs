using System.Numerics;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Scripting;

namespace Akamsi.Gameplay;

/// <summary>
/// Capability objects handed to one script instance. Every call goes through validation here: scripts only control
/// their own entity, spawns are quota-limited, text is length-capped and economy calls are soft (offline) only.
/// </summary>
internal sealed class ScriptHost(GameSession s, Entity self) : ISelf, IDialogue, IQuests, INpc, IWorld, IScriptLog
{
    [ThreadStatic] internal static float DeltaTime;
    private int _spawned;
    private const int MaxSpawnsPerScript = 64;
    private const int MaxText = 280;

    public bool Bind(GameBehaviour b)
    {
        GameBehaviour.Bind(b, this, this, this, this, this, this);
        return true;
    }

    private static string Clip(string? text) => text is null ? "" : text.Length > MaxText ? text[..MaxText] + "…" : text;

    // ---- ISelf ----
    public int Id => self.Id;
    public string Name => s.World.TryGet<Named>(self, out var n) ? n.Value : "";
    public Vec3 Position { get { var p = s.World.Get<Transform>(self).Position; return new Vec3(p.X, p.Y, p.Z); } }
    public float Yaw => s.World.Has<CharacterBody>(self) ? s.World.Get<CharacterBody>(self).Yaw : s.World.Get<Transform>(self).Yaw;
    public bool IsAi => s.World.TryGet<Actor>(self, out var a) && a.IsAi;

    void ISelf.Say(string text, float seconds) => s.Bubbles.Show(self, Clip(text), s.Time, Math.Clamp(seconds, 0.5f, 10f), Name);

    public void MoveTo(float x, float z)
    {
        if (!s.World.Has<AiAgent>(self)) return;
        ref var ai = ref s.World.Get<AiAgent>(self);
        ai.Goal = AgentGoal.GoTo;
        ai.TargetPos = s.Terrain.Snap(new Vector3(x, 0, z));
        ai.ScheduleIndex = -1;
    }

    public void Stop()
    {
        if (!s.World.Has<AiAgent>(self)) return;
        ref var ai = ref s.World.Get<AiAgent>(self);
        ai.Goal = AgentGoal.Idle;
        ai.TargetPos = s.World.Get<Transform>(self).Position;
    }

    public void Emote(string name)
    {
        if (!s.World.Has<CharacterBody>(self)) return;
        byte e = name.ToLowerInvariant() switch
        {
            "wave" or "lambai" => Emotes.Wave, "laugh" or "ketawa" => Emotes.Laugh, "panic" or "panik" => Emotes.Panic,
            "cheer" or "sorak" => Emotes.Cheer, "shrug" => Emotes.Shrug, "think" or "mikir" => Emotes.Think, _ => Emotes.None,
        };
        if (e != Emotes.None) CharacterMotor.PlayEmote(ref s.World.Get<CharacterBody>(self), e);
    }

    public void SetVisible(bool visible)
    {
        if (s.World.Has<Renderable>(self)) s.World.Get<Renderable>(self).Hidden = !visible;
    }

    public void SetTint(float r, float g, float b)
    {
        if (s.World.Has<Renderable>(self)) s.World.Get<Renderable>(self).Tint = new Vector3(Math.Clamp(r, 0, 2), Math.Clamp(g, 0, 2), Math.Clamp(b, 0, 2));
    }

    // ---- IDialogue ----
    void IDialogue.Say(string text)
    {
        if (!s.Dialogue.Open) s.Dialogue.Begin(self, Name, "", IsAi);
        s.Dialogue.Say(Clip(text));
    }

    public void Choice(string prompt, params string[] options)
    {
        if (!s.Dialogue.Open) s.Dialogue.Begin(self, Name, "", IsAi);
        s.Dialogue.Choice("script", Clip(prompt), options.Take(4).Select(Clip).ToArray(), DialogueOwner.Script, self.Id);
    }

    // ---- IQuests ----
    public void Start(IPlayer player, string questId) => s.Quests.Start(questId);
    public bool TryAdvance(IPlayer player, string questId, int amount) => s.Quests.Advance(questId, Math.Clamp(amount, 1, 100));
    public bool IsActive(IPlayer player, string questId) => s.Quests.IsActive(questId);
    public bool IsComplete(IPlayer player, string questId) => s.Quests.IsComplete(questId);

    // ---- INpc ----
    public void SetSchedule(string scheduleId)
    {
        if (!s.World.Has<AiAgent>(self) || !s.ScheduleIds.TryGetValue(scheduleId, out int idx)) return;
        s.World.Get<AiAgent>(self).ScheduleIndex = idx;
    }

    public void SetMood(string mood)
    {
        if (!s.World.Has<AiAgent>(self)) return;
        ref var ai = ref s.World.Get<AiAgent>(self);
        switch (mood.ToLowerInvariant())
        {
            case "scared" or "takut": ai.Fear = 1; break;
            case "happy" or "senang": ai.Social = 1; ai.Fear = 0; break;
            case "tired" or "capek": ai.Energy = 0.1f; break;
        }
    }

    // ---- IWorld ----
    public float TimeOfDay => s.Env.TimeOfDay;
    public bool IsNight => s.Env.IsNight;
    float IWorld.DeltaTime => DeltaTime;

    public IScriptEntity? Find(string name)
    {
        var e = s.FindByName(name);
        return e == Entity.Null ? null : new ScriptEntityView(s, e);
    }

    public IReadOnlyList<IPlayer> Players => s.World.IsAlive(s.Player) ? [new ScriptPlayer(s, s.Player)] : [];

    public int Spawn(string prefab, float x, float y, float z)
    {
        if (_spawned >= MaxSpawnsPerScript) { Warn($"spawn quota ({MaxSpawnsPerScript}) reached"); return -1; }
        var e = s.SpawnPrefab(prefab, new Vector3(x, y, z));
        if (e == Entity.Null) return -1;
        _spawned++;
        return e.Id;
    }

    public void Despawn(int entityId)
    {
        var e = s.FindById(entityId);
        if (e == Entity.Null || e == s.Player || s.World.Has<PlayerTag>(e)) return;
        if (s.World.Has<Renderable>(e)) s.World.Get<Renderable>(e).Hidden = true;
        if (s.World.Has<Interactable>(e)) s.World.Get<Interactable>(e).Enabled = false;
    }

    public void Broadcast(string message) => s.ShowToast(Clip(message));
    public float Random(float min, float max) => s.Rng.Range(min, max);

    // ---- IScriptLog ----
    public void Info(string message) => Log.Info("Script", $"{Name}: {Clip(message)}");
    public void Warn(string message) => Log.Warn("Script", $"{Name}: {Clip(message)}");
}

internal sealed class ScriptEntityView(GameSession s, Entity e) : IScriptEntity
{
    public int Id => e.Id;
    public string Name => s.World.TryGet<Named>(e, out var n) ? n.Value : "";
    public Vec3 Position { get { var p = s.World.Get<Transform>(e).Position; return new Vec3(p.X, p.Y, p.Z); } }
    public float Yaw => s.World.Get<Transform>(e).Yaw;
    public bool IsAi => s.World.TryGet<Actor>(e, out var a) && a.IsAi;
}

internal sealed class ScriptPlayer(GameSession s, Entity e) : IPlayer
{
    public int Id => e.Id;
    public string Name => s.World.TryGet<Named>(e, out var n) ? n.Value : "";
    public Vec3 Position { get { var p = s.World.Get<Transform>(e).Position; return new Vec3(p.X, p.Y, p.Z); } }
    public float Yaw => s.World.Get<CharacterBody>(e).Yaw;
    public bool IsAi => false;
    public int Coins => (int)s.Coins;
    public void GiveItem(string itemId, int amount = 1) { if (s.Items.Get(itemId) is not null) s.Inventory.Add(itemId, Math.Clamp(amount, 1, 99)); }
    public bool HasItem(string itemId, int amount = 1) => s.Inventory.Has(itemId, amount);
    public void Toast(string message) => s.ShowToast(message.Length > 140 ? message[..140] : message);
}
