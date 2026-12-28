using System;

namespace Volleyball.Screens
{
    /// <summary>A big button with an icon or a photo, a name and a line about it.</summary>
    class Tile
    {
        public string Name, Note, Icon, Photo;
        public float X, Y, Width, Height;
        /// <summary>What the line at the bottom of the page says while this one is selected.</summary>
        public string Help;
        /// <summary>Drawn on the tile after its name, for anything special.</summary>
        public Action<ISurface, Tile, bool> Extra;
        public bool Locked;

        public Tile(string name, float x, float y, float width, float height, string icon = null, string help = null)
        {
            Name = name;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Icon = icon;
            Help = help;
        }
    }

    /// <summary>Tiles of different sizes on one page. Up, down, left and right go to the nearest one that way.</summary>
    class TileGrid
    {
        public Tile[] Tiles;
        public int Selected;
        public Tile Current => Tiles[Selected];

        public TileGrid(params Tile[] tiles) => Tiles = tiles;

        public void Move(int across, int down)
        {
            Tile from = Current;
            float fromX = from.X + from.Width / 2, fromY = from.Y + from.Height / 2, nearest = float.MaxValue;
            int best = Selected;
            for (int i = 0; i < Tiles.Length; i++)
            {
                Tile to = Tiles[i];
                float x = to.X + to.Width / 2 - fromX, y = to.Y + to.Height / 2 - fromY;
                // The gap between the edges, so a wide tile counts as close to everything under it.
                float gapX = Math.Max(0, Math.Abs(x) - (from.Width + to.Width) / 2), gapY = Math.Max(0, Math.Abs(y) - (from.Height + to.Height) / 2);
                float along = across != 0 ? x * across : y * down;
                bool apart = across != 0 ? from.Width / 2 + to.Width / 2 <= along + 1 : from.Height / 2 + to.Height / 2 <= along + 1;
                if (i == Selected || !apart) continue;
                float far = across != 0 ? gapX + gapY * 8 + Math.Abs(y) * 0.2f : gapY + gapX * 8 + Math.Abs(x) * 0.2f;
                if (across != 0 && gapY > 0 || far >= nearest) continue;
                nearest = far;
                best = i;
            }
            Selected = best;
        }

        public bool Point(float x, float y)
        {
            for (int i = 0; i < Tiles.Length; i++)
            {
                Tile t = Tiles[i];
                if (x < t.X || x > t.X + t.Width || y < t.Y || y > t.Y + t.Height) continue;
                Selected = i;
                return true;
            }
            return false;
        }

        public void Draw(ISurface surface)
        {
            for (int i = 0; i < Tiles.Length; i++) Draw(surface, Tiles[i], i == Selected);
        }

        static void Draw(ISurface surface, Tile t, bool selected)
        {
            if (selected) surface.Box(t.X - 6, t.Y - 6, t.Width + 12, t.Height + 12, 24, Look.Sun);
            Tint ink = Look.White;
            if (t.Photo != null)
            {
                surface.Picture(t.Photo, t.X, t.Y, t.Width, t.Height, Look.White);
            }
            else
            {
                surface.Box(t.X, t.Y, t.Width, t.Height, 18, selected ? Look.Sun : new Tint(0x0E2740, 0.94f));
                if (selected) ink = Look.Dark;
            }
            bool low = t.Height < 90, big = t.Height > 250;
            float pad = big ? 30 : 24;
            if (low)
            {
                Look.Fitted(surface, t.Name, t.X + pad, t.Y, t.Width - pad * 2, t.Height, 28, ink);
            }
            else
            {
                if (t.Icon != null)
                {
                    float size = big ? 120 : 60;
                    surface.Picture(t.Icon, t.X + pad - 4, t.Y + pad - 4, size, size, selected ? ink : Look.Sun);
                }
                float name = big ? 50 : 40, note = t.Note == null ? 0 : big ? 38 : 30;
                float at = t.Y + t.Height - (big ? 24 : 16) - name - note;
                Look.Fitted(surface, t.Name, t.X + pad, at, t.Width - pad * 2, name, big ? 40 : 30, ink);
                if (t.Note != null) surface.Text(t.Note, t.X + pad, at + name, t.Width - pad * 2, note, big ? 25 : 21, false, Align.Left, selected && t.Photo == null ? Look.Dark : Look.Soft);
            }
            t.Extra?.Invoke(surface, t, selected);
        }
    }
}
