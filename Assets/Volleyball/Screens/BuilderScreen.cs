using System;
using System.Collections.Generic;
using System.Linq;
using Volleyball.Core;

namespace Volleyball.Screens
{
    /// <summary>Where a player is built: skill points, body, face, outfit and name. The player stands in 3D beside it.</summary>
    public class BuilderScreen : IScreen
    {
        const float X = 90, Width = 570, TabsY = 150, RowsY = 236, RowPitch = 68, RowHeight = 58;
        const int MostLetters = 11;

        static readonly string[] Tabs = { "Skills", "Body", "Face", "Outfit", "Name" };
        static readonly string[] FirstNames =
        {
            "Alex", "Avery", "Blake", "Casey", "Dani", "Drew", "Ellis", "Emery", "Finn", "Harper", "Jamie", "Jordan", "Jules", "Kendall",
            "Lane", "Logan", "Marley", "Morgan", "Noel", "Parker", "Quinn", "Reese", "Riley", "River", "Rowan", "Sage", "Sky", "Taylor", "Tatum", "Winter"
        };
        static readonly string[] LastNames =
        {
            "Adams", "Bell", "Brooks", "Cruz", "Diaz", "Ellis", "Flores", "Grant", "Hayes", "Ito", "James", "Kim", "Lane", "Lopez", "Moss",
            "Nash", "Okafor", "Park", "Reid", "Rivera", "Santos", "Shaw", "Silva", "Stone", "Torres", "Vega", "Walsh", "West", "Young", "Zhang"
        };

        class Row
        {
            public string Label;
            public Func<string> Value;
            public Action<int> Change;
            public Func<System.Numerics.Vector3?> Swatch;
            /// <summary>Set for a name, which can be typed.</summary>
            public Func<string> Text;
            public Action<string> SetText;
            /// <summary>Set for a button.</summary>
            public Action Press;
        }

        public CustomPlayer Player { get; private set; }
        public bool Typing { get; private set; }
        /// <summary>The camera moves in for the face.</summary>
        public bool CloseUp => tab == 2;
        public Device Device;

        /// <summary>Called when the person saves, leaves without saving, or deletes the player.</summary>
        public event Action Done, Dropped, Deleted;

        /// <summary>True while it asks whether to save.</summary>
        public bool Asking { get; private set; }
        public bool Unsaved => New || Player.Save() != before;
        /// <summary>The player hasn't been saved even once.</summary>
        public bool New { get; private set; }
        string before;
        readonly ButtonColumn answers = new ButtonColumn(730, 500, 460, 70, 12, "Save", "Don't save", "Keep editing");

        /// <summary>Knows which clothes are still locked.</summary>
        public Career Career;
        bool InCareer => Player.Id == Career.PlayerId;

        int tab, row, pointedTab = -1, pointedStep = 1;
        bool sureToDelete;
        List<Row> rows;

        /// <param name="made">True for a player who was only just made.</param>
        public void Open(CustomPlayer player, bool made = false)
        {
            Player = player;
            New = made;
            before = player.Save();
            Asking = false;
            tab = row = 0;
            Typing = false;
            Fill();
        }

        public static CustomPlayer Fresh(Random random)
        {
            var player = new CustomPlayer
            {
                FirstName = FirstNames[random.Next(FirstNames.Length)], LastName = LastNames[random.Next(LastNames.Length)],
                Woman = random.Next(2) == 0, Face = random.Next(Palette.Faces.Length), HeadShape = (HeadShape)random.Next(Enum.GetValues(typeof(HeadShape)).Length), Skin = random.Next(Palette.Skin.Length),
                HairColor = random.Next(4), Number = random.Next(1, 100), Pattern = (ShirtPattern)random.Next(7), Accent = random.Next(Palette.Cloth.Length)
            };
            player.Hair = player.Woman ? HairStyle.Ponytail : HairStyle.Short;
            player.Become(CustomPlayer.Types.Length - 1);
            return player;
        }

        static T Next<T>(T value, int step) where T : Enum
        {
            int count = Enum.GetValues(typeof(T)).Length;
            return (T)Enum.ToObject(typeof(T), (Convert.ToInt32(value) + step + count) % count);
        }

        /// <summary>The next one that's unlocked.</summary>
        static T Next<T>(T value, int step, Func<T, bool> unlocked) where T : Enum
        {
            do value = Next(value, step);
            while (!unlocked(value));
            return value;
        }

        bool Has(HeadStyle hat) => Career == null || Career.Has(hat);
        bool Has(ShirtPattern pattern) => Career == null || Career.Has(pattern);

        static int Next(int value, int step, int count) => (value + step + count) % count;

        void Fill()
        {
            CustomPlayer p = Player;
            rows = new List<Row>();
            void Add(string label, Func<string> value, Action<int> change, Func<System.Numerics.Vector3?> swatch = null) =>
                rows.Add(new Row { Label = label, Value = value, Change = change, Swatch = swatch });
            switch (tab)
            {
                case 0:
                    Add("Start from", () => CustomPlayer.Types[p.Kind].name, s => p.Become(Next(p.Kind, s, CustomPlayer.Types.Length)));
                    foreach (Rating rating in Enum.GetValues(typeof(Rating)))
                    {
                        Rating r = rating;
                        Add(CustomPlayer.Words(r), () => p[r].ToString(), s => p.Change(r, s));
                    }
                    break;
                case 1:
                    Add("Body", () => p.Woman ? "Woman" : "Man", s => p.Woman = !p.Woman);
                    Add("Height", () => HeightWords(p.HeightCm), s => { p.HeightCm += s; p.FitBody(); });
                    Add("Build", () => p.BuildName, s => { p.Build += s; p.FitBody(); });
                    Add("Skin", () => (p.Skin + 1).ToString(), s => p.Skin = Next(p.Skin, s, Palette.Skin.Length), () => Palette.Skin[p.Skin]);
                    break;
                case 2:
                    Add("Head shape", () => p.HeadShape.ToString(), s => p.HeadShape = Next(p.HeadShape, s));
                    Add("Face", () => (p.Face + 1).ToString(), s => p.Face = Next(p.Face, s, Palette.Faces.Length));
                    Add("Hair", () => p.Hair.ToString(), s => p.Hair = Next(p.Hair, s));
                    Add("Hair color", () => Palette.Hair[p.HairColor].name, s => p.HairColor = Next(p.HairColor, s, Palette.Hair.Length), () => Palette.Hair[p.HairColor].color);
                    if (!p.Woman) Add("Beard", () => p.Beard.ToString(), s => p.Beard = Next(p.Beard, s));
                    Add("Eyes", () => Palette.Eyes[p.Eyes].name, s => p.Eyes = Next(p.Eyes, s, Palette.Eyes.Length), () => Palette.Eyes[p.Eyes].color);
                    break;
                case 3:
                    Add("Shirt", () => p.Shirt == ShirtStyle.Tank ? "Tank top" : p.Shirt == ShirtStyle.TShirt ? "T-shirt" : "Long sleeve", s => p.Shirt = Next(p.Shirt, s));
                    Add("Pattern", () => Career.Words(p.Pattern), s => p.Pattern = Next(p.Pattern, s, Has));
                    Add("Accent", () => Palette.Cloth[p.Accent].name, s => p.Accent = Next(p.Accent, s, Palette.Cloth.Length), () => Palette.Cloth[p.Accent].color);
                    Add("Number", () => p.Number.ToString(), s => p.Number = Next(p.Number, s, 100));
                    Add("Shorts", () => p.Shorts.ToString(), s => p.Shorts = Next(p.Shorts, s));
                    Add("Shorts color", () => Palette.Shorts[p.ShortsColor], s => p.ShortsColor = Next(p.ShortsColor, s, Palette.Shorts.Length));
                    Add("On head", () => Career.Words(p.Head), s => p.Head = Next(p.Head, s, Has));
                    Add("Sunglasses", () => p.Glasses ? "On" : "Off", s => p.Glasses = !p.Glasses);
                    break;
                default:
                    rows.Add(new Row
                    {
                        Label = "First", Value = () => p.FirstName, Text = () => p.FirstName, SetText = t => p.FirstName = t,
                        Change = s => p.FirstName = Step(FirstNames, p.FirstName, s)
                    });
                    rows.Add(new Row
                    {
                        Label = "Last", Value = () => p.LastName, Text = () => p.LastName, SetText = t => p.LastName = t,
                        Change = s => p.LastName = Step(LastNames, p.LastName, s)
                    });
                    rows.Add(new Row { Label = sureToDelete ? InCareer ? "Press again to start over" : "Press again to delete" : InCareer ? "Start career over" : "Delete this player", Press = Delete });
                    break;
            }
            // Saving is on every page. On the last one, deleting comes after it.
            rows.Insert(tab == Tabs.Length - 1 ? rows.Count - 1 : rows.Count, new Row { Label = "Save and finish", Press = Finish });
            row = Math.Min(row, rows.Count - 1);
        }

        static string Step(string[] names, string name, int step) => names[Next(Math.Max(0, Array.IndexOf(names, name)), step, names.Length)];

        public static string HeightWords(int cm)
        {
            int inches = (int)MathF.Round(cm / 2.54f);
            return $"{inches / 12}'{inches % 12}\"  {cm / 100f:0.00} m";
        }

        void Finish()
        {
            if (Player.FirstName.Trim().Length + Player.LastName.Trim().Length == 0) Player.FirstName = "Player";
            Typing = Asking = false;
            Done?.Invoke();
        }

        /// <summary>Asks whether to save. The choice is made with Confirm.</summary>
        public void Ask()
        {
            Asking = true;
            Typing = false;
            answers.Selected = 0;
        }

        void Answer()
        {
            Asking = false;
            if (answers.Selected == 0) Finish();
            else if (answers.Selected == 1)
            {
                Player.Restore(before);
                Dropped?.Invoke();
            }
        }

        void Delete()
        {
            if (sureToDelete)
            {
                sureToDelete = false;
                Deleted?.Invoke();
                return;
            }
            sureToDelete = true;
            Fill();
        }

        void Open(int newTab)
        {
            tab = newTab;
            sureToDelete = false;
            Fill();
        }

        void Calm()
        {
            if (!sureToDelete) return;
            sureToDelete = false;
            Fill();
        }

        // ---------------------------------------------------------------- presses

        /// <summary>The tabs are above the first row.</summary>
        public void Move(int step)
        {
            if (Asking)
            {
                answers.Move(step);
                return;
            }
            row = (row + 1 + step + rows.Count + 1) % (rows.Count + 1) - 1;
            Calm();
        }

        public void Side(int step)
        {
            if (Asking) return;
            if (row < 0) Open(Next(tab, step, Tabs.Length));
            else if (rows[row].Change != null) Change(rows[row], step);
        }

        void Change(Row r, int step)
        {
            bool woman = Player.Woman;
            r.Change(step);
            if (woman != Player.Woman) Fill();
        }

        public void Confirm(bool mouse)
        {
            if (Asking)
            {
                Answer();
                return;
            }
            if (mouse && pointedTab >= 0)
            {
                Open(pointedTab);
                row = Math.Min(0, rows.Count - 1);
                return;
            }
            if (row < 0) Open(Next(tab, 1, Tabs.Length));
            else if (rows[row].Press != null) rows[row].Press();
            else if (rows[row].Text != null && !(mouse && pointedStep != 0)) Typing = true;
            else Change(rows[row], mouse ? pointedStep : 1);
        }

        /// <summary>Leaves, but asks first if there's something to save.</summary>
        public void Back()
        {
            if (Asking) Asking = false;
            else if (Unsaved) Ask();
            else Dropped?.Invoke();
        }

        public bool Point(float x, float y)
        {
            if (Asking) return answers.Point(x, y);
            pointedTab = -1;
            if (y >= TabsY && y <= TabsY + 56 && x >= X && x < X + Width)
            {
                pointedTab = (int)((x - X) / (Width / Tabs.Length));
                return true;
            }
            int over = (int)Math.Floor((y - RowsY) / RowPitch);
            if (x < X || x > X + Width || over < 0 || over >= rows.Count) return false;
            if (over != row) Calm();
            row = over;
            // The arrows are at the two ends of the value. The middle of a name starts typing.
            pointedStep = x > X + Width - 70 ? 1 : x > X + 230 && x < X + 290 ? -1 : rows[row].Text != null ? 0 : 1;
            return true;
        }

        /// <summary>A letter from the keyboard while typing a name.</summary>
        public void Type(char letter)
        {
            Row r = rows[Math.Max(row, 0)];
            if (!Typing || r.Text == null || char.IsControl(letter) || letter == '=' || r.Text().Length >= MostLetters) return;
            r.SetText(r.Text() + letter);
        }

        public void Erase()
        {
            Row r = rows[Math.Max(row, 0)];
            if (Typing && r.Text != null && r.Text().Length > 0) r.SetText(r.Text().Substring(0, r.Text().Length - 1));
        }

        public void StopTyping()
        {
            Typing = false;
            Row r = rows[Math.Max(row, 0)];
            r.SetText?.Invoke(r.Text().Trim());
        }

        // ---------------------------------------------------------------- drawing

        public void Draw(ISurface surface)
        {
            surface.Box(-2000, -2000, 2000 + X + Width + 40, 5080, 0, new Tint(0x07182B, 0.84f));
            surface.Box(X, 70, 64, 8, 4, Look.Sun);
            surface.Text(InCareer ? "Your career player" : "Build a player", X, 82, 600, 56, 40, true, Align.Left, Look.White);

            float tabWidth = Width / Tabs.Length;
            for (int i = 0; i < Tabs.Length; i++)
            {
                bool open = i == tab;
                surface.Box(X + i * tabWidth, TabsY, tabWidth - 6, 56, 14, open ? row < 0 ? Look.Sun : Look.White : Look.Idle);
                surface.Text(Tabs[i], X + i * tabWidth, TabsY, tabWidth - 6, 56, 25, true, Align.Center, open ? Look.Dark : Look.Soft);
            }

            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                float y = RowsY + i * RowPitch;
                bool on = i == row;
                Tint ink = on ? Look.Dark : Look.White;
                surface.Box(X, y, Width, RowHeight, 12, on ? Look.Sun : Look.Idle);
                surface.Text(r.Label, X + 22, y, r.Press != null ? 500 : 210, RowHeight, 27, true, Align.Left, ink);
                if (r.Press != null) continue;
                bool typing = on && Typing;
                if (!typing)
                {
                    surface.Text("<", X + 240, y, 30, RowHeight, 28, true, Align.Center, on ? Look.Dark : Look.Soft);
                    surface.Text(">", X + Width - 48, y, 30, RowHeight, 28, true, Align.Center, on ? Look.Dark : Look.Soft);
                }
                System.Numerics.Vector3? swatch = r.Swatch?.Invoke();
                if (swatch.HasValue)
                {
                    surface.Box(X + 288, y + 13, 32, 32, 8, on ? Look.Dark : Look.White);
                    surface.Box(X + 290, y + 15, 28, 28, 7, Paint(swatch.Value));
                }
                float from = swatch.HasValue ? 330 : 280;
                surface.Text(r.Value() + (typing ? "_" : ""), X + from, y, Width - from - 56, RowHeight, 26, true, Align.Center, ink);
            }

            float below = RowsY + rows.Count * RowPitch + 8;
            string help = Typing ? "Type a name, then press Enter"
                : row < 0 ? "Left or right changes the page"
                : rows[row].Text != null && Device == Device.Keyboard ? "Enter to type, left or right for ideas"
                : rows[row].Press != null ? $"{Look.ConfirmName(Device)} to choose"
                : tab == 0 && row > 0 ? "Hold left or right to go faster" : "Left or right to change";
            surface.Text(help, X, below, Width, 34, 24, false, Align.Left, Look.Soft);
            surface.Text($"{Look.BackName(Device)} goes back", X, below + 34, Width, 34, 24, false, Align.Left, Look.Soft);
            if (Device != Device.Phone) surface.Text((Device == Device.Keyboard ? "Q or E turns the player" : "The right stick turns the player"), X, below + 68, Width, 34, 24, false, Align.Left, Look.Soft);
            if (tab == 3 && Career != null && Career.LockedHats + Career.LockedPatterns > 0)
                surface.Text($"Win career levels to unlock {Career.LockedHats} more hats and {Career.LockedPatterns} patterns", X, below + 102, Width, 34, 22, false, Align.Left, Look.Sun);
            DrawCard(surface);
            if (Asking) DrawQuestion(surface);
        }

        void DrawQuestion(ISurface surface)
        {
            surface.Box(-2000, -2000, 6000, 5080, 0, new Tint(0x030B14, 0.6f));
            surface.Box(670, 330, 580, 470, 26, Look.Panel);
            string name = Player.FullName.Trim();
            Look.Fitted(surface, New ? $"Save {(name.Length > 0 ? name : "this player")}?" : "Save your changes?", 730, 362, 460, 58, 40, Look.White);
            surface.Text(New ? "This player hasn't been saved yet." : "They aren't saved yet.", 730, 424, 460, 40, 26, false, Align.Left, Look.Soft);
            answers.Draw(surface);
        }

        static Tint Paint(System.Numerics.Vector3 c) => new Tint((int)(c.X * 255) << 16 | (int)(c.Y * 255) << 8 | (int)(c.Z * 255));

        void DrawCard(ISurface surface)
        {
            const float left = 1330, width = 500, top = 70;
            CustomPlayer p = Player;
            surface.Box(left, top, width, 930, 26, Look.Panel);
            Look.Fitted(surface, p.FullName, left + 32, top + 24, width - 170, 52, 36, Look.White);
            surface.Text(p.TypeName, left + 32, top + 76, width - 170, 36, 25, false, Align.Left, Look.Sun);
            surface.Text(HeightWords(p.HeightCm), left + 32, top + 112, width - 170, 34, 23, false, Align.Left, Look.Soft);
            surface.Text(p.Overall.ToString(), left + width - 142, top + 20, 110, 88, 72, true, Align.Right, Look.White);
            surface.Text("Overall", left + width - 142, top + 108, 110, 34, 22, false, Align.Right, Look.Soft);

            surface.Text("Points left", left + 32, top + 168, 260, 40, 26, true, Align.Left, Look.White);
            surface.Text($"{p.PointsLeft} of {p.Points}", left + 232, top + 168, width - 264, 40, 26, true, Align.Right, p.PointsLeft > 0 ? Look.Sun : Look.Soft);
            surface.Box(left + 32, top + 212, width - 64, 12, 6, Look.Idle);
            float share = p.PointsLeft / (float)p.Points;
            if (share > 0.01f) surface.Box(left + 32, top + 212, (width - 64) * share, 12, 6, Look.Sun);

            int i = 0;
            foreach (Rating r in Enum.GetValues(typeof(Rating)))
            {
                float y = top + 246 + i * 74;
                bool on = tab == 0 && row == i + 1;
                int value = p[r], cap = p.Cap(r);
                surface.Text(CustomPlayer.Words(r), left + 32, y, 240, 38, 26, on, Align.Left, on ? Look.Sun : Look.White);
                surface.Text($"limit {cap}", left + 262, y, 110, 38, 21, false, Align.Right, Look.Soft);
                surface.Text(value.ToString(), left + width - 92, y, 60, 38, 29, true, Align.Right, value >= cap ? Look.Sun : Look.White);
                float full = width - 64;
                surface.Box(left + 32, y + 42, full, 12, 6, Look.Idle);
                surface.Box(left + 32, y + 42, full * value / 99f, 12, 6, Look.Rated(value));
                // The part of the bar this body can't reach.
                if (cap < 99) surface.Box(left + 32 + full * cap / 99f, y + 42, full * (99 - cap) / 99f, 12, 3, new Tint(0x6B2C35));
                i++;
            }
            bool stuck = tab == 0 && row > 0 && row <= CustomPlayer.RatingCount && p[(Rating)(row - 1)] < p.Cap((Rating)(row - 1));
            string note = !stuck && InCareer && p.Limit < 99 ? $"Overall can reach {p.Limit} for now." : !stuck ? "Red is out of reach for this height and build."
                : $"The next point costs {CustomPlayer.StepCost(p[(Rating)(row - 1)])}.";
            surface.Text(note, left + 32, top + 860, width - 64, 36, 21, false, Align.Left, Look.Soft);
        }
    }
}
