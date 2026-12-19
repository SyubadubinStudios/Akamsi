using Akamsi.ECS;

namespace Akamsi.Gameplay;

/// <summary>Who handles a dialogue choice: the game mode, or a script instance.</summary>
public enum DialogueOwner : byte { Mode, Script }

/// <summary>The open dialogue box: speaker, a queue of lines, optional choices.</summary>
public sealed class DialogueState
{
    public bool Open { get; private set; }
    public Entity Speaker { get; private set; }
    public string SpeakerName { get; private set; } = "";
    public string SpeakerTitle { get; private set; } = "";
    public bool SpeakerIsAi { get; private set; }
    public readonly Queue<string> Lines = new();
    public string Current { get; private set; } = "";
    public string[] Choices { get; private set; } = [];
    public string ChoiceId { get; private set; } = "";
    public DialogueOwner Owner { get; private set; }
    public int OwnerScriptEntity { get; private set; }
    /// <summary>True while a generative reply is pending; the authored line shows meanwhile.</summary>
    public bool Generating { get; set; }
    /// <summary>True when the current line came from the optional LLM (shown with a small label).</summary>
    public bool CurrentIsGenerated { get; set; }
    public float Reveal { get; set; } // typewriter progress in characters

    public void Begin(Entity speaker, string name, string title, bool isAi)
    {
        Open = true; Speaker = speaker; SpeakerName = name; SpeakerTitle = title; SpeakerIsAi = isAi;
        Lines.Clear(); Current = ""; Choices = []; ChoiceId = ""; CurrentIsGenerated = false; Generating = false; Reveal = 0;
    }

    public void Say(string text)
    {
        if (!Open) return;
        if (Current.Length == 0 && Choices.Length == 0) { Current = text; Reveal = 0; }
        else Lines.Enqueue(text);
    }

    public void ReplaceCurrent(string text, bool generated) { Current = text; CurrentIsGenerated = generated; Reveal = 0; }

    public void Choice(string id, string prompt, string[] options, DialogueOwner owner, int scriptEntity = -1)
    {
        if (!Open) return;
        if (prompt.Length > 0) Say(prompt);
        Choices = options; ChoiceId = id; Owner = owner; OwnerScriptEntity = scriptEntity;
    }

    /// <summary>Advances to the next line. Returns false when the dialogue closed.</summary>
    public bool Next()
    {
        if (Reveal < Current.Length) { Reveal = Current.Length; return true; }
        if (Lines.Count > 0) { Current = Lines.Dequeue(); Reveal = 0; CurrentIsGenerated = false; return true; }
        if (Choices.Length > 0) return true; // waiting for a choice
        Close();
        return false;
    }

    public bool ShowingChoices => Choices.Length > 0 && Lines.Count == 0 && Reveal >= Current.Length;

    public void ClearChoices() { Choices = []; }
    public void Close() { Open = false; Lines.Clear(); Choices = []; Current = ""; }
}

/// <summary>A speech bubble above a character (barks, script Say, chat).</summary>
public readonly record struct Bubble(Entity Entity, string Text, float Until, string? Speaker, bool IsAi);

public sealed class BubbleList
{
    private readonly List<Bubble> _items = [];
    public IReadOnlyList<Bubble> Items => _items;

    public void Show(Entity e, string text, float now, float seconds, string? speaker = null, bool ai = false)
    {
        _items.RemoveAll(b => b.Entity == e);
        _items.Add(new Bubble(e, text, now + seconds, speaker, ai));
        if (_items.Count > 12) _items.RemoveAt(0);
    }

    public void Update(float now) => _items.RemoveAll(b => b.Until < now);
    public void Clear() => _items.Clear();
}
