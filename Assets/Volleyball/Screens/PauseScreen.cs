using System;
using System.Collections.Generic;

namespace Volleyball.Screens
{
    public struct Tint
    {
        public float R, G, B, A;
        public Tint(int rgb, float alpha = 1)
        {
            R = ((rgb >> 16) & 255) / 255f;
            G = ((rgb >> 8) & 255) / 255f;
            B = (rgb & 255) / 255f;
            A = alpha;
        }
    }

    public enum Align { Left, Center, Right }

    /// <summary>Somewhere to draw on. Positions are in a 1920 by 1080 space with the origin at the top left.</summary>
    public interface ISurface
    {
        void Box(float x, float y, float width, float height, float corner, Tint color);
        void Text(string text, float x, float y, float width, float height, int size, bool bold, Align align, Tint color);
        float Measure(string text, int size, bool bold);
    }

    public enum PauseChoice { None, Resume, Restart, SwitchMode }

    /// <summary>The pause menu: what's on it, how to move around it, and how it's laid out.</summary>
    public class PauseScreen
    {
        static readonly Tint Backdrop = new Tint(0x07182B, 0.80f), Panel = new Tint(0x0E2740, 0.96f);
        static readonly Tint White = new Tint(0xFFFFFF), Soft = new Tint(0xA9BED3), Sun = new Tint(0xFFC83D);
        static readonly Tint Dark = new Tint(0x07182B), Idle = new Tint(0x1B3B5A), Key = new Tint(0xF2F6FA), KeyEdge = new Tint(0x8FA5BA);

        const float MenuX = 130, MenuWidth = 430, ItemTop = 400, ItemHeight = 84, ItemGap = 18;
        const float ListX = 650, ListWidth = 1140, ListTop = 90, ListHeight = 900;

        static readonly PauseChoice[] Items = { PauseChoice.Resume, PauseChoice.SwitchMode, PauseChoice.Restart };

        public int Selected { get; private set; }
        public Device Device { get; private set; }
        public bool OnePlayer;
        public string Score = "";

        public void Open(Device device)
        {
            Selected = 0;
            Device = device;
        }

        public void MoveSelection(int step) => Selected = (Selected + step + Items.Length) % Items.Length;
        public void ChangeDevice(int step) => Device = (Device)(((int)Device + step + 3) % 3);
        public PauseChoice Choose() => Items[Selected];

        /// <summary>Selects whatever the mouse is over. Returns true if that's a menu item.</summary>
        public bool Point(float x, float y)
        {
            for (int i = 0; i < Items.Length; i++)
            {
                float top = ItemTop + i * (ItemHeight + ItemGap);
                if (x < MenuX || x > MenuX + MenuWidth || y < top || y > top + ItemHeight) continue;
                Selected = i;
                return true;
            }
            return false;
        }

        /// <summary>Returns the device tab under the mouse, or null.</summary>
        public Device? TabAt(float x, float y)
        {
            for (int i = 0; i < 3; i++)
                if (x >= TabX(i) && x <= TabX(i) + TabWidth && y >= ListTop + 28 && y <= ListTop + 80) return (Device)i;
            return null;
        }

        public void Show(Device device) => Device = device;

        const float TabWidth = 170;
        static float TabX(int i) => ListX + ListWidth - 40 - (3 - i) * (TabWidth + 10) + 10;

        public void Draw(ISurface surface)
        {
            surface.Box(-2000, -2000, 5920, 5080, 0, Backdrop);
            DrawMenu(surface);
            DrawControls(surface);
        }

        void DrawMenu(ISurface surface)
        {
            surface.Box(MenuX, 196, 64, 8, 4, Sun);
            surface.Text("Paused", MenuX, 215, MenuWidth, 100, 84, true, Align.Left, White);
            surface.Text(Score, MenuX, 318, MenuWidth, 40, 28, false, Align.Left, Soft);

            for (int i = 0; i < Items.Length; i++)
            {
                bool selected = i == Selected;
                float top = ItemTop + i * (ItemHeight + ItemGap);
                surface.Box(MenuX, top, MenuWidth, ItemHeight, 14, selected ? Sun : Idle);
                surface.Text(Label(Items[i]), MenuX + 28, top, MenuWidth - 56, ItemHeight, 32, true, Align.Left, selected ? Dark : White);
            }

            string help = Device == Device.Keyboard ? "Enter to choose, Esc to resume"
                : Device == Device.Xbox ? "A to choose, B to resume" : "Cross to choose, Circle to resume";
            float below = ItemTop + Items.Length * (ItemHeight + ItemGap) + 10;
            surface.Text(help, MenuX, below, MenuWidth, 34, 24, false, Align.Left, Soft);
        }

        string Label(PauseChoice choice)
        {
            switch (choice)
            {
                case PauseChoice.Resume: return "Resume";
                case PauseChoice.Restart: return "Restart match";
                default: return OnePlayer ? "Playing: one player" : "Playing: both players";
            }
        }

        void DrawControls(ISurface surface)
        {
            surface.Box(ListX, ListTop, ListWidth, ListHeight, 26, Panel);
            surface.Text("Controls", ListX + 40, ListTop + 24, 400, 60, 42, true, Align.Left, White);
            string[] tabs = { "Keyboard", "Xbox", "PS5" };
            for (int i = 0; i < 3; i++)
            {
                bool open = i == (int)Device;
                surface.Box(TabX(i), ListTop + 28, TabWidth, 52, 26, open ? White : Idle);
                surface.Text(tabs[i], TabX(i), ListTop + 28, TabWidth, 52, 24, true, Align.Center, open ? Dark : Soft);
            }

            const float rowHeight = 51, titleHeight = 40, groupGap = 14;
            float y = ListTop + 100;
            foreach (ControlGroup group in ControlList.Groups)
            {
                surface.Text(group.Title, ListX + 40, y, 500, titleHeight, 22, true, Align.Left, Sun);
                y += titleHeight;
                foreach (ControlRow row in group.Rows)
                {
                    surface.Text(row.Action, ListX + 40, y, 280, rowHeight, 28, true, Align.Left, White);
                    DrawButtons(surface, row.Buttons(Device), ListX + 330, y, rowHeight);
                    surface.Text(row.Note, ListX + 665, y, ListWidth - 695, rowHeight, 24, false, Align.Left, Soft);
                    y += rowHeight;
                }
                y += groupGap;
            }
        }

        static void DrawButtons(ISurface surface, string text, float x, float y, float rowHeight)
        {
            const int size = 23;
            const float height = 38;
            float top = y + (rowHeight - height) / 2;
            foreach (string part in Split(text))
            {
                if (part[0] != '[')
                {
                    float plain = surface.Measure(part, size, false);
                    surface.Text(part, x, y, plain + 8, rowHeight, size, false, Align.Left, Soft);
                    x += plain + 10;
                    continue;
                }
                string name = part.Trim('[', ']');
                float width = Math.Max(height, surface.Measure(name, size, true) + 24);
                surface.Box(x, top + 3, width, height, 9, KeyEdge);
                surface.Box(x, top, width, height - 1, 9, Key);
                surface.Text(name, x, top - 1, width, height, size, true, Align.Center, ButtonColor(name));
                x += width + 8;
            }
        }

        /// <summary>Face buttons keep the colors they have on the controller.</summary>
        static Tint ButtonColor(string name)
        {
            switch (name)
            {
                case "Cross": return new Tint(0x2F62C9);
                case "Circle": return new Tint(0xC93434);
                case "Square": return new Tint(0xB0418F);
                case "Triangle": return new Tint(0x17845C);
                default: return Dark;
            }
        }

        static IEnumerable<string> Split(string text)
        {
            int i = 0;
            while (i < text.Length)
            {
                if (text[i] == ' ') { i++; continue; }
                int end = text[i] == '[' ? text.IndexOf(']', i) + 1 : text.IndexOf(' ', i);
                if (end <= 0) end = text.Length;
                yield return text.Substring(i, end - i);
                i = end;
            }
        }
    }
}
