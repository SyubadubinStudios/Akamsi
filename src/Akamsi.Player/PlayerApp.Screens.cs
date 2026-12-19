using Akamsi.Client.Platform;
using System.Numerics;
using Akamsi.AI;
using Akamsi.Client.Audio;
using Akamsi.Core;
using Akamsi.Gameplay;
using Akamsi.Games;
using Akamsi.Networking;
using Akamsi.UI;
using Raylib_cs;

namespace Akamsi.Player;

public sealed partial class PlayerApp
{
    // ================================================================== discover
    private void DrawDiscover(Rectangle c)
    {
        PumpOnline();
        Theme.Text(Theme.Display, Loc.T("menu.discover").ToUpperInvariant(), c.X, c.Y, 44, Theme.Enamel);
        string hint = _platformClient is null ? Loc.T("player.discoverhint")
            : _downloadTask is not null ? Loc.T("player.downloading", _downloadTitle)
            : Loc.T("player.discoverhint.online", _onlineList.Count, _platformClient.BaseUrl);
        Theme.Text(Theme.Body, hint, c.X + 2, c.Y + 58, 16, _downloadTask is not null ? Theme.Trayek : Theme.EnamelDim);
        float cardW = 352, cardH = 198, gap = 22;
        int cols = Math.Max(1, (int)((c.Width + gap) / (cardW + gap)));
        float y0 = c.Y + 104;
        var all = Games.Select(g => (g.Info.RouteCode, g.Info.Title.ToString(), g.Info.Route.ToString(), g.Info.Genre.ToString(), (object)g)).ToList();
        foreach (var (path, doc) in _creatorScenes)
            all.Add(("UGC", doc.Name, string.IsNullOrEmpty(doc.Author) ? Path.GetFileName(path) : doc.Author, Loc.T("player.creatorworld"), doc));
        foreach (var x in _onlineList)
            all.Add(("WEB", x.Title, Loc.T("player.onlineby", x.Owner, x.Ratings == 0 ? Loc.T("player.newworld") : Loc.T("player.rated", x.Rating.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)), x.Plays), Loc.T("player.onlineworld"), x));
        _discoverScroll = MathF.Max(0, _discoverScroll - _ui.Wheel * 60);
        int rows = (all.Count + cols - 1) / cols;
        float maxScroll = MathF.Max(0, y0 + rows * (cardH + gap) - (c.Y + c.Height));
        _discoverScroll = MathF.Min(_discoverScroll, maxScroll);
        _ui.PushClip(new Rectangle(c.X - 12, y0 - 12, c.Width + 24, c.Y + c.Height - y0 + 12));
        for (int i = 0; i < all.Count; i++)
        {
            var (code, title, route, genre, payload) = all[i];
            var r = new Rectangle(c.X + i % cols * (cardW + gap), y0 + i / cols * (cardH + gap) - _discoverScroll, cardW, cardH);
            if (r.Y > c.Y + c.Height || r.Y + r.Height < y0 - 12) continue;
            bool playable = payload is GameEntry ge ? ge.Playable : payload is not OnlineExperience || _downloadTask is null;
            string artId = payload is GameEntry ga ? ga.Info.Id : "";
            if (ArtCard("disc" + i, r, artId, code, title, $"{genre} · {route}", playable))
            {
                if (payload is GameEntry entry) { int idx = Games.ToList().IndexOf(entry); Go(() => { _selected = idx; _screen = Screen.Home; }, entry.Info.RouteCode, entry.Info.Title.ToString().ToUpperInvariant()); }
                else if (payload is Akamsi.Engine.Scene.SceneDocument doc) Go(() => { _pendingScene = doc; _online = false; _screen = Screen.Setup; }, "UGC", doc.Name.ToUpperInvariant());
                else if (payload is OnlineExperience ox && _platformClient is not null) { _downloadTitle = ox.Title; _downloadTask = _platformClient.DownloadAsync(ox.Id); }
            }
        }
        _ui.PopClip();
    }

    /// <summary>Refreshes the online catalog every minute while Discover is open and finishes pending downloads.</summary>
    private void PumpOnline()
    {
        if (_platformClient is null) return;
        _discoverAge += _ui.Dt;
        if (_discoverTask is null && (_discoverAge > 60 || _discoverFirst)) { _discoverFirst = false; _discoverAge = 0; _discoverTask = _platformClient.DiscoverAsync(); }
        if (_discoverTask is { IsCompleted: true } t) { if (t.IsCompletedSuccessfully) _onlineList = t.Result; _discoverTask = null; }
        if (_downloadTask is { IsCompleted: true } d)
        {
            var doc = d.IsCompletedSuccessfully ? d.Result : null;
            _downloadTask = null;
            if (doc is null) _ui.Toasts.Show(Loc.T("platform.unreachable"), accent: Theme.Cabe);
            else Go(() => { _pendingScene = doc; _online = false; _screen = Screen.Setup; }, "WEB", doc.Name.ToUpperInvariant());
        }
    }

    // ================================================================== setup (AI team)
    private void DrawSetup(Rectangle c)
    {
        var sel = Games[_selected];
        string title = _pendingScene?.Name ?? sel.Info.Title.ToString();
        Theme.Text(Theme.Display, Loc.T("player.setup").ToUpperInvariant(), c.X, c.Y, 44, Theme.Enamel);
        Theme.Text(Theme.Body, string.Format(Loc.T("player.setuphint"), title), c.X + 2, c.Y + 58, 16, Theme.EnamelDim);

        // Start/Back sit in the title row so they stay visible on short windows (the panels below grow with the team).
        float pw = MathF.Min(980, c.Width);
        float hy = c.Y + 2;
        if (_ui.Button("go", Loc.T("menu.start") + "  ›", new Rectangle(c.X + pw - 220, hy, 220, 48), ButtonStyle.Primary) || (Raylib.IsKeyPressed(KeyboardKey.Enter) && !_ui.KeyboardCaptured))
        {
            SaveSettings();
            var scene = _pendingScene;
            Go(() => StartGame(sel, scene), scene is null ? sel.Info.RouteCode : "UGC", (scene?.Name ?? sel.Info.Title.ToString()).ToUpperInvariant());
        }
        if (_ui.Button("back", Loc.T("menu.back"), new Rectangle(c.X + pw - 220 - 152, hy, 140, 48), ButtonStyle.Ghost)
            || (Raylib.IsKeyPressed(KeyboardKey.Escape) && !_ui.KeyboardCaptured))
            Go(_pendingScene is null ? Screen.Home : Screen.Discover);

        float y = c.Y + 92;
        float teamH = 44 + _team.Count * 60 + (_team.Count < 3 ? 50 : 0) + 8;
        var panel = new Rectangle(c.X, y, pw, teamH);
        _ui.Panel(panel, fill: Theme.Alpha(Theme.MalamDeep, 0.84f));
        _ui.Eyebrow(Loc.T("hud.companions"), panel.X + 22, panel.Y + 18);
        float rowY = panel.Y + 42;
        for (int i = 0; i < _team.Count; i++)
        {
            var t = _team[i];
            var row = new Rectangle(panel.X + 16, rowY, panel.Width - 32, 54);
            Raylib.DrawRectangleRounded(row, 0.2f, 6, Theme.Alpha(Theme.MalamDeep, 0.55f));
            Ui.AiChip(row.X + 14, row.Y + 20);
            string name = t.Name;
            if (_ui.TextField("cname" + i, ref name, new Rectangle(row.X + 50, row.Y + 9, 170, 38), Loc.T("player.name"), maxLength: 16) || name != t.Name)
                _team[i] = t = t with { Name = string.IsNullOrWhiteSpace(name) ? t.Name : name };
            float bx = row.X + 236;
            if (_ui.Button("cp" + i, Loc.T(AiNames.Key(t.Personality)), new Rectangle(bx, row.Y + 9, 170, 38), ButtonStyle.Chip))
                _team[i] = t with { Personality = (Personality)(((int)t.Personality + 1) % 8) };
            _ui.Tooltip(new Rectangle(bx, row.Y + 9, 170, 38), Loc.T("player.personality"));
            if (_ui.Button("cr" + i, Loc.T(AiNames.Key(t.Role)), new Rectangle(bx + 180, row.Y + 9, 150, 38), ButtonStyle.Chip))
                _team[i] = t with { Role = (CompanionRole)(((int)t.Role + 1) % 6) };
            _ui.Tooltip(new Rectangle(bx + 180, row.Y + 9, 150, 38), Loc.T("player.role"));
            if (_ui.Button("cd" + i, Loc.T(AiNames.Key(t.Difficulty)), new Rectangle(bx + 340, row.Y + 9, 130, 38), ButtonStyle.Chip))
                _team[i] = t with { Difficulty = (Difficulty)(((int)t.Difficulty + 1) % 4) };
            _ui.Tooltip(new Rectangle(bx + 340, row.Y + 9, 130, 38), Loc.T("player.difficulty"));
            if (_ui.Button("cx" + i, Loc.T("player.remove"), new Rectangle(row.X + row.Width - 104, row.Y + 9, 92, 38), ButtonStyle.Ghost))
            { _team.RemoveAt(i); break; }
            rowY += 60;
        }
        if (_team.Count < 3 && _ui.Button("cadd", "+ " + Loc.T("player.addcompanion"), new Rectangle(panel.X + 16, rowY, 240, 42)))
        {
            string[] names = ["Ucup", "Sari", "Bimo", "Tika", "Galih", "Ayu"];
            _team.Add(new CompanionSetup(names[(_team.Count * 2 + 1) % names.Length], Personality.Penolong, CompanionRole.Scout, Difficulty.Normal));
        }

        // AI players and options
        var right = new Rectangle(c.X, panel.Y + panel.Height + 14, pw, 124);
        _ui.Panel(right, fill: Theme.Alpha(Theme.MalamDeep, 0.84f));
        _ui.Eyebrow(Loc.T("player.aiplayers"), right.X + 22, right.Y + 14);
        float ap = _aiPlayers;
        if (_ui.Slider("aip", Loc.T("player.aiplayerscount"), new Rectangle(right.X + 22, right.Y + 36, 300, 40), ref ap, 0, 6, "0")) _aiPlayers = (int)MathF.Round(ap);
        if (_ui.Button("aid", $"{Loc.T("player.difficulty")}: {Loc.T(AiNames.Key(_aiDifficulty))}", new Rectangle(right.X + 350, right.Y + 38, 220, 38), ButtonStyle.Chip))
            _aiDifficulty = (Difficulty)(((int)_aiDifficulty + 1) % 4);
        bool hasLlm = _llm.Selected?.HasKey == true;
        bool gen = _genDialogue && hasLlm;
        if (_ui.Toggle("gen", Loc.T("settings.llm"), new Rectangle(right.X + 600, right.Y + 38, right.Width - 622, 38), ref gen)) { _genDialogue = gen; SaveSettings(); }
        Theme.Text(Theme.Body, hasLlm ? Loc.T("player.llmready") : Loc.T("player.llmmissing"), right.X + 600, right.Y + 82, 12.5f, Theme.Alpha(Theme.Enamel, 0.6f));
        Theme.Text(Theme.Body, Loc.T("player.aialways"), right.X + 22, right.Y + 96, 13, Theme.BlirikBright);

    }

    // ================================================================== online connect
    private void DrawConnect(Rectangle c)
    {
        var sel = Games[_selected];
        Theme.Text(Theme.Display, Loc.T("player.playonline").ToUpperInvariant(), c.X, c.Y, 44, Theme.Enamel);
        Theme.Text(Theme.Body, Loc.T("mode.online.desc"), c.X + 2, c.Y + 58, 16, Theme.EnamelDim);
        var p = new Rectangle(c.X, c.Y + 104, 620, 250);
        _ui.Panel(p, rim: true, fill: Theme.Alpha(Theme.MalamDeep, 0.84f));
        _ui.Eyebrow(Loc.T("player.server"), p.X + 22, p.Y + 20);
        _ui.TextField("host", ref _host, new Rectangle(p.X + 22, p.Y + 44, p.Width - 44, 42), "127.0.0.1:27015");
        _ui.Eyebrow(Loc.T("player.name"), p.X + 22, p.Y + 104);
        _ui.TextField("pname", ref _playerName, new Rectangle(p.X + 22, p.Y + 128, 300, 42), "Warga", maxLength: Protocol.MaxNameLength);
        Theme.Text(Theme.Body, Loc.T("player.serverhint"), p.X + 22, p.Y + 186, 13, Theme.Alpha(Theme.Enamel, 0.6f));
        float by = p.Y + p.Height + 24;
        if (_ui.Button("join", Loc.T("player.join") + "  ›", new Rectangle(c.X, by, 200, 48), ButtonStyle.Primary))
        {
            SaveSettings();
            _team.Clear(); // online: other humans replace companions; server-authoritative play
            _aiPlayers = 0;
            Go(() => StartGame(sel), sel.Info.RouteCode, sel.Info.Title.ToString().ToUpperInvariant());
        }
        if (_ui.Button("cback", Loc.T("menu.back"), new Rectangle(c.X + 214, by, 140, 48), ButtonStyle.Ghost)) Go(() => { _online = false; _screen = Screen.Home; });
    }

    // ================================================================== settings
    private void DrawSettings(Rectangle c)
    {
        Theme.Text(Theme.Display, Loc.T("menu.settings").ToUpperInvariant(), c.X, c.Y, 44, Theme.Enamel);
        // Two columns keep the panel short enough for 640 px tall windows, so "Back" is never pushed off-screen.
        float pw = MathF.Min(1080, c.Width);
        var p = new Rectangle(c.X, c.Y + 74, pw, 316);
        _ui.Panel(p, fill: Theme.Alpha(Theme.MalamDeep, 0.84f));
        float colW = (pw - 72) / 2;
        float x = p.X + 24, y = p.Y + 22, w = colW;

        // left: display and controls
        _ui.Eyebrow(Loc.T("player.display"), x, y); y += 24;
        if (_ui.Button("slang", Loc.T("menu.language"), new Rectangle(x, y, MathF.Min(300, w), 40), ButtonStyle.Secondary)) { AudioEngine.Play(SoundIds.UiClick, 0.45f); Loc.Toggle(); }
        y += 52;
        float volPct = _volume * 100f;
        if (_ui.Slider("svol", Loc.T("settings.volume"), new Rectangle(x, y, w, 40), ref volPct, 0f, 100f, "0'%'"))
        {
            _volume = Math.Clamp(volPct / 100f, 0f, 1f);
            AudioEngine.MasterVolume = _volume;
        }
        y += 54;
        bool rm = _reduceMotion;
        if (_ui.Toggle("srm", Loc.T("settings.reducemotion"), new Rectangle(x, y, w, 40), ref rm)) { _reduceMotion = rm; Ui.ReduceMotion = rm; if (_game is not null) _game.Camera.ReduceMotion = rm; }
        y += 50;
        if (_ui.Slider("sui", Loc.T("settings.uiscale"), new Rectangle(x, y, w, 40), ref _uiScale, 0.8f, 1.4f)) Theme.Scale = _uiScale;
        y += 54;
        if (_ui.Slider("smouse", Loc.T("player.mouse"), new Rectangle(x, y, w, 40), ref _sensitivity, 0.0015f, 0.01f, "0.0000") && _game is not null) _game.MouseSensitivity = _sensitivity;

        // right: AI and graphics
        x = p.X + 48 + colW; y = p.Y + 22;
        _ui.Eyebrow(Loc.T("player.ai"), x, y); y += 24;
        bool gen = _genDialogue;
        if (_ui.Toggle("sgen", Loc.T("settings.llm"), new Rectangle(x, y, w, 40), ref gen)) _genDialogue = gen;
        y += 48;
        _ui.Paragraph(Loc.T("player.llmexplain"), new Rectangle(x, y, w, 80), 13.5f);
        y += 96;
        _ui.Eyebrow(Loc.T("settings.quality"), x, y); y += 24;
        Theme.Text(Theme.Mono, $"{_assets.Quality}  ·  --quality low|medium|high", x, y, 13, Theme.Alpha(Theme.Enamel, 0.6f));

        if (_ui.Button("sdone", Loc.T("menu.back"), new Rectangle(c.X, p.Y + p.Height + 20, 160, 46), ButtonStyle.Primary)
            || (Raylib.IsKeyPressed(KeyboardKey.Escape) && !_ui.KeyboardCaptured && _screen == Screen.Settings))
        {
            SaveSettings();
            _screen = _settingsReturn;
            if (_screen == Screen.Playing && _game is not null) _game.Paused = true;
        }
    }

    // ================================================================== credits
    private void DrawCredits(Rectangle full, float dt)
    {
        var area = new Rectangle(0, NavH + 10, full.Width, full.Height - NavH - 70);
        _credits.Draw(area, dt, Raylib.IsMouseButtonDown(MouseButton.Left) || Raylib.IsKeyDown(KeyboardKey.Space));
        if (_credits.Finished) _credits.Reset();
        if (_ui.Button("cdone", Loc.T("menu.back"), new Rectangle(full.Width - 184, full.Height - 70, 150, 44), ButtonStyle.Secondary) || Raylib.IsKeyPressed(KeyboardKey.Escape))
            Go(Screen.Home);
    }
}
