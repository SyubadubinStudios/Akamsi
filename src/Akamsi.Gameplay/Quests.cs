using Akamsi.Core;

namespace Akamsi.Gameplay;

public sealed record QuestObjective(Line Text, int Target = 1);

public sealed class QuestDef
{
    public required string Id { get; init; }
    public required Line Title { get; init; }
    public Line Description { get; init; }
    public required QuestObjective[] Objectives { get; init; }
    /// <summary>Soft, offline-only coins. Never premium currency.</summary>
    public int RewardCoins { get; init; }
    public Line RewardText { get; init; }
}

public sealed class QuestState
{
    public int Stage { get; set; }
    public int Progress { get; set; }
    public bool Completed { get; set; }
}

public readonly record struct QuestEvent(string QuestId, bool Completed, int Stage);

/// <summary>Quest definitions plus the local player's progress. Objectives advance in order.</summary>
public sealed class QuestBook
{
    private readonly Dictionary<string, QuestDef> _defs = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, QuestState> States { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public event Action<QuestEvent>? Changed;
    public string? Tracked { get; set; }

    public void Define(QuestDef q) => _defs[q.Id] = q;
    public QuestDef? Def(string id) => _defs.GetValueOrDefault(id);
    public IEnumerable<QuestDef> Definitions => _defs.Values;

    public bool IsActive(string id) => States.TryGetValue(id, out var s) && !s.Completed;
    public bool IsComplete(string id) => States.TryGetValue(id, out var s) && s.Completed;

    public bool Start(string id)
    {
        if (!_defs.ContainsKey(id) || States.ContainsKey(id)) return false;
        States[id] = new QuestState();
        Tracked = id;
        Changed?.Invoke(new QuestEvent(id, false, 0));
        return true;
    }

    /// <summary>Adds progress to the current objective; moves to the next objective when reached.</summary>
    public bool Advance(string id, int amount = 1, int onlyStage = -1)
    {
        if (!States.TryGetValue(id, out var s) || s.Completed || !_defs.TryGetValue(id, out var def)) return false;
        if (onlyStage >= 0 && s.Stage != onlyStage) return false;
        s.Progress += amount;
        var obj = def.Objectives[s.Stage];
        if (s.Progress >= obj.Target)
        {
            s.Stage++;
            s.Progress = 0;
            if (s.Stage >= def.Objectives.Length) { s.Completed = true; s.Stage = def.Objectives.Length - 1; s.Progress = def.Objectives[^1].Target; }
        }
        Changed?.Invoke(new QuestEvent(id, s.Completed, s.Stage));
        return true;
    }

    public int Stage(string id) => States.TryGetValue(id, out var s) ? s.Stage : -1;

    /// <summary>Human-readable current objective, e.g. "Pungut sampah (3/8)".</summary>
    public string? ObjectiveText(string id)
    {
        if (!States.TryGetValue(id, out var s) || !_defs.TryGetValue(id, out var def)) return null;
        if (s.Completed) return Loc.T("quest.done");
        var obj = def.Objectives[s.Stage];
        return obj.Target > 1 ? $"{obj.Text} ({s.Progress}/{obj.Target})" : obj.Text.ToString();
    }
}
