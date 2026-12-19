using Raylib_cs;

namespace Akamsi.UI;

/// <summary>
/// Keeps the window inside the monitor. Windows shrinks a window that is larger than the screen
/// (for example 1600x900 on a 1366x768 laptop), but raylib keeps its own idea of the size, so the
/// picture gets cropped (the top bar disappears) and the mouse no longer matches what is drawn.
/// Calling this right after InitWindow resizes the window through raylib so both agree.
/// </summary>
public static class WindowFit
{
    public static void Apply(int minWidth, int minHeight)
    {
        int mon = Raylib.GetCurrentMonitor();
        int mw = Raylib.GetMonitorWidth(mon), mh = Raylib.GetMonitorHeight(mon);
        if (mw <= 0 || mh <= 0) return;

        // leave room for the taskbar/dock and the title bar
        int maxW = (int)(mw * 0.96f), maxH = (int)(mh * 0.86f);
        int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
        int minW = Math.Min(minWidth, maxW), minH = Math.Min(minHeight, maxH);
        Raylib.SetWindowMinSize(minW, minH);
        if (w <= maxW && h <= maxH) return;

        float k = MathF.Min((float)maxW / w, (float)maxH / h);
        int nw = Math.Max(minW, (int)(w * k)), nh = Math.Max(minH, (int)(h * k));
        Raylib.SetWindowSize(nw, nh);
        var pos = Raylib.GetMonitorPosition(mon);
        Raylib.SetWindowPosition((int)pos.X + (mw - nw) / 2, (int)pos.Y + Math.Max(0, (int)((mh - nh) * 0.4f)));
    }
}
