using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Volleyball.Screens;

// Draws the pause screen into a list, to check its layout and preview it without Unity.
class Recorder : ISurface
{
    public readonly List<string> Html = new List<string>();
    public readonly List<(string text, float x, float right, float y, float bottom)> Texts = new List<(string, float, float, float, float)>();
    static string Css(Tint t) => $"rgba({t.R * 255:F0},{t.G * 255:F0},{t.B * 255:F0},{t.A})";

    public void Box(float x, float y, float w, float h, float corner, Tint c) =>
        Html.Add($"<div style='left:{x}px;top:{y}px;width:{w}px;height:{h}px;border-radius:{corner}px;background:{Css(c)}'></div>");

    public void Text(string text, float x, float y, float w, float h, int size, bool bold, Align align, Tint c)
    {
        Html.Add($"<div style='left:{x}px;top:{y}px;width:{w}px;line-height:{h}px;height:{h}px;font-size:{size}px;font-weight:{(bold ? 700 : 400)};text-align:{align.ToString().ToLower()};color:{Css(c)}'>{text}</div>");
        float width = Measure(text, size, bold);
        float left = align == Align.Center ? x + (w - width) / 2 : x;
        Texts.Add((text, left, left + width, y, y + h));
    }

    public void Picture(string name, float x, float y, float w, float h, Tint c)
    {
        string file = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, $"../../../../Assets/Volleyball/Resources/Menu/{name}.png"));
        if (!File.Exists(file)) Missing.Add(name);
        // An icon is drawn through a mask, which gives it the tint.
        Html.Add(c.R + c.G + c.B > 2.99f && w > 200 ? $"<img src='file://{file}' style='position:absolute;left:{x}px;top:{y}px;width:{w}px;height:{h}px'>"
            : $"<div style='left:{x}px;top:{y}px;width:{w}px;height:{h}px;background:{Css(c)};-webkit-mask:url(file://{file}) center/contain'></div>");
    }
    public readonly List<string> Missing = new List<string>();

    // Close to Arial's average letter widths.
    public float Measure(string text, int size, bool bold) => text.Sum(c =>
        " il.,'I".Contains(c) ? .27f : "fjrt[]-".Contains(c) ? .34f : "mwMW".Contains(c) ? .86f : char.IsUpper(c) ? .70f : .55f) * size * (bold ? 1.05f : 1f);
}

static class ScreenTests
{
    public static void Run(Action<bool, string> check)
    {
        bool overlap = false, outside = false;
        foreach (bool sound in new[] { false, true })
        foreach (Device device in Enum.GetValues(typeof(Device)))
        {
            var recorder = new Recorder();
            var screen = new PauseScreen { Score = "You 10, CPU 12" };
            screen.Open(device);
            if (sound) screen.OpenSound();
            screen.Draw(recorder);
            var t = recorder.Texts;
            foreach (var a in t)
            {
                outside |= a.x < 0 || a.right > 1770 || a.bottom > 980;
                foreach (var b in t)
                    if (!a.Equals(b) && a.y == b.y && a.x < b.x && a.right > b.x - 4) { overlap = true; Console.WriteLine($"   overlap: {a.text} / {b.text}"); }
            }
        }
        check(!overlap && !outside, "pause screen text fits, for every controller");
        var menu = new PauseScreen();
        menu.Move(-1);
        bool wraps = menu.Choose() == PauseChoice.Leave;
        check(wraps && menu.Point(300, 400) && menu.Choose() == PauseChoice.Resume, "menu selection wraps around and follows the mouse");
        menu.FullScreen = false;
        var shown = new Recorder(); menu.Draw(shown);
        var levels = new SoundLevels();
        menu = new PauseScreen(levels);
        menu.OpenSound();
        menu.Side(-3); menu.Move(1); menu.Side(5); menu.Move(1); menu.ConfirmSound(false);
        bool slid = levels[SoundKind.Music] == 4 && levels[SoundKind.Background] == 10 && levels[SoundKind.Game] == 8;
        bool clicked = menu.Point(156, 400);
        menu.ConfirmSound(true);
        check(slid && clicked && levels[SoundKind.Music] == 0 && levels.Loudness(SoundKind.Music) == 0 && Math.Abs(new SoundLevels().Loudness(SoundKind.Game) - 1) < 1e-6f,
            "the sound sliders move with buttons and the mouse, down to off");
        check(shown.Texts.Any(t => t.text == "Full screen: off"), "the pause screen offers full screen or a window");
    }

    public static string Page(Recorder recorder) =>
        "<html><style>body{margin:0;width:1920px;height:1080px;overflow:hidden;background:url(a.png) center/cover;font-family:Arial,'Liberation Sans'}div{position:absolute;white-space:nowrap}</style>" + string.Join("\n", recorder.Html) + "</html>";

    public static void Save(string path, Device device, bool sound = false)
    {
        var recorder = new Recorder();
        var screen = new PauseScreen { Score = "You 3, CPU 2" };
        screen.Open(device);
        if (sound) screen.OpenSound();
        screen.Draw(recorder);
        File.WriteAllText(path, Page(recorder));
    }
}
