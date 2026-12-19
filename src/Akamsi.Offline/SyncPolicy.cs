namespace Akamsi.Offline;

/// <summary>Something recorded offline that may be uploaded later.</summary>
public sealed record SyncItem(string Kind, string GameId, string Payload);

public static class SyncKinds
{
    // Allowed: personal, non-economic data
    public const string Playtime = "playtime";
    public const string Achievement = "achievement_progress";
    public const string Settings = "settings";
    public const string CreatorDraft = "creator_draft";
    public const string StoryProgress = "story_progress";
    // Never allowed from an offline save
    public const string PremiumCurrency = "premium_currency";
    public const string Leaderboard = "leaderboard_score";
    public const string EconomyItem = "economy_item";
    public const string Purchase = "purchase";
}

/// <summary>
/// Decides what offline progress may reach the online services. Offline saves are user-controlled files, so anything
/// with economic or competitive value (Koin Nusa, tradeable items, leaderboard scores, purchases) is rejected here,
/// and the server re-validates regardless.
/// </summary>
public static class SyncPolicy
{
    private static readonly HashSet<string> s_allowed = new(StringComparer.Ordinal)
    {
        SyncKinds.Playtime, SyncKinds.Achievement, SyncKinds.Settings, SyncKinds.CreatorDraft, SyncKinds.StoryProgress,
    };

    public static bool IsAllowed(string kind) => s_allowed.Contains(kind);

    public static string Reason(string kind) => kind switch
    {
        SyncKinds.PremiumCurrency => "Premium currency cannot be minted from offline play.",
        SyncKinds.Leaderboard => "Competitive leaderboards only accept server-verified online results.",
        SyncKinds.EconomyItem => "Items with economic value are only granted by the online server.",
        SyncKinds.Purchase => "Purchases require an online, server-authoritative transaction.",
        _ when IsAllowed(kind) => "Allowed.",
        _ => "Unknown sync kind (denied by default).",
    };

    public static (List<SyncItem> Upload, List<(SyncItem Item, string Reason)> Rejected) Filter(IEnumerable<SyncItem> items)
    {
        var up = new List<SyncItem>();
        var rej = new List<(SyncItem, string)>();
        foreach (var i in items)
        {
            if (IsAllowed(i.Kind) && i.Payload.Length <= 64 * 1024) up.Add(i);
            else rej.Add((i, i.Payload.Length > 64 * 1024 ? "Payload too large." : Reason(i.Kind)));
        }
        return (up, rej);
    }
}
