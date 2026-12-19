using System.Text.Json;
using System.Text.Json.Serialization;
using Akamsi.Offline;

namespace Akamsi.Gameplay;

/// <summary>Offline save slot contents. Contains no premium currency or economy-valued items by design.</summary>
public sealed class SaveState
{
    public int Format { get; set; } = 1;
    public string GameId { get; set; } = "";
    public string SceneName { get; set; } = "";
    public float TimeOfDay { get; set; }
    public double PlayTime { get; set; }
    public long Coins { get; set; }
    public float[]? PlayerPosition { get; set; }
    public float PlayerYaw { get; set; }
    public Dictionary<string, int> Inventory { get; set; } = [];
    public Dictionary<string, QuestState> Quests { get; set; } = [];
    public string? Tracked { get; set; }
    public List<int> Collected { get; set; } = [];
    public Dictionary<string, string> Mode { get; set; } = [];

    public string ToJson() => JsonSerializer.Serialize(this, SaveJsonContext.Default.SaveState);
    public static SaveState? FromJson(string json) => JsonSerializer.Deserialize(json, SaveJsonContext.Default.SaveState);
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SaveState))]
public partial class SaveJsonContext : JsonSerializerContext;

/// <summary>Bridges sessions to the SQLite save database.</summary>
public static class SaveService
{
    public static void Save(SaveDatabase db, GameSession s, int slot)
    {
        var state = s.CaptureSave();
        string title = $"{s.Mode.Info.Title} · {s.Env.Clock}";
        db.SaveSlot(s.Mode.Info.Id, slot, title, state.ToJson(), s.PlayTime);
        // Soft coins live in the local offline wallet; only the playtime/story stats are ever queued for sync.
        db.Enqueue(new SyncItem(SyncKinds.Playtime, s.Mode.Info.Id, ((long)s.PlayTime).ToString()));
        db.Enqueue(new SyncItem(SyncKinds.StoryProgress, s.Mode.Info.Id, string.Join(',', state.Quests.Where(q => q.Value.Completed).Select(q => q.Key))));
    }

    public static bool Load(SaveDatabase db, GameSession s, int slot)
    {
        string? json = db.LoadSlot(s.Mode.Info.Id, slot);
        if (json is null) return false;
        var state = SaveState.FromJson(json);
        if (state is null) return false;
        s.ApplySave(state);
        return true;
    }
}
