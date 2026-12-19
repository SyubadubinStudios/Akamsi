using Akamsi.AI.Llm;
using Akamsi.Core;
using Akamsi.Engine.Scene;
using Akamsi.Scripting.Compilation;
using Akamsi.UI;
using Raylib_cs;

namespace Akamsi.Studio;

public sealed partial class StudioApp
{
    // ---- Build with Prompt state
    private readonly TextEditState _promptEdit = new();
    private readonly List<LlmAttachment> _attachments = [];
    private readonly List<(string Role, string Text)> _history = [];
    private string _attachPath = "", _keyBuf = "", _activeModel = "";
    private string _effort = "medium";
    private bool _pickerOpen;
    private Task<LlmResult>? _promptTask;
    private CancellationTokenSource? _promptCts;
    private ScenePlan? _plan;
    private string? _promptError;
    private float _planScroll;

    // ---- scripts state
    private readonly TextEditState _codeEdit = new();
    private int _scriptIndex;
    private string _newScriptName = "";
    private int _diagVersion = -1;
    private float _diagTimer;
    private IReadOnlyList<ScriptDiagnostic> _diags = [];

    // ================================================================== attachments
    private void AttachFile(string path)
    {
        path = path.Trim().Trim('"');
        if (!File.Exists(path)) { _ui.Toasts.Show(Loc.T("studio.attach.missing"), accent: Theme.Cabe); return; }
        if (!LlmAttachment.IsSupported(path)) { _ui.Toasts.Show(Loc.T("studio.attach.unsupported", Path.GetExtension(path)), accent: Theme.Cabe); return; }
        if (_attachments.Count >= 8) { _ui.Toasts.Show(Loc.T("studio.attach.limit"), accent: Theme.Cabe); return; }
        try
        {
            var a = LlmAttachment.FromFile(path);
            var prof = _llm.Selected;
            if (a.Kind == AttachmentKind.Image && prof is { Vision: false })
                _ui.Toasts.Show(Loc.T("studio.attach.novision", prof.Name), 4, Theme.Trayek);
            _attachments.Add(a);
            _ui.Toasts.Show(Loc.T("studio.attach.added", a.FileName));
        }
        catch (Exception ex) { _ui.Toasts.Show(ex.Message, accent: Theme.Cabe); }
    }

    // ================================================================== request lifecycle
    private void SendPrompt()
    {
        string prompt = _promptEdit.Text.Trim();
        if (prompt.Length == 0 || _promptTask is not null) return;
        var profile = _llm.Selected;
        var provider = LlmProviderFactory.Create(profile);
        if (provider is null) { _promptError = Loc.T("studio.prompt.nokey"); return; }
        CommitScriptEditor();
        _activeModel = profile!.Name;
        _promptError = null;
        _plan = null;
        var atts = _attachments.ToList();
        var request = PromptEngine.BuildRequest(_scene, _history, prompt, atts, _effort);
        _history.Add(("user", prompt + (atts.Count > 0 ? $"  [+{atts.Count} {Loc.T("studio.attachments")}]" : "")));
        _promptCts = new CancellationTokenSource(TimeSpan.FromMinutes(6));
        var ct = _promptCts.Token;
        _promptTask = Task.Run(() => provider.CompleteAsync(request, ct), ct);
        _promptEdit.Text = "";
        _attachments.Clear();
    }

    private void CancelPrompt()
    {
        _promptCts?.Cancel();
    }

    private void PumpPrompt()
    {
        if (_promptTask is not { IsCompleted: true } task) return;
        _promptTask = null;
        _promptCts?.Dispose();
        _promptCts = null;
        if (task.IsCanceled || task.IsFaulted)
        {
            _promptError = task.IsCanceled ? Loc.T("studio.prompt.cancelled") : task.Exception?.GetBaseException().Message;
            return;
        }
        var result = task.Result;
        if (!result.Ok) { _promptError = result.Error ?? "?"; return; }
        var plan = PromptEngine.Parse(result.Text);
        if (plan.ParseError is not null) { _promptError = Loc.T("studio.prompt.badjson", plan.ParseError); return; }
        PromptEngine.Validate(plan, _scene);
        _plan = plan;
        _planScroll = 0;
        _history.Add(("assistant", plan.Summary.Length > 0 ? plan.Summary : $"{plan.Ops.Count} ops"));
        _tab = RightTab.Prompt;
        _ui.Toasts.Show(Loc.T("studio.prompt.ready", plan.Ops.Count, result.OutputTokens));
    }

    private void ApplyPlan()
    {
        if (_plan is null) return;
        int n = PromptEngine.Apply(_plan, _scene);
        _plan = null;
        _selected = -1;
        LoadScriptEditor();
        _ui.Toasts.Show(Loc.T("studio.prompt.applied", n));
    }

    // ================================================================== prompt tab
    private void DrawPrompt(Rectangle b)
    {
        float y = b.Y;
        var prof = _llm.Selected;

        // model picker: route-board style plate showing the active provider · model
        var pick = new Rectangle(b.X, y, b.Width, 48);
        Raylib.DrawRectangleRounded(pick, 0.2f, 6, Theme.Trayek);
        Theme.Text(Theme.Bold, Loc.T("studio.prompt.model"), pick.X + 14, pick.Y + 6, 11, Theme.Alpha(Theme.Ink, 0.7f));
        Theme.Text(Theme.Bold, prof?.Name ?? "—", pick.X + 14, pick.Y + 22, 16, Theme.Ink);
        string kind = prof is null ? "" : prof.HasKey ? (prof.Kind == LlmProviderKind.Ollama ? Loc.T("studio.prompt.local") : Loc.T("studio.prompt.ready.key")) : Loc.T("studio.prompt.nokey.short");
        var km = Theme.Measure(Theme.Bold, kind, 12);
        Theme.Text(Theme.Bold, kind, pick.X + pick.Width - km.X - 36, pick.Y + 18, 12, prof?.HasKey == true ? Theme.Blirik : Theme.Cabe);
        Theme.Text(Theme.Bold, _pickerOpen ? "^" : "v", pick.X + pick.Width - 22, pick.Y + 15, 16, Theme.Ink);
        if (_ui.Hover(pick) && _ui.MousePressed) _pickerOpen = !_pickerOpen;
        y += 56;

        if (_pickerOpen)
        {
            foreach (var p in _llm.Profiles)
            {
                string trailing = p.HasKey ? (p.Vision ? Loc.T("studio.prompt.vision") : "text") : Loc.T("studio.prompt.nokey.short");
                if (_ui.Row("prof" + p.Id, p.Name + "  ·  " + p.Model, new Rectangle(b.X, y, b.Width, 32), p.Id == _llm.SelectedProfileId, trailing, p.HasKey ? Theme.BlirikBright : Theme.Cabe))
                {
                    _llm.SelectedProfileId = p.Id;
                    _llm.Save();
                    _pickerOpen = false;
                }
                y += 34;
            }
            y += 8;
        }

        if (prof is not null && !prof.HasKey)
        {
            _ui.Paragraph(Loc.T("studio.prompt.keyhint", prof.Name), new Rectangle(b.X, y, b.Width, 60), 13, Theme.EnamelDim);
            y += 40;
            _ui.TextField("pkey", ref _keyBuf, new Rectangle(b.X, y, b.Width - 96, 34), "API key", password: true, maxLength: 400);
            if (_ui.Button("pkeysave", Loc.T("menu.save"), new Rectangle(b.X + b.Width - 88, y, 88, 34), ButtonStyle.Primary, _keyBuf.Trim().Length > 8))
            {
                _llm.SetKey(prof.Kind, _keyBuf.Trim());
                _llm.Save();
                _keyBuf = "";
                _ui.Toasts.Show(Loc.T("studio.prompt.keysaved"));
            }
            y += 46;
        }

        // effort chips
        Label(Loc.T("studio.prompt.effort"), b.X, y + 8);
        string[] efforts = ["low", "medium", "high"];
        for (int i = 0; i < efforts.Length; i++)
        {
            var er = new Rectangle(b.X + 110 + i * 92, y, 86, 30);
            if (_effort == efforts[i]) Raylib.DrawRectangleRounded(er, 0.4f, 6, Theme.Blirik);
            if (_ui.Button("eff" + i, Loc.T("studio.effort." + efforts[i]), er, ButtonStyle.Chip)) _effort = efforts[i];
        }
        y += 42;

        // plan preview (or conversation)
        float composerH = 214 + (_attachments.Count > 0 ? 36 : 0);
        var mid = new Rectangle(b.X, y, b.Width, b.Y + b.Height - composerH - y);
        if (_plan is not null) DrawPlan(mid);
        else DrawConversation(mid);

        // composer
        float cy = b.Y + b.Height - composerH + 8;
        if (_attachments.Count > 0)
        {
            float ax = b.X;
            for (int i = 0; i < _attachments.Count; i++)
            {
                var a = _attachments[i];
                string tag = (a.Kind switch { AttachmentKind.Image => "IMG ", AttachmentKind.Pdf => "PDF ", _ => "TXT " }) + (a.FileName.Length > 16 ? a.FileName[..15] + "…" : a.FileName);
                float w = Theme.Measure(Theme.Body, tag, 12).X + 40;
                if (ax + w > b.X + b.Width) break;
                var cr = new Rectangle(ax, cy, w, 28);
                Raylib.DrawRectangleRounded(cr, 0.5f, 6, Theme.Terpal);
                Theme.Text(Theme.Body, tag, cr.X + 10, cr.Y + 7, 12, Theme.Enamel);
                if (_ui.Button("adel" + i, "×", new Rectangle(cr.X + w - 26, cr.Y + 2, 24, 24), ButtonStyle.Ghost)) { _attachments.RemoveAt(i); break; }
                ax += w + 6;
            }
            cy += 36;
        }
        _ui.TextArea("prompt", _promptEdit, new Rectangle(b.X, cy, b.Width, 104), placeholder: Loc.T("studio.prompt.placeholder"));
        cy += 112;
        _ui.TextField("attpath", ref _attachPath, new Rectangle(b.X, cy, b.Width - 112, 34), Loc.T("studio.prompt.pathhint"), maxLength: 400);
        if (_ui.Button("attadd", Loc.T("studio.prompt.attach"), new Rectangle(b.X + b.Width - 104, cy, 104, 34), ButtonStyle.Secondary, _attachPath.Trim().Length > 0))
        { AttachFile(_attachPath); _attachPath = ""; }
        cy += 42;
        Theme.Text(Theme.Body, Loc.T("studio.prompt.drop"), b.X, cy + 10, 12, Theme.Alpha(Theme.Enamel, 0.5f));
        if (_promptTask is null)
        {
            bool canSend = _promptEdit.Text.Trim().Length > 0 && prof?.HasKey == true;
            if (_ui.Button("psend", Loc.T("studio.prompt.send"), new Rectangle(b.X + b.Width - 150, cy, 150, 38), ButtonStyle.Primary, canSend) ||
                (canSend && _ui.Focus == Ui.Id("prompt") && Ui.Ctrl && Raylib.IsKeyPressed(KeyboardKey.Enter)))
                SendPrompt();
        }
        else if (_ui.Button("pcancel", Loc.T("studio.prompt.cancel"), new Rectangle(b.X + b.Width - 150, cy, 150, 38), ButtonStyle.Danger)) CancelPrompt();
    }

    private void DrawConversation(Rectangle r)
    {
        _ui.PushClip(r);
        float y = r.Y;
        if (_history.Count == 0 && _promptError is null && _promptTask is null)
        {
            _ui.Eyebrow(Loc.T("studio.prompt"), r.X, y);
            y += 24;
            y += _ui.Paragraph(Loc.T("studio.prompt.intro"), new Rectangle(r.X, y, r.Width, 120), 14, Theme.Enamel) + 10;
            _ui.Eyebrow(Loc.T("studio.prompt.examples"), r.X, y);
            y += 22;
            foreach (var key in new[] { "studio.prompt.ex1", "studio.prompt.ex2", "studio.prompt.ex3" })
            {
                var er = new Rectangle(r.X, y, r.Width, 52);
                string ex = Loc.T(key);
                if (_ui.Hover(er)) Raylib.DrawRectangleRounded(er, 0.15f, 6, Theme.Alpha(Theme.Enamel, 0.06f));
                Raylib.DrawRectangle((int)er.X, (int)er.Y + 6, 3, (int)er.Height - 12, Theme.Trayek);
                _ui.Paragraph(ex, new Rectangle(er.X + 14, er.Y + 6, er.Width - 20, 46), 13, Theme.EnamelDim);
                if (_ui.Hover(er) && _ui.MousePressed) _promptEdit.Text = ex;
                y += 58;
            }
        }
        foreach (var (role, text) in _history.TakeLast(6))
        {
            bool user = role == "user";
            Theme.Text(Theme.Bold, user ? Loc.T("studio.prompt.you") : _activeModel, r.X, y, 12, user ? Theme.Trayek : Theme.BlirikBright);
            y += 18;
            y += _ui.Paragraph(text, new Rectangle(r.X, y, r.Width, 400), 14, Theme.Enamel) + 12;
        }
        if (_promptError is not null)
        {
            var er = new Rectangle(r.X, y, r.Width, 70);
            Raylib.DrawRectangleRounded(er, 0.15f, 6, Theme.Alpha(Theme.Cabe, 0.25f));
            _ui.Paragraph(_promptError, new Rectangle(er.X + 12, er.Y + 10, er.Width - 24, 56), 13, Theme.Enamel);
        }
        _ui.PopClip();
    }

    private void DrawPlan(Rectangle r)
    {
        var plan = _plan!;
        float y = r.Y;
        _ui.Eyebrow(Loc.T("studio.prompt.plan", plan.Ops.Count(o => o.Enabled), plan.Ops.Count), r.X, y);
        y += 22;
        y += _ui.Paragraph(plan.Summary, new Rectangle(r.X, y, r.Width, 90), 14, Theme.Enamel) + 8;
        float listBottom = r.Y + r.Height - 50;
        var list = new Rectangle(r.X, y, r.Width, listBottom - y);
        if (_ui.Hover(list)) _planScroll -= _ui.Wheel * 50;
        _planScroll = Math.Clamp(_planScroll, 0, MathF.Max(0, plan.Ops.Count * 34 - list.Height));
        _ui.PushClip(list);
        float ly = list.Y - _planScroll;
        for (int i = 0; i < plan.Ops.Count; i++)
        {
            var op = plan.Ops[i];
            if (ly > list.Y - 34 && ly < list.Y + list.Height)
            {
                var row = new Rectangle(list.X, ly, list.Width, 30);
                Color dot = op.Status switch { OpStatus.Error => Theme.Cabe, OpStatus.Warning => Theme.Trayek, _ => Theme.BlirikBright };
                var box = new Rectangle(row.X + 2, row.Y + 6, 18, 18);
                Raylib.DrawRectangleRoundedLinesEx(box, 0.3f, 4, 1.5f, Theme.Alpha(Theme.Enamel, 0.5f));
                if (op.Enabled) Raylib.DrawRectangleRounded(new Rectangle(box.X + 4, box.Y + 4, 10, 10), 0.3f, 4, dot);
                if (op.Status != OpStatus.Error && _ui.Hover(row) && _ui.MousePressed) op.Enabled = !op.Enabled;
                string text = op.Describe();
                if (text.Length > 48) text = text[..47] + "…";
                Theme.Text(Theme.Mono, text, row.X + 30, row.Y + 7, 13, op.Enabled ? Theme.Enamel : Theme.Alpha(Theme.Enamel, 0.4f));
                if (op.Note.Length > 0) _ui.Tooltip(row, op.Note);
                if (op.Status != OpStatus.Ok) Raylib.DrawCircleV(new System.Numerics.Vector2(row.X + row.Width - 10, row.Y + 15), 4, dot);
            }
            ly += 34;
        }
        _ui.PopClip();
        float by = r.Y + r.Height - 42;
        int enabled = plan.Ops.Count(o => o.Enabled);
        if (_ui.Button("plan.apply", Loc.T("studio.prompt.apply", enabled), new Rectangle(r.X, by, r.Width * 0.6f - 4, 38), ButtonStyle.Primary, enabled > 0)) ApplyPlan();
        if (_ui.Button("plan.discard", Loc.T("studio.prompt.discard"), new Rectangle(r.X + r.Width * 0.6f + 4, by, r.Width * 0.4f - 4, 38), ButtonStyle.Ghost)) _plan = null;
    }

    // ================================================================== scripts
    private void LoadScriptEditor()
    {
        var scripts = _scene.Doc.Scripts;
        _scriptIndex = Math.Clamp(_scriptIndex, 0, Math.Max(0, scripts.Count - 1));
        _codeEdit.Text = scripts.Count > 0 ? scripts[_scriptIndex].Source : "";
        _diagVersion = -1;
        _diagTimer = 0.1f;
    }

    private void CommitScriptEditor()
    {
        var scripts = _scene.Doc.Scripts;
        if (_scriptIndex < scripts.Count && scripts[_scriptIndex].Source != _codeEdit.Text) scripts[_scriptIndex].Source = _codeEdit.Text;
    }

    private void AddScriptFromFile(string path)
    {
        string name = Path.GetFileName(path);
        _scene.Checkpoint();
        _scene.Doc.Scripts.Add(new SceneScript { Name = name, Source = File.ReadAllText(path) });
        _scriptIndex = _scene.Doc.Scripts.Count - 1;
        LoadScriptEditor();
    }

    /// <summary>Runs the sandbox analyzer + compiler a moment after typing stops (cheap: no emit).</summary>
    private void PumpDiagnostics(float dt)
    {
        if (_tab != RightTab.Script || _scene.Doc.Scripts.Count == 0) return;
        if (_codeEdit.Version != _diagVersion) { _diagVersion = _codeEdit.Version; _diagTimer = 0.6f; return; }
        if (_diagTimer <= 0) return;
        _diagTimer -= dt;
        if (_diagTimer > 0) return;
        CommitScriptEditor();
        var all = ScriptCompiler.Check(_scene.Doc.Scripts.Select(s => (s.Name, s.Source)));
        string current = _scene.Doc.Scripts[_scriptIndex].Name;
        // Diagnostics only carry line/col; the analyzer reports the file first in each message when it can.
        _diags = all;
        _codeEdit.Diagnostics = all.Where(d => d.IsError).Select(d => (d.Line, d.Column, d.Message)).ToList();
    }

    private void DrawScripts(Rectangle b)
    {
        var scripts = _scene.Doc.Scripts;
        float y = b.Y;
        float x = b.X;
        for (int i = 0; i < scripts.Count; i++)
        {
            string n = scripts[i].Name;
            float w = Theme.Measure(Theme.Bold, n, 13).X + 26;
            if (x + w > b.X + b.Width) { x = b.X; y += 36; }
            var cr = new Rectangle(x, y, w, 30);
            if (i == _scriptIndex) Raylib.DrawRectangleRounded(cr, 0.4f, 6, Theme.Blirik);
            if (_ui.Button("scr" + i, n, cr, ButtonStyle.Chip) && i != _scriptIndex)
            {
                CommitScriptEditor();
                _scriptIndex = i;
                LoadScriptEditor();
            }
            x += w + 6;
        }
        y += 40;
        _ui.TextField("newscript", ref _newScriptName, new Rectangle(b.X, y, b.Width - 118, 34), "Warung.cs", maxLength: 48);
        if (_ui.Button("addscript", Loc.T("studio.newscript"), new Rectangle(b.X + b.Width - 110, y, 110, 34), ButtonStyle.Secondary, _newScriptName.Trim().Length > 0))
        {
            CommitScriptEditor();
            string name = _newScriptName.Trim();
            if (!name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) name += ".cs";
            string cls = new string(Path.GetFileNameWithoutExtension(name).Where(char.IsLetterOrDigit).ToArray());
            if (cls.Length == 0 || char.IsDigit(cls[0])) cls = "Skrip" + cls;
            _scene.Checkpoint();
            scripts.Add(new SceneScript { Name = name, Source = StudioStrings.ScriptTemplate(cls) });
            _scriptIndex = scripts.Count - 1;
            _newScriptName = "";
            LoadScriptEditor();
        }
        y += 44;
        if (scripts.Count == 0)
        {
            _ui.Paragraph(Loc.T("studio.noscripts"), new Rectangle(b.X, y, b.Width, 120), 14, Theme.EnamelDim);
            return;
        }
        int errors = _codeEdit.Diagnostics.Count;
        float diagH = 74;
        _ui.TextArea("code", _codeEdit, new Rectangle(b.X, y, b.Width, b.Y + b.Height - y - diagH - 48), code: true);
        y = b.Y + b.Height - diagH - 40;
        var dr = new Rectangle(b.X, y, b.Width, diagH);
        Raylib.DrawRectangleRounded(dr, 0.1f, 6, errors > 0 ? Theme.Alpha(Theme.Cabe, 0.2f) : Theme.Alpha(Theme.Blirik, 0.2f));
        if (errors == 0) Theme.Text(Theme.Bold, Loc.T("studio.script.ok"), dr.X + 12, dr.Y + 10, 13, Theme.BlirikBright);
        else
        {
            float dy = dr.Y + 8;
            foreach (var (line, col, msg) in _codeEdit.Diagnostics.Take(3))
            {
                string t = $"L{line}:{col}  {msg}";
                if (t.Length > 60) t = t[..59] + "…";
                Theme.Text(Theme.Mono, t, dr.X + 12, dy, 12, Theme.Enamel);
                dy += 20;
            }
        }
        y += diagH + 6;
        var sel = _scene.Doc.Find(_selected);
        string cls2 = PromptEngine.ClassName(_codeEdit.Text) ?? "";
        if (_ui.Button("attach", sel is null ? Loc.T("studio.attachto.none") : Loc.T("studio.attachto", _scene.DisplayName(sel)), new Rectangle(b.X, y, b.Width - 110, 34), ButtonStyle.Secondary, sel is not null && cls2.Length > 0))
        {
            _scene.Checkpoint();
            sel!.Script = cls2;
            LoadInspector();
            _ui.Toasts.Show(Loc.T("studio.attached", cls2, _scene.DisplayName(sel)));
        }
        if (_ui.Button("delscript", Loc.T("studio.delete"), new Rectangle(b.X + b.Width - 100, y, 100, 34), ButtonStyle.Danger))
        {
            _scene.Checkpoint();
            scripts.RemoveAt(_scriptIndex);
            _scriptIndex = Math.Max(0, _scriptIndex - 1);
            LoadScriptEditor();
        }
    }
}
