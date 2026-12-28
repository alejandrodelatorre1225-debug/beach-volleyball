using System;

namespace Volleyball.Screens
{
    public enum SoundKind { Music, Background, Game }

    /// <summary>How loud each kind of sound is, from 0 (off) to 10. The game starts at 7.</summary>
    public class SoundLevels
    {
        public const int Usual = 7, Most = 10;
        readonly int[] levels = { Usual, Usual, Usual };

        public event Action<SoundKind> Changed;

        public int this[SoundKind kind]
        {
            get => levels[(int)kind];
            set
            {
                int level = Math.Clamp(value, 0, Most);
                if (level == levels[(int)kind]) return;
                levels[(int)kind] = level;
                Changed?.Invoke(kind);
            }
        }

        /// <summary>What to multiply a sound by. It's 1 at the usual level. Steps are even to the ear, not in the numbers.</summary>
        public float Loudness(SoundKind kind) => MathF.Pow(this[kind] / (float)Usual, 1.7f);
    }

    /// <summary>Three sliders. The title and the pause menu both show them.</summary>
    class SoundPanel
    {
        const float RowHeight = 104, Pitch = 118;
        static readonly string[] Names = { "Music", "Background", "Game sounds" };
        static readonly string[] Notes = { "Menus and between points", "Waves, wind and birds", "Hits and the whistle" };

        readonly float x, top, width;
        readonly SoundLevels levels;
        int row, pointed;

        public SoundPanel(SoundLevels levels, float x, float top, float width)
        {
            this.levels = levels;
            this.x = x;
            this.top = top;
            this.width = width;
        }

        public float Bottom => top + Names.Length * Pitch;
        public void Open() => row = 0;
        public void Move(int step) => row = (row + step + Names.Length) % Names.Length;
        public void Side(int step) => levels[(SoundKind)row] += step;

        /// <summary>A click sets the slider to where the mouse is. A button turns it up a step, and from the top back to off.</summary>
        public void Confirm(bool mouse)
        {
            var kind = (SoundKind)row;
            levels[kind] = mouse ? pointed : levels[kind] == SoundLevels.Most ? 0 : levels[kind] + 1;
        }

        public bool Point(float px, float py)
        {
            int over = (int)Math.Floor((py - top) / Pitch);
            if (px < x || px > x + width || over < 0 || over >= Names.Length || py > top + over * Pitch + RowHeight) return false;
            row = over;
            pointed = Math.Clamp((int)Math.Round((px - x - 24) / (width - 48) * SoundLevels.Most), 0, SoundLevels.Most);
            return true;
        }

        public void Draw(ISurface surface)
        {
            for (int i = 0; i < Names.Length; i++)
            {
                float y = top + i * Pitch;
                bool selected = i == row;
                int level = levels[(SoundKind)i];
                surface.Box(x, y, width, RowHeight, 14, selected ? Look.Sun : Look.Idle);
                surface.Text(Names[i], x + 24, y + 6, width - 140, 40, 28, true, Align.Left, selected ? Look.Dark : Look.White);
                surface.Text(level == 0 ? "Off" : level.ToString(), x + width - 104, y + 6, 80, 40, 28, true, Align.Right, selected ? Look.Dark : Look.White);
                surface.Text(Notes[i], x + 24, y + 44, width - 48, 28, 20, false, Align.Left, selected ? Look.Dark : Look.Soft);
                surface.Box(x + 24, y + 80, width - 48, 10, 5, selected ? new Tint(0x07182B, 0.25f) : new Tint(0x07182B, 0.8f));
                if (level > 0) surface.Box(x + 24, y + 80, (width - 48) * level / SoundLevels.Most, 10, 5, selected ? Look.Dark : Look.Sun);
            }
        }
    }
}
