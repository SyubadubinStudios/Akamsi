using Akamsi.Core;
using Raylib_cs;

namespace Akamsi.UI;

/// <summary>
/// Scrolling credits ("Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios"). Headings use the display face
/// on a route-board strip; scroll speeds up while the mouse button is held.
/// </summary>
public sealed class CreditsRoll
{
    private float _offset;
    public bool Finished { get; private set; }

    public void Reset() { _offset = 0; Finished = false; }

    public void Draw(Rectangle area, float dt, bool fast)
    {
        _offset += dt * (fast ? 220 : 48);
        var lines = AkamsiInfo.CreditLines();
        float y = area.Y + area.Height - _offset;
        float cx = area.X + area.Width / 2;
        Raylib.BeginScissorMode((int)area.X, (int)area.Y, (int)area.Width, (int)area.Height);
        foreach (string line in lines)
        {
            if (line.StartsWith('#'))
            {
                string text = line[1..].ToUpperInvariant();
                var m = Theme.Measure(Theme.Display, text, 34);
                var strip = new Rectangle(cx - m.X / 2 - 18, y - 4, m.X + 36, m.Y + 8);
                if (y > area.Y - 60 && y < area.Y + area.Height + 20)
                {
                    Raylib.DrawRectangleRounded(strip, 0.15f, 6, Theme.Trayek);
                    Theme.Text(Theme.Display, text, cx - m.X / 2, y, 34, Theme.Ink);
                }
                y += m.Y + 26;
            }
            else
            {
                var m = Theme.Measure(Theme.Body, line, 20);
                bool creator = line.Contains(AkamsiInfo.Creator) || line == AkamsiInfo.GameDesigner;
                if (y > area.Y - 40 && y < area.Y + area.Height + 20)
                    Theme.Text(creator ? Theme.Bold : Theme.Body, line, cx - m.X / 2, y, creator ? 22 : 20, creator ? Theme.Enamel : Theme.EnamelDim);
                y += line.Length == 0 ? 22 : m.Y + 10;
            }
        }
        Raylib.EndScissorMode();
        // soft fade at both edges
        Raylib.DrawRectangleGradientV((int)area.X, (int)area.Y, (int)area.Width, 90, Theme.Malam, Theme.Alpha(Theme.Malam, 0));
        Raylib.DrawRectangleGradientV((int)area.X, (int)(area.Y + area.Height - 90), (int)area.Width, 90, Theme.Alpha(Theme.Malam, 0), Theme.Malam);
        if (y < area.Y) Finished = true;
    }
}
