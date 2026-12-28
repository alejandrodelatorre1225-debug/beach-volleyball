using System;
using System.Collections.Generic;
using System.Linq;
using Volleyball.Core;

namespace Volleyball.Screens
{
    /// <summary>The pages made of tiles: the title and what's behind it, and the career.</summary>
    public partial class GameMenu
    {
        const float Left = 110;

        public readonly Career Career = new Career();
        TileGrid home, ways, pads, options, ladder;
        readonly ButtonColumn starters = new ButtonColumn(Left, 330, 560, 72, 14);
        /// <summary>The match being played, or the one that just ended.</summary>
        MatchSetup played;
        CareerLevel won;        // the level that was just beaten for the first time

        /// <summary>The page's tiles, or nothing if it has none.</summary>
        TileGrid Grid =>
            Page == MenuPage.Title ? home : Page == MenuPage.Play ? ways : Page == MenuPage.Controllers ? pads
            : Page == MenuPage.Options ? options : Page == MenuPage.Career ? ladder : null;

        /// <summary>The court to show behind the page.</summary>
        public Place ShownPlace =>
            Page == MenuPage.Career && ladder.Selected < Career.Levels.Length ? Career.Levels[ladder.Selected].Place
            : Page == MenuPage.Result && played != null ? played.Place : Setup.Place;

        void MakeTiles()
        {
            const float top = 270, gap = 20, big = 480, third = (big * 2 + gap - gap * 2) / 3;
            float Across(int i) => Left + i * (third + gap);
            home = new TileGrid(
                new Tile("Play now", Left, top, big, 330, null, "Play the computer, or play with a friend.") { Photo = "play", Note = "One match, your rules" },
                new Tile("Career", Left + big + gap, top, big, 330, null, "Win levels to raise your player from 75 to 99, and to unlock hats and jerseys.") { Photo = "career" },
                new Tile("My players", Across(0), top + 350, third, 180, "player", "Build players and change how they look and play."),
                new Tile("Controllers", Across(1), top + 350, third, 180, "pad", "See the controls, or use an iPhone as a controller."),
                new Tile("Settings", Across(2), top + 350, third, 180, "gear", "Sound and full screen."),
                new Tile("Quit", Across(0), top + 550, third, 64, null, "Close the game."));
            const float high = 400;
            ways = new TileGrid(
                new Tile("Play the computer", Left, top, third + 60, high, "solo", "You control both players on your team.") { Note = "One person" },
                new Tile("Team up", Left + third + 80, top, third + 60, high, "team", "You and a friend on one team, against the computer.") { Note = "Two people, one team" },
                new Tile("Play a friend", Left + (third + 80) * 2, top, third + 60, high, "versus", "You and a friend on different teams.") { Note = "Two people, two teams" });
            pads = new TileGrid(
                new Tile("Controls", Left, top, third + 60, high, "pad", "What every button does.") { Note = "Every button" },
                new Tile("Use an iPhone", Left + third + 80, top, third + 60, high, "phone", "Turn an iPhone into a controller.") { Note = "Scan a code to connect" });
            options = new TileGrid(
                new Tile("Sound", Left, top, third + 60, high, "sound", "Music, background and game sounds.") { Note = "Three volumes" },
                new Tile("Full screen", Left + third + 80, top, third + 60, high, "screen", "Change between full screen and a window. F11 does the same."));

            // Two rows of five levels, then what else there is to do.
            const float wide = 220, tall = 190;
            var tiles = new List<Tile>();
            for (int i = 0; i < Career.Levels.Length; i++)
            {
                CareerLevel level = Career.Levels[i];
                tiles.Add(new Tile(level.Name, Left + i % 5 * (wide + 16), 290 + i / 5 * (tall + 16), wide, tall) { Extra = DrawLevel });
            }
            tiles.Add(new Tile("My player", Left, 716, 338, 74));
            tiles.Add(new Tile("Teammate", Left + 354, 716, 460, 74));
            tiles.Add(new Tile("Back", Left + 830, 716, 334, 74));
            ladder = new TileGrid(tiles.ToArray());
        }

        /// <summary>Goes straight to a page with tiles.</summary>
        public void Open(MenuPage page)
        {
            if (page == MenuPage.Title) OpenTitle();
            else if (page == MenuPage.Career) OpenCareer();
            else Page = page;
        }

        void Choose(Tile tile)
        {
            if (Page == MenuPage.Career)
            {
                ChooseOnLadder();
                return;
            }
            switch (tile.Name)
            {
                case "Play now": Page = MenuPage.Play; break;
                case "Career": OpenCareer(); break;
                case "My players":
                    ListPlayers();
                    Page = MenuPage.MyPlayers;
                    break;
                case "Controllers": Page = MenuPage.Controllers; break;
                case "Settings": Page = MenuPage.Options; break;
                case "Quit": Quit?.Invoke(); break;
                case "Play the computer": PlaySolo(); break;
                case "Team up": Gather(GameMode.Together); break;
                case "Play a friend": Gather(GameMode.Versus); break;
                case "Controls": Page = MenuPage.Controls; break;
                case "Use an iPhone":
                    Page = MenuPage.Phone;
                    PhoneOpened?.Invoke();
                    break;
                case "Sound":
                    sound.Open();
                    Page = MenuPage.Sound;
                    break;
                case "Full screen": WindowChanged?.Invoke(); break;
            }
        }

        void Gather(GameMode mode)
        {
            Setup.Mode = mode;
            People.Clear();
            Page = MenuPage.Join;
        }

        void Play(MatchSetup setup)
        {
            played = setup;
            won = null;
            Started?.Invoke(setup);
        }

        // ---------------------------------------------------------------- the career

        /// <summary>Reads a saved career.</summary>
        public void LoadCareer(string text)
        {
            Career.Load(text);
            Roster.Career = Career.Player;
            Roster.Refresh();
            ListPlayers();
        }

        void OpenCareer()
        {
            People.Clear();
            if (Career.Player != null)
            {
                Page = MenuPage.Career;
                ladder.Selected = Career.Next.Number - 1;
                return;
            }
            starters.Labels = Roster.Custom.Select(p => "Bring " + p.FullName).Prepend("Build a new player").ToArray();
            starters.Selected = 0;
            Page = MenuPage.CareerStart;
        }

        void BeginCareer()
        {
            Career.Begin(starters.Selected == 0 ? BuilderScreen.Fresh(random) : Roster.Custom[starters.Selected - 1]);
            Roster.Career = Career.Player;
            Roster.Refresh();
            ListPlayers();
            CareerChanged?.Invoke();
            Build(Career.Player);
        }

        PlayerCard Partner => Roster.Find(Career.Partner) ?? Roster.Players[3];

        void ChooseOnLadder()
        {
            int at = ladder.Selected, levels = Career.Levels.Length;
            if (at < levels)
            {
                if (Career.Open(Career.Levels[at])) StartLevel(Career.Levels[at]);
            }
            else if (at == levels) Build(Career.Player);
            else if (at == levels + 1)
            {
                // Anyone but yourself.
                PlayerCard[] others = Roster.Players.Where(p => p.Id != Career.PlayerId).ToArray();
                Career.Partner = others[(Array.IndexOf(others, Partner) + 1) % others.Length].Id;
                CareerChanged?.Invoke();
            }
            else OpenTitle();
        }

        void StartLevel(CareerLevel level)
        {
            People.Clear();
            Play(Career.Setup(level));
        }

        /// <summary>Works out what a finished match means for the career.</summary>
        void Judge(Match match)
        {
            played = played ?? Setup;
            won = null;
            if (played.Level == null) result.Labels = new[] { "Play again", "Choose players", "Main menu" };
            else if (match.Winner != 0) result.Labels = new[] { "Try again", "Career", "Main menu" };
            else
            {
                if (Career.Win(played.Level))
                {
                    won = played.Level;
                    Roster.Refresh();
                    CareerChanged?.Invoke();
                }
                result.Labels = won?.Limit > 0 ? new[] { "Spend new points", "Career", "Main menu" } : new[] { "Career", "Play again", "Main menu" };
            }
        }

        void ChooseResult(string label)
        {
            switch (label)
            {
                case "Try again":
                case "Play again":
                    if (played.Level != null) StartLevel(played.Level);
                    else Start();
                    break;
                case "Choose players": OpenPick(); break;
                case "Spend new points": Build(Career.Player); break;
                case "Career": OpenCareer(); break;
                default: OpenTitle(); break;
            }
        }

        // ---------------------------------------------------------------- drawing

        void DrawTiles(ISurface surface)
        {
            TileGrid grid = Grid;
            Look.Side(surface, 1120, 0.70f);
            Look.Title(surface, Page == MenuPage.Title ? "Beach Volleyball" : Page == MenuPage.Play ? "Play now" : Page == MenuPage.Controllers ? "Controllers" : "Settings", null, Left, 110);
            home.Tiles[1].Note = Career.Player == null ? "Start as a 75, become a 99" : Career.Finished ? "Every level beaten" : $"Level {Career.Next.Number} of {Career.Levels.Length}";
            options.Tiles[1].Note = FullScreen ? "On" : "Off";
            grid.Draw(surface);
            float y = grid.Tiles.Max(t => t.Y + t.Height) + 26;
            surface.Text(grid.Current.Help, Left, y, 980, 38, 27, false, Align.Left, Look.White);
            Help(surface, Left, y + 40, "to choose", Page == MenuPage.Title ? null : "to go back");
        }

        void DrawStart(ISurface surface)
        {
            Look.Side(surface, 1120, 0.78f);
            Look.Title(surface, "Career", "Ten levels. You start as a 75 and can end as a 99.", Left, 110);
            starters.Draw(surface);
            surface.Text("A player you bring keeps their looks. The copy in My players stays as it is.", Left, starters.Bottom + 8, 980, 36, 25, false, Align.Left, Look.Soft);
            Help(surface, Left, starters.Bottom + 46, "to choose", "to go back");
        }

        /// <summary>The number, the court and what's to be won on a level's tile.</summary>
        void DrawLevel(ISurface surface, Tile tile, bool selected)
        {
            CareerLevel level = Career.Levels[Array.IndexOf(ladder.Tiles, tile)];
            bool beaten = level.Number <= Career.Beaten, open = Career.Open(level);
            Tint ink = selected ? Look.Dark : Look.White, soft = selected ? Look.Dark : Look.Soft;
            surface.Text(level.Number.ToString(), tile.X + 24, tile.Y + 14, 90, 64, 54, true, Align.Left, open ? ink : soft);
            if (level.Limit > 0)
            {
                surface.Box(tile.X + tile.Width - 88, tile.Y + 22, 66, 44, 12, selected ? Look.Dark : Look.Sun);
                surface.Text(level.Limit.ToString(), tile.X + tile.Width - 88, tile.Y + 22, 66, 44, 28, true, Align.Center, selected ? Look.Sun : Look.Dark);
            }
            surface.Text(beaten ? "Beaten" : open ? "Next" : "Locked", tile.X + 24, tile.Y + 84, 170, 30, 21, true, Align.Left, selected ? Look.Dark : beaten ? new Tint(0x46D17F) : open ? Look.Sun : Look.Soft);
            if (!open && !selected) surface.Box(tile.X, tile.Y, tile.Width, tile.Height, 18, new Tint(0x07182B, 0.45f));
        }

        void DrawCareer(ISurface surface)
        {
            Look.Side(surface, 1330, 0.74f);
            surface.Box(Left, 80, 64, 8, 4, Look.Sun);
            surface.Text("Career", Left, 92, 500, 80, 66, true, Align.Left, Look.White);
            CustomPlayer player = Career.Player;
            Look.Fitted(surface, $"{player.FullName}, {player.Overall} overall", Left, 176, 620, 40, 28, Look.White);

            // The four steps from 75 to 99.
            int[] steps = { Career.FirstLimit, 85, 95, 99 };
            for (int i = 0; i < steps.Length; i++)
            {
                bool reached = Career.Limit >= steps[i];
                float x = 850 + i * 108;
                surface.Box(x, 172, 98, 48, 12, reached ? Look.Sun : Look.Idle);
                surface.Text(steps[i].ToString(), x, 172, 98, 48, 28, true, Align.Center, reached ? Look.Dark : Look.Soft);
            }
            surface.Text("Highest overall so far", 850, 130, 424, 36, 23, false, Align.Left, Look.Soft);

            ladder.Tiles[Career.Levels.Length + 1].Name = "Teammate: " + Partner.ShortName;
            ladder.Tiles[Career.Levels.Length].Name = player.PointsLeft > 0 ? $"My player ({player.PointsLeft} to spend)" : "My player";
            ladder.Draw(surface);

            const float y = 812;
            if (ladder.Selected < Career.Levels.Length)
            {
                CareerLevel level = Career.Levels[ladder.Selected];
                Look.Fitted(surface, $"{level.Name}: {MatchSetup.PlaceNames[(int)level.Place]}, {level.Difficulty}, first to {level.Points}", Left, y, 1160, 42, 30, Look.White);
                surface.Text($"Against {level.Rivals[0].FullName} ({level.Rivals[0].Overall}) and {level.Rivals[1].FullName} ({level.Rivals[1].Overall})", Left, y + 44, 1160, 36, 25, false, Align.Left, Look.Soft);
                surface.Text((level.Number <= Career.Beaten ? "Won: " : "Win: ") + string.Join(", ", Career.Rewards(level)), Left, y + 82, 1160, 36, 25, true, Align.Left, Look.Sun);
                if (Career.Open(level)) Help(surface, Left, y + 126, "to play", "to go back");
                else surface.Text($"Beat level {level.Number - 1} to open this one.", Left, y + 126, 700, 34, 24, false, Align.Left, Look.Soft);
                return;
            }
            int at = ladder.Selected - Career.Levels.Length;
            surface.Text(at == 0 ? "Spend points and change how they look." : at == 1 ? $"{Partner.FullName}, {Partner.Overall} overall. {Partner.BestAt}." : "Back to the main menu.", Left, y, 1160, 42, 28, false, Align.Left, Look.White);
            Help(surface, Left, y + 48, at == 1 ? "for the next one" : "to choose", "to go back");
        }

        void DrawRewards(ISurface surface)
        {
            if (won == null) return;
            const float left = 620, top = 700;
            var lines = Career.Rewards(won).ToList();
            surface.Box(left, top, 1170, 272, 26, Look.Panel);
            surface.Box(left, top, 12, 272, 6, Look.Sun);
            surface.Text(Career.Finished ? "You beat the whole career" : "Unlocked", left + 44, top + 20, 700, 50, 34, true, Align.Left, Look.Sun);
            for (int i = 0; i < lines.Count; i++) surface.Text(lines[i], left + 44, top + 76 + i * 48, 1080, 46, 32, true, Align.Left, Look.White);
            string note = won.Limit > 0 ? $"{Career.Player.PointsLeft} new points are waiting to be spent." : "Wear it from Outfit in the player builder.";
            surface.Text(note, left + 44, top + 222, 1080, 36, 25, false, Align.Left, Look.Soft);
        }
    }
}
