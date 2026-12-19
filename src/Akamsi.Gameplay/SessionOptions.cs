using Akamsi.AI;
using Akamsi.AI.Llm;

namespace Akamsi.Gameplay;

/// <summary>An AI companion the player brings along (always labeled "AI" in game).</summary>
public sealed record CompanionSetup(string Name, Personality Personality, CompanionRole Role, Difficulty Difficulty);

public sealed class SessionOptions
{
    public List<CompanionSetup> Companions { get; set; } = [];
    /// <summary>AI players that fill empty slots and play the game's objectives (labeled "AI").</summary>
    public int AiPlayers { get; set; }
    public Difficulty AiDifficulty { get; set; } = Difficulty.Normal;
    public string PlayerName { get; set; } = "Kamu";
    public ILlmProvider? DialogueProvider { get; set; }
    public bool GenerativeDialogue { get; set; }
    public bool Headless { get; set; }
    public ulong Seed { get; set; } = 7;

    public static SessionOptions DefaultOffline() => new()
    {
        Companions =
        [
            new("Ucup", Personality.TukangIseng, CompanionRole.ComicRelief, Difficulty.Normal),
            new("Sari", Personality.Penolong, CompanionRole.Scout, Difficulty.Jago),
        ],
        AiPlayers = 2,
    };
}
