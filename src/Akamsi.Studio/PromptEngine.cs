using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Akamsi.AI.Llm;
using Akamsi.Engine.Scene;
using Akamsi.Scripting.Compilation;

namespace Akamsi.Studio;

public enum OpStatus : byte { Ok, Warning, Error }

/// <summary>One validated edit proposed by the model.</summary>
public sealed class SceneOp
{
    public required string Kind { get; init; }
    public required JsonObject Data { get; init; }
    public OpStatus Status { get; set; } = OpStatus.Ok;
    public string Note { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public string Describe()
    {
        string S(string k) => Data[k]?.ToString() ?? "";
        return Kind switch
        {
            "add" => $"ADD {S("prefab")} {(Data["name"] is null ? "" : $"\"{S("name")}\" ")}@ ({S("x")}, {S("z")})",
            "move" => $"MOVE #{S("id")} → ({S("x")}, {S("z")})",
            "delete" => $"DELETE #{S("id")}",
            "set" => $"SET #{S("id")} {string.Join(", ", Data.Where(kv => kv.Key is not ("op" or "id")).Select(kv => kv.Key))}",
            "environment" => $"ENV {string.Join(", ", Data.Where(kv => kv.Key != "op").Select(kv => $"{kv.Key}={kv.Value}"))}",
            "terrain" => $"TERRAIN {string.Join(", ", Data.Where(kv => kv.Key is not ("op" or "paths")).Select(kv => $"{kv.Key}={kv.Value}"))}",
            "path" => $"PATH {S("kind")}",
            "script" => $"SCRIPT {S("name")}" + (Data["attachTo"] is JsonArray a ? $" -> {a.Count} obj" : ""),
            "story" => "STORY note",
            "meta" => $"META {S("name")}",
            _ => Kind,
        };
    }
}

public sealed class ScenePlan
{
    public string Summary { get; set; } = "";
    public List<SceneOp> Ops { get; } = [];
    public string? ParseError { get; set; }
    public int Errors => Ops.Count(o => o.Status == OpStatus.Error);
}

/// <summary>
/// "Build with Prompt": turns a creator's request (plus reference images, PDFs, stories or scripts) into a
/// validated, previewable list of scene operations. Nothing touches the scene until the creator applies the plan,
/// and the apply is a single undo step. Generated scripts go through the same sandbox analyzer as hand-written ones.
/// </summary>
public static class PromptEngine
{
    public const int MaxOps = 400;
    private static readonly string[] Kinds = ["add", "move", "delete", "set", "environment", "terrain", "path", "script", "story", "meta"];

    public static string SystemPrompt()
    {
        var sb = new StringBuilder();
        sb.AppendLine("""
            You are the level-building assistant inside Akamsi Studio, a 3D UGC game platform themed on Indonesian kampung life, humor, culture, legends and mythology.
            The creator describes what they want, sometimes with reference images (art/scene mood), PDFs or text (story, design notes, scripts).
            You edit their scene by returning ONE JSON object and nothing else (no prose outside JSON, no markdown fences).

            Coordinates: meters, Y up. The playable area is the square |x|,|z| <= (terrainSize/2 - 4). The ground height is automatic; "y" is an offset above ground (usually omit it).
            yaw is radians around Y (0 faces +Z). Keep objects at least ~2 m apart unless they are meant to touch (fences, stalls with tables).
            Buildings need ~8–12 m spacing. Leave roads clear. Put exactly one spawn_player in a scene.

            Output schema:
            {
              "summary": "1–3 sentences in the creator's language describing what you built",
              "operations": [
                {"op":"add","prefab":"<id>","x":0,"z":0,"yaw":0,"scale":1,"name":"optional","dialogue":"line1|line2 (optional)","script":"BehaviourClassName (optional)","properties":{"place":"warung","item":"sampah","character":"pak_rt"}},
                {"op":"move","id":12,"x":0,"z":0,"yaw":0},
                {"op":"delete","id":12},
                {"op":"set","id":12,"name":"...","dialogue":"...","script":"...","scale":1.2,"tint":[1,0.9,0.8],"properties":{"k":"v"}},
                {"op":"environment","timeOfDay":19.5,"sky":"Pagi|Siang|Sore|Malam|Mendung|Hujan","fog":0.01,"rain":0.0,"timeFlows":true,"dayLengthMinutes":20},
                {"op":"terrain","seed":7,"hillHeight":4,"flatRadius":45,"waterLevel":-0.8,"theme":"kampung"},
                {"op":"path","from":[x,z],"to":[x,z],"width":4,"kind":"road|dirt|sand|water|field"},
                {"op":"script","name":"FileName.cs","source":"C# source","attachTo":[ids or "name of object added in this plan"]},
                {"op":"story","text":"design note for the creator"},
                {"op":"meta","name":"World name","description":"...","genre":"SocialWorld|Horror|OpenWorldComedy|Racing|Tycoon|RPG"}
              ]
            }
            Use ids from the scene summary for move/delete/set. Objects you add in the same plan can be referenced in script attachTo by their "name".
            Object properties with meaning: "place" (named location AI schedules walk to), "item" (makes the object a collectible with that item id), "character" (for npc objects), "interact" ("Use"/"Talk"/"Ritual").
            Prefer fewer, meaningful objects (≤ 120 per request) over clutter. Group things so the place reads well from a third-person camera.

            Scripting (C#, sandboxed): a script defines `public class X : GameBehaviour` (namespace Akamsi.Scripting is in scope via `using Akamsi.Scripting;`).
            Available: Self (Say(text,seconds), MoveTo(x,z), Stop(), Emote("wave|laugh|panic|cheer|shrug|think"), SetVisible, SetTint, Position, Name),
            Dialogue (Say(text), Choice(prompt, params string[] options)), Quest (Start/TryAdvance/IsActive/IsComplete with IPlayer + quest id),
            Npc (SetSchedule, SetMood), World (TimeOfDay, IsNight, DeltaTime, Find(name), Players, Spawn(prefab,x,y,z), Despawn(id), Broadcast(msg), Random(min,max)), Log.
            Overrides: OnStart(), OnUpdate(float dt), OnInteract(IPlayer p), OnChoice(IPlayer p, int index), OnPlayerNear(IPlayer p), OnTimeChanged(int hour).
            IPlayer: Name, Coins, GiveItem(id,n), HasItem(id,n), Toast(msg). Allowed BCL: Math/MathF, string, StringBuilder, List/Dictionary/HashSet, LINQ.
            Forbidden (rejected by the sandbox): System.IO, networking, threads/tasks, reflection, unsafe, DllImport, dynamic, GetType, Environment, Process, Console.
            Keep scripts short; avoid unbounded loops (a step budget aborts runaway scripts).

            Content rules: child-safe by default. Humor is situational (kampung life, wordplay) and never targets real people, religions, ethnic groups or vulnerable groups.
            Real brands, stores, politicians and celebrities become clearly fictional parodies ("Minimarket SerbaAda", not real chains). Folklore ghosts are spooky-fun, never gory.
            No gambling, no real-money mechanics, no pay-to-win. Dialogue lines in Bahasa Indonesia unless the creator writes in English.
            If the request is impossible or unsafe, return {"summary":"why, and a safe alternative","operations":[]}.
            """);
        sb.AppendLine("Prefab catalog (id — name — footprint half-extents x,y,z — category):");
        foreach (var p in PrefabCatalog.All)
        {
            if (p.Id == "npc") { sb.AppendLine("npc — character (set properties.character to a known id or give a name + dialogue) — character"); continue; }
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{p.Id} — {p.NameEn} — {p.Collider.X:0.#},{p.Collider.Y:0.#},{p.Collider.Z:0.#} — {p.Category}{(p.Light is not null ? " (emits light)" : "")}"));
        }
        return sb.ToString();
    }

    /// <summary>Compact JSON view of the scene for the model (ids, prefabs, positions; long fields trimmed).</summary>
    public static string SceneContext(EditorScene scene)
    {
        var d = scene.Doc;
        var root = new JsonObject
        {
            ["name"] = d.Name, ["genre"] = d.Genre, ["description"] = d.Description,
            ["terrain"] = new JsonObject { ["size"] = d.Terrain.Size, ["seed"] = d.Terrain.Seed, ["hillHeight"] = d.Terrain.HillHeight, ["flatRadius"] = d.Terrain.FlatRadius, ["waterLevel"] = d.Terrain.WaterLevel, ["paths"] = d.Terrain.Paths.Count },
            ["environment"] = new JsonObject { ["timeOfDay"] = d.Environment.TimeOfDay, ["sky"] = d.Environment.Sky.ToString(), ["fog"] = d.Environment.FogDensity, ["rain"] = d.Environment.Rain },
            ["scripts"] = new JsonArray(d.Scripts.Select(s => (JsonNode)s.Name).ToArray()),
            ["characters"] = new JsonArray(scene.Characters.All.Select(c => (JsonNode)$"{c.Id}: {c.Name}").ToArray()),
        };
        var objs = new JsonArray();
        foreach (var o in d.Objects.Take(350))
        {
            var j = new JsonObject { ["id"] = o.Id, ["prefab"] = o.Prefab, ["x"] = MathF.Round(o.Position.X, 1), ["z"] = MathF.Round(o.Position.Z, 1) };
            if (MathF.Abs(o.Yaw) > 0.01f) j["yaw"] = MathF.Round(o.Yaw, 2);
            if (MathF.Abs(o.Scale - 1) > 0.01f) j["scale"] = MathF.Round(o.Scale, 2);
            if (!string.IsNullOrEmpty(o.Name)) j["name"] = o.Name;
            if (o.Script is not null) j["script"] = o.Script;
            if (o.Properties.Count > 0) j["properties"] = new JsonObject(o.Properties.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value)));
            objs.Add(j);
        }
        root["objects"] = objs;
        if (d.Objects.Count > 350) root["objectsOmitted"] = d.Objects.Count - 350;
        return root.ToJsonString();
    }

    public static LlmRequest BuildRequest(EditorScene scene, IReadOnlyList<(string Role, string Text)> history, string prompt, IReadOnlyList<LlmAttachment> attachments, string effort)
    {
        var req = new LlmRequest { System = SystemPrompt(), MaxTokens = 16000, JsonOutput = true, Effort = effort };
        foreach (var (role, text) in history.TakeLast(6))
            req.Messages.Add(role == "assistant" ? LlmMessage.Assistant(text) : LlmMessage.User(text));
        string user = $"<scene>\n{SceneContext(scene)}\n</scene>\n\n<request>\n{prompt}\n</request>";
        if (attachments.Count > 0)
            user += "\n\nAttached references: " + string.Join(", ", attachments.Select(a => $"{a.FileName} ({a.Kind})")) +
                    ". Use images for mood, palette, layout and props; use documents for story, characters and rules.";
        req.Messages.Add(LlmMessage.User(user, attachments));
        return req;
    }

    // ------------------------------------------------------------------ parse
    public static ScenePlan Parse(string text)
    {
        var plan = new ScenePlan();
        string json = ExtractJson(text);
        JsonNode? root;
        try { root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }); }
        catch (JsonException ex) { plan.ParseError = ex.Message; return plan; }
        if (root is not JsonObject obj) { plan.ParseError = "Response is not a JSON object."; return plan; }
        plan.Summary = obj["summary"]?.ToString() ?? "";
        if (obj["operations"] is JsonArray ops)
        {
            foreach (var n in ops.Take(MaxOps))
            {
                if (n is not JsonObject o) continue;
                string kind = o["op"]?.ToString()?.ToLowerInvariant() ?? "";
                plan.Ops.Add(new SceneOp { Kind = kind, Data = (JsonObject)o.DeepClone() });
            }
            if (ops.Count > MaxOps) plan.Summary += $" (dipotong ke {MaxOps} operasi)";
        }
        return plan;
    }

    private static string ExtractJson(string text)
    {
        text = text.Trim();
        int fence = text.IndexOf("```", StringComparison.Ordinal);
        if (fence >= 0)
        {
            int start = text.IndexOf('\n', fence) + 1;
            int end = text.IndexOf("```", start, StringComparison.Ordinal);
            if (start > 0 && end > start) text = text[start..end];
        }
        int a = text.IndexOf('{'), b = text.LastIndexOf('}');
        return a >= 0 && b > a ? text[a..(b + 1)] : text;
    }

    // ------------------------------------------------------------------ validate
    public static void Validate(ScenePlan plan, EditorScene scene)
    {
        float limit = (scene.Doc.Terrain.Size - 1) * scene.Doc.Terrain.CellSize * 0.5f - 3;
        var ids = scene.Doc.Objects.Select(o => o.Id).ToHashSet();
        var addedNames = plan.Ops.Where(o => o.Kind == "add" && o.Data["name"] is not null).Select(o => o.Data["name"]!.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var scriptSources = scene.Doc.Scripts.Select(s => (s.Name, s.Source)).ToList();
        int spawns = scene.Doc.Objects.Count(o => o.Prefab == "spawn_player");

        foreach (var op in plan.Ops)
        {
            var d = op.Data;
            void Err(string m) { op.Status = OpStatus.Error; op.Note = m; op.Enabled = false; }
            void Warn(string m) { if (op.Status == OpStatus.Ok) { op.Status = OpStatus.Warning; op.Note = m; } }
            if (!Kinds.Contains(op.Kind)) { Err($"unknown op '{op.Kind}'"); continue; }
            switch (op.Kind)
            {
                case "add":
                {
                    string prefab = d["prefab"]?.ToString() ?? "";
                    if (PrefabCatalog.IndexOf(prefab) < 0) { Err($"unknown prefab '{prefab}'"); break; }
                    if (!TryNum(d, "x", out float x) || !TryNum(d, "z", out float z)) { Err("missing x/z"); break; }
                    if (MathF.Abs(x) > limit || MathF.Abs(z) > limit) { Warn("clamped into the playable area"); d["x"] = Math.Clamp(x, -limit, limit); d["z"] = Math.Clamp(z, -limit, limit); }
                    if (TryNum(d, "scale", out float sc) && (sc < 0.2f || sc > 5)) { d["scale"] = Math.Clamp(sc, 0.2f, 5f); Warn("scale clamped"); }
                    if (prefab == "spawn_player" && ++spawns > 1) Warn("extra spawn point (only the last one is used)");
                    ClipText(d, "name", 48); ClipText(d, "dialogue", 1200);
                    break;
                }
                case "move" or "delete" or "set":
                {
                    if (!TryNum(d, "id", out float idf) || !ids.Contains((int)idf)) { Err("unknown object id"); break; }
                    if (op.Kind == "move" && TryNum(d, "x", out float mx) && TryNum(d, "z", out float mz) && (MathF.Abs(mx) > limit || MathF.Abs(mz) > limit))
                    { d["x"] = Math.Clamp(mx, -limit, limit); d["z"] = Math.Clamp(mz, -limit, limit); Warn("clamped"); }
                    ClipText(d, "name", 48); ClipText(d, "dialogue", 1200);
                    break;
                }
                case "environment":
                    if (d["sky"] is { } sky && !Enum.TryParse<SkyPreset>(sky.ToString(), true, out _)) Warn($"unknown sky '{sky}' ignored");
                    if (TryNum(d, "timeOfDay", out float t) && (t < 0 || t >= 24)) d["timeOfDay"] = ((t % 24) + 24) % 24;
                    break;
                case "terrain":
                    if (TryNum(d, "hillHeight", out float hh) && (hh < 0 || hh > 14)) { d["hillHeight"] = Math.Clamp(hh, 0, 14); Warn("hill height clamped"); }
                    break;
                case "path":
                    if (d["from"] is not JsonArray { Count: 2 } || d["to"] is not JsonArray { Count: 2 }) Err("path needs from/to [x,z]");
                    break;
                case "script":
                {
                    string name = d["name"]?.ToString() ?? "";
                    string source = d["source"]?.ToString() ?? "";
                    if (name.Length == 0 || source.Length == 0) { Err("script needs name and source"); break; }
                    if (!name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) d["name"] = name += ".cs";
                    if (source.Length > 40_000) { Err("script too long"); break; }
                    var diags = ScriptCompiler.Check([(name, source)]).Where(x => x.IsError).ToList();
                    if (diags.Count > 0) Err("sandbox/compile: " + string.Join(" | ", diags.Take(3).Select(x => $"L{x.Line}: {x.Message}")));
                    if (d["attachTo"] is JsonArray targets)
                        foreach (var tnode in targets)
                        {
                            string tv = tnode?.ToString() ?? "";
                            bool ok = int.TryParse(tv, out int tid) ? ids.Contains(tid) : addedNames.Contains(tv) || scene.Doc.Objects.Any(o => o.Name.Equals(tv, StringComparison.OrdinalIgnoreCase));
                            if (!ok) Warn($"attach target '{tv}' not found");
                        }
                    break;
                }
            }
        }
    }

    private static void ClipText(JsonObject d, string key, int max)
    {
        if (d[key]?.ToString() is { } s && s.Length > max) d[key] = s[..max];
    }

    private static bool TryNum(JsonObject d, string key, out float v)
    {
        v = 0;
        var n = d[key];
        if (n is null) return false;
        try { v = n.GetValue<float>(); return true; }
        catch
        {
            return float.TryParse(n.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }
    }

    // ------------------------------------------------------------------ apply
    /// <summary>Applies enabled, valid operations as one undo step. Returns the number applied.</summary>
    public static int Apply(ScenePlan plan, EditorScene scene)
    {
        scene.Checkpoint();
        var doc = scene.Doc;
        var byName = new Dictionary<string, SceneObject>(StringComparer.OrdinalIgnoreCase);
        int applied = 0;
        foreach (var op in plan.Ops.Where(o => o.Enabled && o.Status != OpStatus.Error))
        {
            var d = op.Data;
            float F(string k, float def) => TryNum(d, k, out float v) ? v : def;
            SceneObject? Find() => TryNum(d, "id", out float id) ? doc.Find((int)id) : null;
            switch (op.Kind)
            {
                case "add":
                {
                    var o = doc.Add(d["prefab"]!.ToString(), new Vector3(F("x", 0), F("y", 0), F("z", 0)), F("yaw", 0), F("scale", 1), d["name"]?.ToString());
                    ApplyFields(o, d);
                    if (!string.IsNullOrEmpty(o.Name)) byName[o.Name] = o;
                    break;
                }
                case "move":
                {
                    if (Find() is not { } o) continue;
                    o.Position = new Vector3(F("x", o.Position.X), F("y", o.Position.Y), F("z", o.Position.Z));
                    o.Yaw = F("yaw", o.Yaw);
                    break;
                }
                case "delete":
                    if (Find() is { } del) doc.Objects.Remove(del);
                    break;
                case "set":
                {
                    if (Find() is not { } o) continue;
                    if (d["name"] is { } nm) o.Name = nm.ToString();
                    if (TryNum(d, "scale", out float sc)) o.Scale = sc;
                    ApplyFields(o, d);
                    break;
                }
                case "environment":
                {
                    var e = doc.Environment;
                    e.TimeOfDay = F("timeOfDay", e.TimeOfDay);
                    e.FogDensity = Math.Clamp(F("fog", e.FogDensity), 0, 0.08f);
                    e.Rain = Math.Clamp(F("rain", e.Rain), 0, 1);
                    e.DayLengthMinutes = Math.Clamp(F("dayLengthMinutes", e.DayLengthMinutes), 2, 240);
                    if (d["timeFlows"] is { } tf && bool.TryParse(tf.ToString(), out bool b)) e.TimeFlows = b;
                    if (d["sky"] is { } sky && Enum.TryParse<SkyPreset>(sky.ToString(), true, out var sp)) e.Sky = sp;
                    break;
                }
                case "terrain":
                {
                    var t = doc.Terrain;
                    if (TryNum(d, "seed", out float seed)) t.Seed = (uint)Math.Abs(seed);
                    t.HillHeight = F("hillHeight", t.HillHeight);
                    t.FlatRadius = Math.Clamp(F("flatRadius", t.FlatRadius), 8, 120);
                    t.WaterLevel = Math.Clamp(F("waterLevel", t.WaterLevel), -4, 2);
                    if (d["theme"] is { } th) t.Theme = th.ToString();
                    break;
                }
                case "path":
                {
                    var from = (JsonArray)d["from"]!; var to = (JsonArray)d["to"]!;
                    doc.Terrain.Paths.Add(new TerrainPaint
                    {
                        From = new Vector3(from[0]!.GetValue<float>(), 0, from[1]!.GetValue<float>()),
                        To = new Vector3(to[0]!.GetValue<float>(), 0, to[1]!.GetValue<float>()),
                        Width = Math.Clamp(F("width", 3), 1, 20), Kind = d["kind"]?.ToString() ?? "road",
                    });
                    break;
                }
                case "script":
                {
                    string name = d["name"]!.ToString();
                    string source = d["source"]!.ToString();
                    var existing = doc.Scripts.Find(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    if (existing is not null) existing.Source = source; else doc.Scripts.Add(new SceneScript { Name = name, Source = source });
                    string type = ClassName(source) ?? Path.GetFileNameWithoutExtension(name);
                    if (d["attachTo"] is JsonArray targets)
                        foreach (var tnode in targets)
                        {
                            string tv = tnode?.ToString() ?? "";
                            var target = int.TryParse(tv, out int tid) ? doc.Find(tid) : byName.GetValueOrDefault(tv) ?? doc.Objects.Find(o => o.Name.Equals(tv, StringComparison.OrdinalIgnoreCase));
                            if (target is not null) target.Script = type;
                        }
                    break;
                }
                case "story":
                    doc.StoryNotes.Add(d["text"]?.ToString() ?? "");
                    break;
                case "meta":
                    if (d["name"] is { } mn) doc.Name = mn.ToString();
                    if (d["description"] is { } md) doc.Description = md.ToString();
                    if (d["genre"] is { } mg) doc.Genre = mg.ToString();
                    break;
            }
            applied++;
        }
        scene.Rebuild();
        return applied;
    }

    private static void ApplyFields(SceneObject o, JsonObject d)
    {
        if (d["dialogue"] is { } dl) o.Dialogue = dl.ToString();
        if (d["script"] is { } sc) o.Script = sc.ToString();
        if (d["tint"] is JsonArray { Count: 3 } tint)
            o.Tint = new Vector3(tint[0]!.GetValue<float>(), tint[1]!.GetValue<float>(), tint[2]!.GetValue<float>());
        if (d["properties"] is JsonObject props)
            foreach (var (k, v) in props)
                if (v is not null && k.Length <= 32) o.Properties[k] = v.ToString().Length > 200 ? v.ToString()[..200] : v.ToString();
    }

    public static string? ClassName(string source)
    {
        var m = System.Text.RegularExpressions.Regex.Match(source, @"class\s+([A-Za-z_][A-Za-z0-9_]*)\s*:\s*GameBehaviour");
        return m.Success ? m.Groups[1].Value : null;
    }
}
