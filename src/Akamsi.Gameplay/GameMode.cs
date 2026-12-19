using System.Numerics;
using Akamsi.AI;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Scene;

namespace Akamsi.Gameplay;

public enum MeterTone : byte { Neutral, Good, Warning, Danger }

/// <summary>A HUD meter supplied by a game mode (e.g. "Ketakutan" 0..1).</summary>
public readonly record struct HudMeter(string Label, float Value01, MeterTone Tone, string? ValueText = null);

/// <summary>An information card a mode shows on the HUD (live weather, nearby places, a doa...).</summary>
public sealed record HudPanel(string Title, IReadOnlyList<string> Lines, string? Footer = null, MeterTone Tone = MeterTone.Neutral);

public readonly record struct HudMapMarker(Vector3 World, string Label, MeterTone Tone);

/// <summary>
/// A minimap supplied by a mode. With <see cref="Png"/> the HUD draws that image (e.g. runtime satellite imagery) and
/// places markers with <see cref="WorldToUv"/>; without it the HUD draws the scene's building footprints.
/// </summary>
public sealed class HudMap
{
    public byte[]? Png { get; set; }
    public Func<Vector3, Vector2>? WorldToUv { get; set; }
    public float ViewRadius { get; set; } = 160;
    public string Attribution { get; set; } = "";
    public List<HudMapMarker> Markers { get; } = [];
}

/// <summary>Metadata shown on the launcher's route boards.</summary>
public sealed record GameInfo(
    string Id, string RouteCode, Line Title, Line Route, Line Tagline, Line Genre,
    int MinPlayers, int MaxPlayers, bool Offline, bool Night = false);

/// <summary>
/// Game-specific rules on top of <see cref="GameSession"/>. A mode registers its content (characters, items,
/// quests, schedules), provides the default scene, then reacts to interactions and updates every frame.
/// </summary>
public interface IGameMode
{
    GameInfo Info { get; }

    /// <summary>The built-in scene for this game (Studio can export/modify it).</summary>
    SceneDocument CreateScene();

    /// <summary>Registers characters, items, quests and schedules before the scene is spawned.</summary>
    void Register(GameSession s);

    /// <summary>Called once after the scene, the player and companions exist.</summary>
    void Start(GameSession s);

    void Update(GameSession s, float dt);

    /// <summary>Handles an interaction. Return true when handled (skips default dialogue).</summary>
    bool OnInteract(GameSession s, Entity actor, Entity target) => false;

    void OnChoice(GameSession s, string choiceId, int index) { }

    /// <summary>Called when anyone (player or AI) picks up a collectible.</summary>
    void OnCollected(GameSession s, Entity collector, Entity item, string itemId) { }

    void GetMeters(GameSession s, List<HudMeter> meters) { }

    /// <summary>A short status line under the objective (timer, score...).</summary>
    string? Status(GameSession s) => null;

    /// <summary>Danger for AI perception (ghosts, runaway gerobak...).</summary>
    Vector3? NearestThreat(GameSession s, Vector3 from, float range) => null;

    bool TryCustomGoal(GameSession s, Entity agent, ref AiAgent ai, in Transform t, out Vector3 target) { target = default; return false; }

    /// <summary>Extra information cards drawn on the right side of the HUD.</summary>
    void GetPanels(GameSession s, List<HudPanel> panels) { }

    /// <summary>Optional minimap.</summary>
    HudMap? Map(GameSession s) => null;

    /// <summary>Mode-specific save data.</summary>
    void Save(Dictionary<string, string> state) { }
    void Load(Dictionary<string, string> state) { }
}

/// <summary>Free-roam mode for creator worlds and Studio playtests: just the scene, its scripts and NPCs.</summary>
public sealed class SandboxMode(SceneDocument scene) : IGameMode
{
    public GameInfo Info { get; } = new("sandbox", "UGC", new Line(scene.Name, scene.Name), new Line("Dunia buatan kreator", "A creator-made world"),
        new Line(scene.Description, scene.Description), new Line("Dunia Sosial", "Social World"), 1, 24, scene.SupportsOffline);
    public SceneDocument CreateScene() => scene.Clone();
    public void Register(GameSession s) { }
    public void Start(GameSession s) { }
    public void Update(GameSession s, float dt) { }
}
