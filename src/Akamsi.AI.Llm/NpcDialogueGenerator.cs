using System.Collections.Concurrent;
using Akamsi.Core;

namespace Akamsi.AI.Llm;

/// <summary>Persona and situation passed to the dialogue generator.</summary>
public sealed record NpcDialogueContext(string CharacterName, string Persona, string Situation, string PlayerLine, IReadOnlyList<string> AuthoredLines);

/// <summary>
/// Optional generative NPC dialogue. Authored lines are always the default and the fallback: offline play never
/// needs an LLM. When enabled and online, replies are generated in the background, filtered for safety,
/// length-limited and cached. Results never affect economy or progression.
/// </summary>
public sealed class NpcDialogueGenerator
{
    private readonly ILlmProvider? _provider;
    private readonly ConcurrentDictionary<string, string> _cache = new();
    private static readonly string[] s_blocked =
    [
        // keep NPCs child-safe: no slurs, no sexual content, no real politicians or brands, no self-harm
        "bunuh diri", "suicide", "seks", "sex", "porn", "narkoba", "drugs", "anjing lu", "kontol", "bangsat", "fuck", "shit",
    ];

    public bool Enabled => _provider is not null;
    public string? LastError { get; private set; }

    public NpcDialogueGenerator(ILlmProvider? provider) => _provider = provider;

    public string Fallback(NpcDialogueContext ctx, int seed)
        => ctx.AuthoredLines.Count == 0 ? "..." : ctx.AuthoredLines[Math.Abs(seed) % ctx.AuthoredLines.Count];

    public async Task<string> ReplyAsync(NpcDialogueContext ctx, int seed, CancellationToken ct = default)
    {
        if (_provider is null) return Fallback(ctx, seed);
        string key = $"{ctx.CharacterName}|{ctx.Situation}|{ctx.PlayerLine}|{Loc.Current}";
        if (_cache.TryGetValue(key, out string? cached)) return cached;

        string lang = Loc.Current == Language.Indonesian ? "Bahasa Indonesia santai (boleh sedikit logat daerah)" : "casual English";
        var request = new LlmRequest
        {
            System =
                "You voice a fictional NPC in Akamsi, a family-friendly Indonesian kampung comedy game. " +
                "Stay in character, be warm and funny (situational, absurd humor), never insulting groups or real people, " +
                "never mention real brands or politicians, no profanity, no sexual or violent content. " +
                $"Reply in {lang}, at most 2 short sentences, no stage directions, no quotation marks.",
            Messages =
            [
                LlmMessage.User(
                    $"Character: {ctx.CharacterName}\nPersona: {ctx.Persona}\nSituation: {ctx.Situation}\n" +
                    $"Example lines in this character's voice:\n- {string.Join("\n- ", ctx.AuthoredLines.Take(4))}\n\n" +
                    $"The player says: \"{ctx.PlayerLine}\"\nYour reply:"),
            ],
            MaxTokens = 2000,
            Effort = "low",
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            var result = await _provider.CompleteAsync(request, timeout.Token);
            if (!result.Ok) { LastError = result.Error; return Fallback(ctx, seed); }
            string text = Sanitize(result.Text);
            if (text.Length == 0) return Fallback(ctx, seed);
            _cache[key] = text;
            return text;
        }
        catch (OperationCanceledException)
        {
            LastError = "timeout";
            return Fallback(ctx, seed);
        }
    }

    /// <summary>Trims, strips quotes, enforces length and rejects unsafe content (returns empty on rejection).</summary>
    public static string Sanitize(string text)
    {
        string t = text.Trim().Trim('"', '“', '”', '\'');
        if (t.Length > 220)
        {
            int cut = t.LastIndexOfAny(['.', '!', '?'], 219);
            t = cut > 40 ? t[..(cut + 1)] : t[..220] + "…";
        }
        string lower = t.ToLowerInvariant();
        foreach (string b in s_blocked) if (lower.Contains(b)) return "";
        return t;
    }
}
