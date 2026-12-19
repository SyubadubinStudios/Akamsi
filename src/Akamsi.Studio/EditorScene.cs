using System.Numerics;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Scene;
using Akamsi.Engine.World;
using Akamsi.Gameplay;
using Akamsi.Games;

namespace Akamsi.Studio;

/// <summary>
/// The document being edited plus a lightweight preview world (no AI, physics or scripts) rebuilt on every change.
/// Undo/redo are whole-document snapshots: scenes are small, so this is simple and always correct.
/// </summary>
public sealed class EditorScene
{
    public SceneDocument Doc { get; private set; }
    public World World { get; } = new();
    public Terrain Terrain { get; private set; }
    public EnvironmentState Env { get; private set; }
    public CharacterCatalog Characters { get; private set; } = new();
    public string? TemplateId { get; private set; }
    public string? FilePath { get; set; }
    public bool Dirty { get; private set; }
    public int Version { get; private set; }
    public readonly Dictionary<int, Entity> ById = new();
    public readonly Dictionary<int, int> IdByEntity = new();

    private readonly Stack<string> _undo = new(), _redo = new();
    private string _terrainKey = "";
    private const int MaxUndo = 100;

    public EditorScene(SceneDocument doc, string? templateId)
    {
        Doc = doc;
        TemplateId = templateId;
        Terrain = new Terrain(doc.Terrain);
        Env = EnvironmentState.From(doc.Environment);
        LoadCharacters();
        Rebuild();
    }

    public static EditorScene FromTemplate(string? templateId)
    {
        var entry = templateId is null ? null : GameCatalog.Find(templateId);
        if (entry?.Create is { } create) return new EditorScene(create().CreateScene(), templateId);
        var blank = new SceneDocument { Name = "Dunia Baru", Description = "", Author = "" };
        blank.Terrain.Seed = 99;
        blank.Terrain.HillHeight = 3;
        blank.Add("spawn_player", new Vector3(0, 0, -8));
        blank.Add("rumah_kampung", new Vector3(-6, 0, 6), MathF.PI, 1, "Rumah Pertama");
        blank.Add("pohon_kelapa", new Vector3(6, 0, 4));
        blank.Add("warung", new Vector3(5, 0, 10), MathF.PI, 1, "Warung");
        return new EditorScene(blank, null);
    }

    private void LoadCharacters()
    {
        Characters = new CharacterCatalog();
        var entry = TemplateId is null ? null : GameCatalog.Find(TemplateId);
        if (entry?.Create is null) return;
        // Registering on an unloaded session only fills catalogs (cheap; no world is built).
        var session = new GameSession(entry.Create());
        session.Mode.Register(session);
        Characters = session.Characters;
    }

    public void Replace(SceneDocument doc, string? templateId, string? path)
    {
        Doc = doc;
        TemplateId = templateId;
        FilePath = path;
        _undo.Clear(); _redo.Clear();
        Dirty = false;
        _terrainKey = "";
        LoadCharacters();
        Rebuild();
    }

    // ------------------------------------------------------------------ undo
    /// <summary>Call before modifying <see cref="Doc"/>.</summary>
    public void Checkpoint()
    {
        _undo.Push(Doc.ToJson());
        if (_undo.Count > MaxUndo)
        {
            var keep = _undo.Take(MaxUndo).Reverse().ToArray();
            _undo.Clear();
            foreach (var k in keep) _undo.Push(k);
        }
        _redo.Clear();
        Dirty = true;
    }

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Undo()
    {
        if (_undo.Count == 0) return;
        _redo.Push(Doc.ToJson());
        Doc = SceneDocument.FromJson(_undo.Pop());
        Dirty = true;
        Rebuild();
    }

    public void Redo()
    {
        if (_redo.Count == 0) return;
        _undo.Push(Doc.ToJson());
        Doc = SceneDocument.FromJson(_redo.Pop());
        Dirty = true;
        Rebuild();
    }

    public void MarkSaved() => Dirty = false;

    // ------------------------------------------------------------------ preview world
    public void Rebuild()
    {
        string tk = $"{Doc.Terrain.Size}|{Doc.Terrain.CellSize}|{Doc.Terrain.Seed}|{Doc.Terrain.HillHeight}|{Doc.Terrain.FlatRadius}|{Doc.Terrain.WaterLevel}|{Doc.Terrain.Theme}|" +
                    string.Join(';', Doc.Terrain.Paths.Select(p => $"{p.From}{p.To}{p.Width}{p.Kind}"));
        if (tk != _terrainKey) { Terrain = new Terrain(Doc.Terrain); _terrainKey = tk; }
        Env = EnvironmentState.From(Doc.Environment);
        Env.TimeFlows = false;
        World.Clear();
        ById.Clear();
        IdByEntity.Clear();
        foreach (var obj in Doc.Objects) Spawn(obj);
        Version++;
    }

    private void Spawn(SceneObject obj)
    {
        int idx = PrefabCatalog.IndexOf(obj.Prefab);
        if (idx < 0) return;
        var def = PrefabCatalog.Get(idx);
        var pos = obj.Position;
        pos.Y = Terrain.HeightAt(pos.X, pos.Z) + pos.Y;
        Entity e;
        if (obj.Prefab is "npc" or "ai_bot")
        {
            obj.Properties.TryGetValue("character", out var cid);
            var cdef = Characters.Get(cid);
            e = World.Create(Transform.At(pos, obj.Yaw));
            World.Add(e, CharacterBody.Default(obj.Yaw));
            World.Add(e, cdef?.Look ?? Looks.Random((ulong)obj.Id * 7919 + 3));
            World.Add(e, new Renderable { PrefabIndex = -1, Tint = Vector3.One });
            World.Add(e, new Actor { Faction = obj.Prefab == "ai_bot" ? Faction.Bot : Faction.Villager, IsAi = true });
        }
        else
        {
            e = World.Create(Transform.At(pos, obj.Yaw, obj.Scale));
            World.Add(e, new Renderable { PrefabIndex = idx, Tint = obj.Tint });
            if (def.Light is PointLight l) World.Add(e, l);
        }
        World.Add(e, new Named { Value = DisplayName(obj) });
        World.Add(e, new SceneId { Value = obj.Id });
        ById[obj.Id] = e;
        IdByEntity[e.Id] = obj.Id;
    }

    public string DisplayName(SceneObject o)
    {
        if (!string.IsNullOrEmpty(o.Name) && o.Name != o.Prefab) return o.Name;
        if (o.Properties.TryGetValue("character", out var c) && Characters.Get(c) is { } d) return d.Name;
        return PrefabCatalog.Get(o.Prefab)?.Name ?? o.Prefab;
    }

    public Vector3 WorldPosition(SceneObject o) => new(o.Position.X, Terrain.HeightAt(o.Position.X, o.Position.Z) + o.Position.Y, o.Position.Z);
}
