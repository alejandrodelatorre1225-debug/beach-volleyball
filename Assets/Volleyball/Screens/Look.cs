using System;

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
        /// <summary>A picture from Resources/Menu. White icons take on the tint.</summary>
        void Picture(string name, float x, float y, float width, float height, Tint tint);
    }

    public interface IScreen
    {
        void Draw(ISurface surface);
    }

    /// <summary>The colours and the menu buttons every screen shares.</summary>
    static class Look
    {
        public static readonly Tint Backdrop = new Tint(0x07182B, 0.80f), Panel = new Tint(0x0E2740, 0.96f);
        public static readonly Tint White = new Tint(0xFFFFFF), Soft = new Tint(0xA9BED3), Sun = new Tint(0xFFC83D);
        public static readonly Tint Dark = new Tint(0x07182B), Idle = new Tint(0x1B3B5A);
        public static readonly Tint Home = new Tint(0x2E7BF0), Away = new Tint(0xE5503C);

        public static void Cover(ISurface surface, Tint color) => surface.Box(-2000, -2000, 5920, 5080, 0, color);

        /// <summary>Darkens the left of the screen for text, and fades out so the match behind stays in view.</summary>
        public static void Side(ISurface surface, float width, float strength = 0.78f)
        {
            const int strips = 20;
            const float wide = 24;
            surface.Box(-2000, -2000, 2000 + width, 5080, 0, new Tint(0x07182B, strength));
            for (int i = 0; i < strips; i++)
            {
                float t = (i + 0.5f) / strips;
                surface.Box(width + i * wide, -2000, wide, 5080, 0, new Tint(0x07182B, strength * (1 - t * t * (3 - 2 * t))));
            }
        }

        public static void Title(ISurface surface, string title, string below, float x, float y)
        {
            surface.Box(x, y, 64, 8, 4, Sun);
            surface.Text(title, x, y + 19, 1200, 100, 84, true, Align.Left, White);
            if (below != null) surface.Text(below, x, y + 122, 1200, 40, 28, false, Align.Left, Soft);
        }

        public static void Button(ISurface surface, string text, float x, float y, float width, float height, bool selected)
        {
            surface.Box(x, y, width, height, 14, selected ? Sun : Idle);
            int size = Math.Min(32, (int)(height * 0.52f));
            Fitted(surface, text, x + 28, y, width - 56, height, size, selected ? Dark : White);
        }

        /// <summary>Bold text that gets smaller when it's too long for its place.</summary>
        public static void Fitted(ISurface surface, string text, float x, float y, float width, float height, int size, Tint color)
        {
            while (size > 14 && surface.Measure(text, size, true) > width) size--;
            surface.Text(text, x, y, width, height, size, true, Align.Left, color);
        }

        /// <summary>The colour of a rating's bar.</summary>
        public static Tint Rated(int value) =>
            value >= 90 ? new Tint(0x46D17F) : value >= 75 ? Sun : value >= 60 ? new Tint(0xF2994A) : new Tint(0xE5604C);

        public static string WindowLabel(bool fullScreen) => fullScreen ? "Full screen: on" : "Full screen: off";
        public static string ConfirmName(Device device) =>
            device == Device.Keyboard ? "Enter" : device == Device.Xbox ? "A" : device == Device.PlayStation ? "Cross" : "Pass";
        public static string TurnName(Device device) => device == Device.Keyboard ? "Q or E" : "right stick";
        public static string BackName(Device device) =>
            device == Device.Keyboard ? "Esc" : device == Device.Xbox ? "B" : device == Device.PlayStation ? "Circle" : "Soft";
    }

    /// <summary>A column of buttons that remembers which one is selected.</summary>
    class ButtonColumn
    {
        readonly float x, top, width, height, gap;
        public string[] Labels;
        public int Selected;

        public ButtonColumn(float x, float top, float width, float height, float gap, params string[] labels)
        {
            this.x = x;
            this.top = top;
            this.width = width;
            this.height = height;
            this.gap = gap;
            Labels = labels;
        }

        public float Bottom => top + Labels.Length * (height + gap);
        public void Move(int step) => Selected = (Selected + step + Labels.Length) % Labels.Length;

        /// <summary>Selects the button under the mouse. Returns true if there is one.</summary>
        public bool Point(float px, float py)
        {
            for (int i = 0; i < Labels.Length; i++)
            {
                float y = top + i * (height + gap);
                if (px < x || px > x + width || py < y || py > y + height) continue;
                Selected = i;
                return true;
            }
            return false;
        }

        /// <summary>Darkens a button that can't be chosen.</summary>
        public void Dim(ISurface surface, int i) => surface.Box(x, top + i * (height + gap), width, height, 14, new Tint(0x07182B, 0.7f));

        public void Draw(ISurface surface)
        {
            for (int i = 0; i < Labels.Length; i++)
                Look.Button(surface, Labels[i], x, top + i * (height + gap), width, height, i == Selected);
        }
    }
}
