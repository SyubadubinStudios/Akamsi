using System.Text;
using Raylib_cs;

namespace Akamsi.UI;

/// <summary>Editable multi-line text buffer with caret, selection, undo and code-friendly keys (auto-indent, tab = 4 spaces).</summary>
public sealed class TextEditState
{
    private readonly StringBuilder _sb = new();
    private List<string>? _lines;
    private readonly Stack<(string Text, int Caret)> _undo = new();
    public int Caret;
    public int Anchor = -1;
    public float ScrollY;
    public bool CaretMoved;
    public List<(int Line, int Col, string Message)> Diagnostics { get; set; } = [];
    public int Version { get; private set; }

    public TextEditState(string text = "") { _sb.Append(text); Caret = text.Length; }

    public string Text
    {
        get => _sb.ToString();
        set { _sb.Clear(); _sb.Append(value.Replace("\r", "")); Caret = Math.Min(Caret, _sb.Length); _lines = null; Anchor = -1; Version++; }
    }

    public List<string> Lines => _lines ??= _sb.ToString().Split('\n').ToList();

    public int LineStart(int line)
    {
        int idx = 0;
        var lines = Lines;
        for (int i = 0; i < line && i < lines.Count; i++) idx += lines[i].Length + 1;
        return idx;
    }

    public (int Line, int Col) CaretLineCol()
    {
        int idx = 0;
        var lines = Lines;
        for (int i = 0; i < lines.Count; i++)
        {
            if (Caret <= idx + lines[i].Length) return (i, Caret - idx);
            idx += lines[i].Length + 1;
        }
        return (lines.Count - 1, lines[^1].Length);
    }

    public void SetCaret(int line, int col) { Caret = Math.Min(_sb.Length, LineStart(line) + col); CaretMoved = true; }
    public void ClearSelection() => Anchor = -1;

    public (int A, int B) SelectionRange() => Anchor < 0 || Anchor == Caret ? (Caret, Caret) : (Math.Min(Anchor, Caret), Math.Max(Anchor, Caret));

    private void Snapshot()
    {
        _undo.Push((_sb.ToString(), Caret));
        if (_undo.Count > 200) { var keep = _undo.Take(100).Reverse().ToArray(); _undo.Clear(); foreach (var k in keep) _undo.Push(k); }
    }

    private void Changed() { _lines = null; Version++; CaretMoved = true; }

    private bool DeleteSelection()
    {
        var (a, b) = SelectionRange();
        if (a == b) return false;
        _sb.Remove(a, b - a);
        Caret = a;
        Anchor = -1;
        return true;
    }

    public void Insert(string s)
    {
        Snapshot();
        DeleteSelection();
        _sb.Insert(Caret, s);
        Caret += s.Length;
        Changed();
    }

    /// <summary>Processes keyboard input for this frame. Returns true if the text changed.</summary>
    public bool HandleKeys(bool code)
    {
        bool changed = false;
        int ch;
        var typed = new StringBuilder();
        while ((ch = Raylib.GetCharPressed()) > 0) if (ch >= 32) typed.Append(char.ConvertFromUtf32(ch));
        if (typed.Length > 0) { Insert(typed.ToString()); changed = true; }

        bool shift = Ui.Shift, ctrl = Ui.Ctrl;
        void Move(int newCaret)
        {
            if (shift) { if (Anchor < 0) Anchor = Caret; }
            else Anchor = -1;
            Caret = Math.Clamp(newCaret, 0, _sb.Length);
            CaretMoved = true;
        }

        if (Ui.Pressed(KeyboardKey.Enter) || Ui.Pressed(KeyboardKey.KpEnter))
        {
            var (l, _) = CaretLineCol();
            string indent = code ? new string(Lines[l].TakeWhile(c => c == ' ').ToArray()) : "";
            if (code && Caret > 0 && _sb[Caret - 1] == '{') indent += "    ";
            Insert("\n" + indent);
            changed = true;
        }
        if (Ui.Pressed(KeyboardKey.Tab) && code) { Insert("    "); changed = true; }
        if (Ui.Pressed(KeyboardKey.Backspace))
        {
            Snapshot();
            if (!DeleteSelection() && Caret > 0)
            {
                int n = ctrl ? Math.Max(1, Caret - PrevWordStart()) : 1;
                _sb.Remove(Caret - n, n); Caret -= n;
            }
            Changed(); changed = true;
        }
        if (Ui.Pressed(KeyboardKey.Delete))
        {
            Snapshot();
            if (!DeleteSelection() && Caret < _sb.Length) _sb.Remove(Caret, 1);
            Changed(); changed = true;
        }
        if (Ui.Pressed(KeyboardKey.Left)) Move(ctrl ? PrevWordStart() : Caret - 1);
        if (Ui.Pressed(KeyboardKey.Right)) Move(ctrl ? NextWordEnd() : Caret + 1);
        if (Ui.Pressed(KeyboardKey.Up) || Ui.Pressed(KeyboardKey.Down))
        {
            var (l, c) = CaretLineCol();
            int nl = Math.Clamp(l + (Ui.Pressed(KeyboardKey.Up) ? -1 : 1), 0, Lines.Count - 1);
            Move(LineStart(nl) + Math.Min(c, Lines[nl].Length));
        }
        if (Raylib.IsKeyPressed(KeyboardKey.Home)) { var (l, _) = CaretLineCol(); Move(ctrl ? 0 : LineStart(l)); }
        if (Raylib.IsKeyPressed(KeyboardKey.End)) { var (l, _) = CaretLineCol(); Move(ctrl ? _sb.Length : LineStart(l) + Lines[l].Length); }
        if (Ui.Pressed(KeyboardKey.PageUp)) { var (l, c) = CaretLineCol(); int nl = Math.Max(0, l - 20); Move(LineStart(nl) + Math.Min(c, Lines[nl].Length)); }
        if (Ui.Pressed(KeyboardKey.PageDown)) { var (l, c) = CaretLineCol(); int nl = Math.Min(Lines.Count - 1, l + 20); Move(LineStart(nl) + Math.Min(c, Lines[nl].Length)); }
        if (ctrl && Raylib.IsKeyPressed(KeyboardKey.A)) { Anchor = 0; Caret = _sb.Length; }
        if (ctrl && (Raylib.IsKeyPressed(KeyboardKey.C) || Raylib.IsKeyPressed(KeyboardKey.X)))
        {
            var (a, b) = SelectionRange();
            string sel = a == b ? (Lines[CaretLineCol().Line] + "\n") : _sb.ToString(a, b - a);
            Raylib.SetClipboardText(sel);
            if (Raylib.IsKeyPressed(KeyboardKey.X) && a != b) { Snapshot(); DeleteSelection(); Changed(); changed = true; }
        }
        if (ctrl && Raylib.IsKeyPressed(KeyboardKey.V))
        {
            string clip = (Raylib.GetClipboardText_() ?? "").Replace("\r", "").Replace("\t", "    ");
            if (clip.Length > 0) { Insert(clip); changed = true; }
        }
        if (ctrl && Raylib.IsKeyPressed(KeyboardKey.Z) && _undo.Count > 0)
        {
            var (t, c) = _undo.Pop();
            _sb.Clear(); _sb.Append(t); Caret = Math.Min(c, t.Length); Anchor = -1; Changed(); changed = true;
        }
        return changed;
    }

    private int PrevWordStart()
    {
        int i = Math.Max(0, Caret - 1);
        while (i > 0 && !char.IsLetterOrDigit(_sb[i])) i--;
        while (i > 0 && char.IsLetterOrDigit(_sb[i - 1])) i--;
        return i;
    }

    private int NextWordEnd()
    {
        int i = Caret;
        while (i < _sb.Length && !char.IsLetterOrDigit(_sb[i])) i++;
        while (i < _sb.Length && char.IsLetterOrDigit(_sb[i])) i++;
        return i;
    }
}

/// <summary>Lightweight per-line C# syntax coloring in the Akamsi palette.</summary>
public static class CSharpHighlighter
{
    private static readonly HashSet<string> s_keywords =
    [
        "public", "private", "protected", "internal", "class", "struct", "record", "interface", "enum", "void", "int", "float", "double", "bool",
        "string", "var", "new", "return", "if", "else", "for", "foreach", "while", "do", "break", "continue", "switch", "case", "default",
        "using", "namespace", "static", "readonly", "const", "override", "virtual", "abstract", "sealed", "this", "base", "null", "true",
        "false", "in", "out", "ref", "is", "as", "get", "set", "init", "long", "char", "byte", "object", "params", "try", "catch", "finally", "throw",
    ];
    private static readonly HashSet<string> s_api = ["GameBehaviour", "Dialogue", "Quest", "Npc", "World", "Self", "Log", "IPlayer", "Vec3", "MathF", "Math"];

    private static readonly Color Keyword = new(0xF5, 0xC5, 0x42, 0xFF);   // trayek
    private static readonly Color Api = new(0x6F, 0xD0, 0xA4, 0xFF);       // blirik bright
    private static readonly Color Str = new(0xF0, 0x9A, 0x7A, 0xFF);       // warm terracotta-ish string
    private static readonly Color Comment = new(0x7F, 0x8C, 0xA3, 0xFF);
    private static readonly Color Number = new(0xB8, 0xA6, 0xF2, 0xFF);
    private static readonly Color Plain = Theme.Enamel;

    public static void DrawLine(string line, float x, float y, float size, float charW)
    {
        int i = 0;
        while (i < line.Length)
        {
            int start = i;
            Color c = Plain;
            char ch = line[i];
            if (ch == '/' && i + 1 < line.Length && line[i + 1] == '/') { i = line.Length; c = Comment; }
            else if (ch == '"' || ch == '\'')
            {
                char q = ch; i++;
                while (i < line.Length && line[i] != q) { if (line[i] == '\\') i++; i++; }
                i = Math.Min(line.Length, i + 1); c = Str;
            }
            else if (char.IsDigit(ch)) { while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '.')) i++; c = Number; }
            else if (char.IsLetter(ch) || ch == '_')
            {
                while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_')) i++;
                string word = line[start..i];
                c = s_keywords.Contains(word) ? Keyword : s_api.Contains(word) ? Api : Plain;
            }
            else i++;
            string tok = line[start..i];
            if (!string.IsNullOrWhiteSpace(tok)) Theme.Text(Theme.Mono, tok, x + start * charW, y, size, c);
        }
    }
}
