using Akamsi.Client.Platform;
using Akamsi.Core;
using Akamsi.UI;
using Raylib_cs;

namespace Akamsi.Studio;

/// <summary>
/// Publish tab: sign in to a creator account on the Akamsi platform and submit the current world for moderation.
/// The platform runs the same static sandbox check on scripts and refuses accounts under 13. The token is kept in
/// memory for this Studio session only.
/// </summary>
public sealed partial class StudioApp
{
    private PlatformClient? _platform;
    private string _pubUrl = PlatformClient.ConfiguredUrl ?? "http://localhost:5080";
    private string _pubName = "", _pubPassword = "", _pubTitle = "", _pubDescription = "";
    private Task<string?>? _signIn;
    private Task<PublishResult>? _publish;
    private PublishResult? _lastPublish;
    private string? _signInError;

    private PlatformClient Platform()
    {
        if (_platform is null || _platform.BaseUrl != _pubUrl.TrimEnd('/')) { _platform?.Dispose(); _platform = new PlatformClient(_pubUrl); }
        return _platform;
    }

    private void PumpPublish()
    {
        if (_signIn is { IsCompleted: true } si)
        {
            _signInError = si.IsCompletedSuccessfully ? si.Result : Loc.T("platform.unreachable");
            _signIn = null;
            _pubPassword = "";
            if (_signInError is null) _ui.Toasts.Show(Loc.T("studio.pub.signedin", _platform?.SignedInAs ?? ""));
        }
        if (_publish is { IsCompleted: true } pt)
        {
            _lastPublish = pt.IsCompletedSuccessfully ? pt.Result : new PublishResult(false, 0, Loc.T("platform.unreachable"), []);
            _publish = null;
            _ui.Toasts.Show(_lastPublish.Message, accent: _lastPublish.Accepted ? Theme.Blirik : Theme.Cabe);
        }
    }

    private void DrawPublish(Rectangle b)
    {
        float y = b.Y;
        Theme.Text(Theme.Bold, Loc.T("studio.pub.title"), b.X, y, 18, Theme.Enamel);
        y += 28;
        _ui.Paragraph(Loc.T("studio.pub.hint"), new Rectangle(b.X, y, b.Width, 60), 13, Theme.EnamelDim);
        y += 58;

        _ui.Label(Loc.T("studio.pub.server"), b.X, y, 13, Theme.EnamelDim);
        y += 20;
        _ui.TextField("pub.url", ref _pubUrl, new Rectangle(b.X, y, b.Width, 34), "https://…", maxLength: 200);
        y += 46;

        var p = _platform;
        if (p is not { SignedIn: true })
        {
            _ui.Label(Loc.T("studio.pub.account"), b.X, y, 13, Theme.EnamelDim);
            y += 20;
            _ui.TextField("pub.name", ref _pubName, new Rectangle(b.X, y, b.Width, 34), Loc.T("studio.pub.name"), maxLength: 20);
            y += 40;
            _ui.TextField("pub.pass", ref _pubPassword, new Rectangle(b.X, y, b.Width, 34), Loc.T("studio.pub.password"), password: true, maxLength: 128);
            y += 42;
            bool can = _signIn is null && _pubName.Trim().Length >= 3 && _pubPassword.Length >= 8;
            if (_ui.Button("pub.signin", _signIn is null ? Loc.T("studio.pub.signin") : Loc.T("studio.pub.working"), new Rectangle(b.X, y, 150, 36), ButtonStyle.Primary, can))
                _signIn = Platform().SignInAsync(_pubName.Trim(), _pubPassword);
            y += 46;
            if (_signInError is not null) { _ui.Paragraph(_signInError, new Rectangle(b.X, y, b.Width, 40), 13, Theme.Cabe); y += 36; }
            return;
        }

        Theme.Text(Theme.Body, Loc.T("studio.pub.as", p.SignedInAs ?? ""), b.X, y + 8, 14, Theme.BlirikBright);
        if (_ui.Button("pub.signout", Loc.T("studio.pub.signout"), new Rectangle(b.X + b.Width - 100, y, 100, 32), ButtonStyle.Ghost)) { p.SignOut(); _lastPublish = null; }
        y += 46;

        if (_pubTitle.Length == 0) _pubTitle = _scene.Doc.Name;
        _ui.Label(Loc.T("studio.pub.worldtitle"), b.X, y, 13, Theme.EnamelDim);
        y += 20;
        _ui.TextField("pub.wtitle", ref _pubTitle, new Rectangle(b.X, y, b.Width, 34), _scene.Doc.Name, maxLength: 60);
        y += 44;
        _ui.Label(Loc.T("studio.pub.description"), b.X, y, 13, Theme.EnamelDim);
        y += 20;
        _ui.TextField("pub.wdesc", ref _pubDescription, new Rectangle(b.X, y, b.Width, 34), _scene.Doc.Description, maxLength: 500);
        y += 46;

        string summary = Loc.T("studio.pub.summary", _scene.Doc.Objects.Count, _scene.Doc.Scripts.Count);
        Theme.Text(Theme.Mono, summary, b.X, y, 12, Theme.Alpha(Theme.Enamel, 0.6f));
        y += 24;
        bool canPublish = _publish is null && _pubTitle.Trim().Length > 0;
        if (_ui.Button("pub.send", _publish is null ? Loc.T("studio.pub.send") : Loc.T("studio.pub.working"), new Rectangle(b.X, y, b.Width, 40), ButtonStyle.Primary, canPublish))
        {
            CommitScriptEditor();
            _publish = p.PublishAsync(_pubTitle.Trim(), _pubDescription.Trim().Length > 0 ? _pubDescription.Trim() : _scene.Doc.Description, _scene.Doc);
        }
        y += 52;

        if (_lastPublish is { } r)
        {
            var col = r.Accepted ? Theme.BlirikBright : Theme.Cabe;
            Raylib.DrawRectangleRounded(new Rectangle(b.X, y, b.Width, 4), 1, 4, col);
            y += 12;
            _ui.Paragraph(r.Accepted ? $"#{r.Id} · {r.Message}" : r.Message, new Rectangle(b.X, y, b.Width, 60), 14, col);
            y += 44;
            foreach (var d in r.Diagnostics.Take(6))
            {
                _ui.Paragraph(d, new Rectangle(b.X, y, b.Width, 40), 12, Theme.EnamelDim);
                y += 34;
            }
        }
    }
}
