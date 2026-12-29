using System;
using System.Collections.Generic;
using System.Linq;
using Volleyball.Core;

namespace Volleyball.Screens
{
    public enum MenuPage { Title, Play, Controllers, Options, Career, CareerStart, Join, Pick, Settings, MyPlayers, Builder, Phone, Controls, Sound, Result }

    /// <summary>
    /// Every menu outside a match: the title, the career, joining, choosing players, match settings, building players, connecting a phone, sound and the result.
    /// It holds no Unity code. The game passes in presses, and reads what was chosen from the events.
    /// </summary>
    public partial class GameMenu : IScreen
    {
        static readonly int[] PointChoices = { 5, 7, 11, 15, 21 };

        public readonly MatchSetup Setup = new MatchSetup();
        public MenuPage Page { get; private set; } = MenuPage.Title;
        /// <summary>The controller each person joined with, in order.</summary>
        public readonly List<(int id, string name)> People = new List<(int, string)>();
        /// <summary>The player to show in 3D, or nothing.</summary>
        public PlayerCard Shown =>
            Page == MenuPage.Pick ? Roster.Players[cursor]
            : Page == MenuPage.MyPlayers && mine.Selected < Roster.Custom.Count ? Roster.Find(Roster.Custom[mine.Selected].Id)
            : Page == MenuPage.Builder ? Builder.Player.ToCard() : null;
        /// <summary>The team that is choosing, so the 3D player wears the right colours.</summary>
        public int ShownTeam => Page == MenuPage.Pick ? Math.Min(picked, 3) / 2 : 0;
        public readonly BuilderScreen Builder = new BuilderScreen();

        public event Action<MatchSetup> Started;
        public event Action PhoneOpened, WindowChanged, Quit;
        /// <summary>Called when a built player should be written to disk, or removed from it.</summary>
        public event Action<CustomPlayer> Saved, Removed;
        /// <summary>Called when the career should be written to disk.</summary>
        public event Action CareerChanged;

        // Filled in by the game.
        public string PhoneAddress;
        public string PhoneProblem;
        public int PhonesConnected;
        public bool FullScreen = true;

        public readonly SoundLevels Sound = new SoundLevels();
        readonly SoundPanel sound;
        readonly ButtonColumn result = new ButtonColumn(130, 700, 430, 80, 16, "Play again", "Choose players", "Main menu");
        readonly ButtonColumn mine = new ButtonColumn(110, 280, 480, 78, 14);
        ButtonColumn names;
        readonly int[] picks = new int[4];
        int cursor, picked, row;
        readonly Random random = new Random();
        Device device;
        QrCode code;
        string codeText;
        // The match that just ended.
        int[] score = { 0, 0 };
        int winner;
        MatchStats stats;

        const float SettingsX = 610, SettingsY = 340, SettingsWidth = 700, SettingsRow = 92;

        public GameMenu()
        {
            sound = new SoundPanel(Sound, 130, 360, 620);
            ListPlayers();
            Builder.Career = Career;
            MakeTiles();
            Builder.Done += FinishBuilding;
            Builder.Dropped += LeaveBuilder;
            Builder.Deleted += DeleteBuilt;
        }

        /// <summary>Call after the roster changes. A long list gets smaller buttons.</summary>
        public void ListPlayers()
        {
            float pitch = Math.Min(92, 600f / Roster.Players.Length), gap = pitch * 0.15f;
            names = new ButtonColumn(110, 250, 400, pitch - gap, gap, Roster.Players.Select(p => p.FullName).ToArray());
            var labels = Roster.Custom.Select(p => $"{p.Overall}  {p.FullName}").ToList();
            if (labels.Count < Roster.MostCustom) labels.Add("Build a new player");
            mine.Labels = labels.ToArray();
            mine.Selected = Math.Min(mine.Selected, labels.Count - 1);
        }

        /// <summary>Set before drawing, so help text names the right buttons.</summary>
        public Device Device
        {
            get => device;
            set => device = Builder.Device = value;
        }

        public void OpenTitle()
        {
            Page = MenuPage.Title;
            People.Clear();
        }

        public void OpenResult(Match match, MatchStats played)
        {
            Judge(match);
            score = (int[])match.Score.Clone();
            winner = match.Winner;
            stats = played;
            result.Selected = 0;
            Page = MenuPage.Result;
        }

        public void Move(int step)
        {
            switch (Page)
            {
                case MenuPage.Title:
                case MenuPage.Play:
                case MenuPage.Controllers:
                case MenuPage.Options:
                case MenuPage.Career: Grid.Move(0, step); break;
                case MenuPage.CareerStart: starters.Move(step); break;
                case MenuPage.Result: result.Move(step); break;
                case MenuPage.Settings: row = (row + step + RowCount) % RowCount; break;
                case MenuPage.Pick: MoveCursor(step); break;
                case MenuPage.MyPlayers: mine.Move(step); break;
                case MenuPage.Builder: Builder.Move(step); break;
                case MenuPage.Sound: sound.Move(step); break;
            }
        }

        public void Side(int step)
        {
            if (Grid != null) Grid.Move(step, 0);
            else if (Page == MenuPage.Pick) MoveCursor(step);
            else if (Page == MenuPage.Controls) Device = ControlsPanel.Next(Device, step);
            else if (Page == MenuPage.Settings) Change(step);
            else if (Page == MenuPage.Builder) Builder.Side(step);
            else if (Page == MenuPage.Sound) sound.Side(step);
        }

        /// <param name="person">Which controller pressed the button. People join with their own controller.</param>
        /// <param name="mouse">True for a click, which acts on what the mouse is over.</param>
        public void Confirm(int person, string name, bool mouse = false)
        {
            switch (Page)
            {
                case MenuPage.Title:
                case MenuPage.Play:
                case MenuPage.Controllers:
                case MenuPage.Options:
                case MenuPage.Career: Choose(Grid.Current); break;
                case MenuPage.CareerStart: BeginCareer(); break;
                case MenuPage.Join: Join(person, name); break;
                case MenuPage.Pick: Pick(); break;
                case MenuPage.Settings:
                    if (row == RowCount - 1) Start();
                    else Change(1);
                    break;
                case MenuPage.Result:
                    ChooseResult(result.Labels[result.Selected]);
                    break;
                case MenuPage.MyPlayers:
                    if (mine.Selected < Roster.Custom.Count) Build(Roster.Custom[mine.Selected]);
                    else Build(BuilderScreen.Fresh(random), true);
                    break;
                case MenuPage.Builder: Builder.Confirm(mouse); break;
                case MenuPage.Sound: sound.Confirm(mouse); break;
                case MenuPage.Phone:
                case MenuPage.Controls: Page = MenuPage.Controllers; break;
            }
        }

        public void Back()
        {
            switch (Page)
            {
                case MenuPage.Join:
                    if (People.Count > 0) People.RemoveAt(People.Count - 1);
                    else Page = MenuPage.Play;
                    break;
                case MenuPage.Pick:
                    if (picked > 0) cursor = names.Selected = picks[--picked];
                    else if (Setup.Mode == GameMode.Solo) Page = MenuPage.Play;
                    else Page = MenuPage.Join;
                    break;
                case MenuPage.Settings:
                    Page = MenuPage.Pick;
                    cursor = names.Selected = picks[--picked];
                    break;
                case MenuPage.Builder: Builder.Back(); break;
                case MenuPage.Title: break;
                case MenuPage.Phone:
                case MenuPage.Controls: Page = MenuPage.Controllers; break;
                case MenuPage.Sound: Page = MenuPage.Options; break;
                case MenuPage.Result when played?.Level != null: OpenCareer(); break;
                default: OpenTitle(); break;
            }
        }

        /// <summary>Follows the mouse. Returns true if it's over something that can be clicked.</summary>
        public bool Point(float x, float y)
        {
            switch (Page)
            {
                case MenuPage.Title:
                case MenuPage.Play:
                case MenuPage.Controllers:
                case MenuPage.Options:
                case MenuPage.Career: return Grid.Point(x, y);
                case MenuPage.CareerStart: return starters.Point(x, y);
                case MenuPage.Result: return result.Point(x, y);
                case MenuPage.MyPlayers: return mine.Point(x, y);
                case MenuPage.Builder: return Builder.Point(x, y);
                case MenuPage.Sound: return sound.Point(x, y);
                case MenuPage.Pick:
                    int before = names.Selected;
                    if (!names.Point(x, y)) return false;
                    if (Taken(names.Selected))
                    {
                        names.Selected = before;
                        return false;
                    }
                    cursor = names.Selected;
                    return true;
                case MenuPage.Settings:
                    int over = (int)Math.Floor((y - SettingsY) / SettingsRow);
                    if (x < SettingsX || x > SettingsX + SettingsWidth || over < 0 || over >= RowCount) return false;
                    row = over;
                    return true;
                case MenuPage.Controls:
                    Device? tab = ControlsPanel.TabAt(x, y);
                    if (tab.HasValue) Device = tab.Value;
                    return false;
                default: return false;
            }
        }

        public void PlaySolo()
        {
            Setup.Mode = GameMode.Solo;
            People.Clear();
            OpenPick();
        }

        // ---------------------------------------------------------------- built players

        /// <summary>Opens the builder.</summary>
        /// <param name="made">True for a new player, who is only kept if they're saved.</param>
        public void Build(CustomPlayer player, bool made = false)
        {
            Page = MenuPage.Builder;
            Builder.Open(player, made);
        }

        /// <summary>Back without saving. The builder has put the player back to how they were.</summary>
        void LeaveBuilder()
        {
            if (Builder.Player != Career.Player)
            {
                Page = MenuPage.MyPlayers;
                return;
            }
            // A career starts when its player is saved.
            if (Builder.New) ForgetCareer();
            OpenCareer();
        }

        void ForgetCareer()
        {
            Career.Reset();
            Roster.Career = null;
            Renew();
        }

        /// <summary>Lists everyone again after somebody was added, changed or removed.</summary>
        void Renew()
        {
            string[] before = Setup.Picks.Select(i => Roster.Players[i].Id).ToArray();
            Roster.Refresh();
            // Places in the list can move. Anyone who had picked a player that's gone gets somebody free.
            for (int i = 0; i < before.Length; i++) Setup.Picks[i] = Array.FindIndex(Roster.Players, p => p.Id == before[i]);
            for (int i = 0; i < before.Length; i++)
                if (Setup.Picks[i] < 0) Setup.Picks[i] = Enumerable.Range(0, Roster.Players.Length).First(p => !Setup.Picks.Contains(p));
            ListPlayers();
        }

        void FinishBuilding()
        {
            CustomPlayer player = Builder.Player;
            if (player == Career.Player)
            {
                Renew();
                CareerChanged?.Invoke();
                OpenCareer();
                return;
            }
            if (!Roster.Custom.Contains(player)) Roster.Custom.Add(player);
            Renew();
            mine.Selected = Roster.Custom.IndexOf(player);
            Page = MenuPage.MyPlayers;
            Saved?.Invoke(player);
        }

        void DeleteBuilt()
        {
            bool career = Builder.Player == Career.Player, saved = Roster.Custom.Remove(Builder.Player);
            if (career)
            {
                Career.Reset();
                Roster.Career = null;
            }
            Renew();
            if (career)
            {
                CareerChanged?.Invoke();
                OpenTitle();
                return;
            }
            Page = MenuPage.MyPlayers;
            if (saved) Removed?.Invoke(Builder.Player);
        }

        void Join(int person, string name)
        {
            if (People.Count == 2) OpenPick();
            else if (People.All(p => p.id != person)) People.Add((person, name));
        }

        /// <summary>Call when a controller is unplugged or a phone leaves.</summary>
        public void Drop(int person) => People.RemoveAll(p => p.id == person && Page == MenuPage.Join);

        void OpenPick()
        {
            Page = MenuPage.Pick;
            picked = 0;
            cursor = names.Selected = Setup.Picks[0];
        }

        bool Taken(int player) => Array.IndexOf(picks, player, 0, picked) >= 0;

        void MoveCursor(int step)
        {
            do cursor = (cursor + step + Roster.Players.Length) % Roster.Players.Length;
            while (Taken(cursor));
            names.Selected = cursor;
        }

        void Pick()
        {
            if (Taken(cursor)) return;
            picks[picked++] = cursor;
            if (picked == 4)
            {
                picks.CopyTo(Setup.Picks, 0);
                Page = MenuPage.Settings;
                row = RowCount - 1;
                return;
            }
            // Start on last time's choice, so pressing confirm four times plays the same teams again.
            cursor = Setup.Picks[picked];
            if (Taken(cursor)) MoveCursor(1);
            names.Selected = cursor;
        }

        bool HasComputer => Setup.Mode != GameMode.Versus;
        int RowCount => HasComputer ? 4 : 3;

        void Change(int step)
        {
            if (row == 0)
            {
                int count = MatchSetup.PlaceNames.Length;
                Setup.Place = (Place)(((int)Setup.Place + step + count) % count);
            }
            else if (row == 1)
            {
                int at = Array.IndexOf(PointChoices, Setup.Points);
                Setup.Points = PointChoices[(at + step + PointChoices.Length) % PointChoices.Length];
            }
            else if (row == 2 && HasComputer)
            {
                Setup.Difficulty = (Difficulty)(((int)Setup.Difficulty + step + 4) % 4);
            }
        }

        void Start() => Play(Setup);

        // ---------------------------------------------------------------- drawing

        public void Draw(ISurface surface)
        {
            switch (Page)
            {
                case MenuPage.Title:
                case MenuPage.Play:
                case MenuPage.Controllers:
                case MenuPage.Options: DrawTiles(surface); break;
                case MenuPage.Career: DrawCareer(surface); break;
                case MenuPage.CareerStart: DrawStart(surface); break;
                case MenuPage.Join: DrawJoin(surface); break;
                case MenuPage.Pick: DrawPick(surface); break;
                case MenuPage.Settings: DrawSettings(surface); break;
                case MenuPage.MyPlayers: DrawMine(surface); break;
                case MenuPage.Builder: Builder.Draw(surface); break;
                case MenuPage.Phone: DrawPhone(surface); break;
                case MenuPage.Controls:
                    Look.Cover(surface, Look.Backdrop);
                    Look.Title(surface, "Controls", null, 130, 196);
                    surface.Text("Left or right changes", 130, 330, 480, 36, 26, false, Align.Left, Look.Soft);
                    surface.Text("the controller.", 130, 366, 480, 36, 26, false, Align.Left, Look.Soft);
                    Help(surface, 130, 430, null, "to go back");
                    ControlsPanel.Draw(surface, Device);
                    break;
                case MenuPage.Sound:
                    surface.Box(-2000, -2000, 2880, 5080, 0, new Tint(0x07182B, 0.72f));
                    Look.Title(surface, "Sound", "Left and right change how loud it is.", 130, 130);
                    sound.Draw(surface);
                    Help(surface, 130, sound.Bottom + 6, null, "to go back");
                    break;
                case MenuPage.Result: DrawResult(surface); break;
            }
        }

        void Help(ISurface surface, float x, float y, string confirm, string back, bool turn = false)
        {
            string text = confirm == null ? "" : $"{Look.ConfirmName(Device)} {confirm}";
            if (back != null) text += (text == "" ? "" : ", ") + $"{Look.BackName(Device)} {back}";
            if (turn && Device != Device.Phone) text += $", {Look.TurnName(Device)} to turn";
            surface.Text(text, x, y, 700, 34, 24, false, Align.Left, Look.Soft);
        }

        void DrawJoin(ISurface surface)
        {
            Look.Cover(surface, Look.Backdrop);
            bool versus = Setup.Mode == GameMode.Versus;
            Look.Title(surface, versus ? "Play against a friend" : "Team up with a friend",
                "Each person presses " + Look.ConfirmName(Device) + " on their own controller, keyboard or phone.", 130, 150);
            for (int i = 0; i < 2; i++)
            {
                float x = 130 + i * 580;
                bool joined = i < People.Count;
                Tint team = versus && i == 1 ? Look.Away : Look.Home;
                surface.Box(x, 380, 540, 300, 26, Look.Panel);
                surface.Box(x, 380, 540, 12, 6, team);
                surface.Text($"Player {i + 1}", x + 40, 420, 460, 60, 42, true, Align.Left, Look.White);
                surface.Text(joined ? People[i].name : "Waiting to join", x + 40, 500, 460, 44, 30, false, Align.Left, joined ? Look.Sun : Look.Soft);
                surface.Text(versus ? (i == 0 ? "Blue team, near side" : "Red team, far side") : "Blue team", x + 40, 560, 460, 40, 26, false, Align.Left, Look.Soft);
            }
            if (People.Count == 2) Help(surface, 130, 730, "to choose players", "to change");
            else Help(surface, 130, 730, null, "to go back");
        }

        void DrawPick(ISurface surface)
        {
            PlayerCard card = Roster.Players[cursor];
            int slot = Math.Min(picked, 3);
            string who = Setup.Mode == GameMode.Versus
                ? $"Player {slot / 2 + 1}, choose your {(slot % 2 == 0 ? "first" : "second")} player"
                : slot >= 2 ? $"Choose the computer's {(slot % 2 == 0 ? "first" : "second")} player"
                : Setup.Mode == GameMode.Together ? $"Player {slot + 1}, choose who you are"
                : $"Choose your {(slot == 0 ? "first" : "second")} player";
            surface.Box(-2000, -2000, 2700, 5080, 0, new Tint(0x07182B, 0.72f));
            surface.Text(who, 110, 130, 600, 60, 32, true, Align.Left, Look.White);
            surface.Box(110, 110, 64, 8, 4, slot < 2 ? Look.Home : Look.Away);
            names.Draw(surface);
            for (int i = 0; i < Roster.Players.Length; i++)
                if (Taken(i)) names.Dim(surface, i);
            Help(surface, 110, names.Bottom + 6, "to choose", "to go back", true);

            // The four places
            for (int i = 0; i < 4; i++)
            {
                float x = 110 + i * 285 + (i > 1 ? 30 : 0);
                surface.Box(x, 900, 265, 90, 16, i == slot ? Look.Sun : new Tint(0x0E2740, 0.92f));
                surface.Box(x, 900, 10, 90, 5, i < 2 ? Look.Home : Look.Away);
                string name = i < picked ? Roster.Players[picks[i]].ShortName : i == slot ? card.ShortName : "";
                Look.Fitted(surface, name, x + 30, 900, 220, 90, 30, i == slot ? Look.Dark : Look.White);
            }

            DrawRatings(surface, card);
        }

        void DrawMine(ISurface surface)
        {
            surface.Box(-2000, -2000, 2700, 5080, 0, new Tint(0x07182B, 0.84f));
            surface.Box(110, 110, 64, 8, 4, Look.Sun);
            surface.Text("My players", 110, 126, 560, 70, 52, true, Align.Left, Look.White);
            surface.Text(Roster.Custom.Count == 0 ? "Build a player to use in any match." : "Choose one to change them.", 110, 200, 560, 40, 26, false, Align.Left, Look.Soft);
            mine.Draw(surface);
            Help(surface, 110, mine.Bottom + 6, "to choose", "to go back", Shown != null);
            if (Shown != null) DrawRatings(surface, Shown);
        }

        static void DrawRatings(ISurface surface, PlayerCard card)
        {
            const float left = 1290, width = 520;
            surface.Box(left, 110, width, 760, 26, Look.Panel);
            Look.Fitted(surface, card.FullName, left + 36, 134, width - 180, 56, 38, Look.White);
            surface.Text(card.Role, left + 36, 188, width - 150, 38, 26, false, Align.Left, Look.Sun);
            surface.Text(card.Overall.ToString(), left + width - 136, 134, 100, 80, 60, true, Align.Right, Look.White);
            surface.Text($"{card.Stats.HeightMeters:0.00} m tall. {card.BestAt}.", left + 36, 236, width - 60, 36, 23, false, Align.Left, Look.Soft);
            (string, int)[] ratings =
            {
                ("Speed", card.Stats.Speed), ("Jump", card.Stats.Jump), ("Hit power", card.Stats.Power), ("Hit accuracy", card.Stats.Accuracy),
                ("Passing", card.Stats.Passing), ("Setting", card.Stats.Setting), ("Defense", card.Stats.Defense), ("Blocking", card.Stats.Blocking)
            };
            for (int i = 0; i < ratings.Length; i++)
            {
                (string label, int value) = ratings[i];
                float y = 296 + i * 68;
                surface.Text(label, left + 36, y, 250, 36, 25, false, Align.Left, Look.White);
                surface.Text(value.ToString(), left + width - 136, y, 100, 36, 27, true, Align.Right, Look.White);
                surface.Box(left + 36, y + 40, width - 72, 10, 5, Look.Idle);
                surface.Box(left + 36, y + 40, (width - 72) * value / 99f, 10, 5, Look.Rated(value));
            }
        }

        void DrawSettings(ISurface surface)
        {
            // The court that is chosen shows behind this page.
            surface.Box(SettingsX - 70, -2000, SettingsWidth + 140, 5080, 0, new Tint(0x07182B, 0.90f));
            Look.Title(surface, "Match settings", $"{Setup.Card(0).ShortName} and {Setup.Card(1).ShortName} against {Setup.Card(2).ShortName} and {Setup.Card(3).ShortName}", SettingsX, 150);
            for (int i = 0; i < RowCount; i++)
            {
                float y = SettingsY + i * SettingsRow;
                bool selected = i == row;
                if (i == RowCount - 1)
                {
                    Look.Button(surface, "Start match", SettingsX, y, SettingsWidth, 78, selected);
                    continue;
                }
                surface.Box(SettingsX, y, SettingsWidth, 78, 14, selected ? Look.Sun : Look.Idle);
                Tint ink = selected ? Look.Dark : Look.White;
                string label = i == 0 ? "Court" : i == 1 ? "Points to win" : "Computer";
                string value = i == 0 ? MatchSetup.PlaceNames[(int)Setup.Place] : i == 1 ? Setup.Points.ToString() : Setup.Difficulty.ToString();
                surface.Text(label, SettingsX + 28, y, 250, 78, 32, true, Align.Left, ink);
                surface.Text("<  " + value + "  >", SettingsX + 270, y, SettingsWidth - 298, 78, 32, true, Align.Right, ink);
            }
            float below = SettingsY + RowCount * SettingsRow + 14;
            surface.Text("A team has to lead by two points to win.", SettingsX, below, SettingsWidth, 34, 24, false, Align.Left, Look.Soft);
            Help(surface, SettingsX, below + 40, "to choose", "to go back");
        }

        void DrawPhone(ISurface surface)
        {
            Look.Cover(surface, Look.Backdrop);
            Look.Title(surface, "Use an iPhone as a controller", "Your phone and this computer need to be on the same Wi-Fi.", 130, 150);
            string[] steps = PhoneAddress == null
                ? new[] { PhoneProblem ?? "Getting ready..." }
                : new[]
                {
                    "1. Open the Camera on your iPhone.",
                    "2. Point it at the code and tap the link.",
                    "3. Turn the phone sideways.",
                    "If Windows asks about the network, choose Allow.",
                };
            for (int i = 0; i < steps.Length; i++)
                surface.Text(steps[i], 130, 390 + i * 62, 900, 50, 32, false, Align.Left, Look.White);
            string state = PhonesConnected == 0 ? "No phone connected yet" : PhonesConnected == 1 ? "1 phone connected" : PhonesConnected + " phones connected";
            surface.Box(130, 670, 560, 78, 14, PhonesConnected > 0 ? new Tint(0x1E8E55) : Look.Idle);
            surface.Text(state, 158, 670, 500, 78, 30, true, Align.Left, Look.White);
            Help(surface, 130, 780, null, "to go back");

            if (PhoneAddress == null) return;
            if (codeText != PhoneAddress) (code, codeText) = (new QrCode(PhoneAddress), PhoneAddress);
            const float size = 560, left = 1180, top = 330;
            surface.Box(left, top, size, size, 24, Look.White);
            float dot = (size - 80) / code.Size;
            for (int y = 0; y < code.Size; y++)
                for (int x = 0; x < code.Size; x++)
                {
                    int run = x;
                    while (run < code.Size && code[run, y]) run++;
                    if (run == x) continue;
                    surface.Box(left + 40 + x * dot, top + 40 + y * dot, (run - x) * dot + 0.4f, dot + 0.4f, 0, new Tint(0x000000));
                    x = run;
                }
            surface.Text("Or type " + PhoneAddress.Replace("http://", ""), left - 60, top + size + 14, size + 120, 40, 24, false, Align.Center, Look.Soft);
        }

        void DrawResult(ISurface surface)
        {
            Look.Cover(surface, Look.Backdrop);
            string headline = played.Level != null ? (winner == 0 ? $"Level {played.Level.Number} beaten" : "Not this time") : played.Mode == GameMode.Versus ? (winner == 0 ? "Blue team wins" : "Red team wins") : winner == 0 ? "You win" : "The computer wins";
            Look.Title(surface, headline, $"{score[0]} to {score[1]}", 130, 150);
            if (stats == null) return;
            const float left = 130, top = 360;
            string[] heads = { "Hits", "Aces", "Blocks", "Digs", "Perfect" };
            surface.Box(left, top - 10, 1660, 300, 26, Look.Panel);
            for (int c = 0; c < heads.Length; c++)
                surface.Text(heads[c], left + 640 + c * 195, top, 180, 50, 24, true, Align.Center, Look.Sun);
            int best = stats.Best(winner < 0 ? 0 : winner);
            for (int i = 0; i < 4; i++)
            {
                PlayerLine line = stats.Players[i];
                float y = top + 52 + i * 57;
                surface.Box(left + 30, y + 12, 8, 34, 4, i < 2 ? Look.Home : Look.Away);
                Look.Fitted(surface, played.Card(i).FullName, left + 56, y, 330, 57, 29, Look.White);
                if (i == best) surface.Text("Best player", left + 400, y, 230, 57, 24, true, Align.Left, Look.Sun);
                int[] values = { line.Kills, line.Aces, line.Blocks, line.Digs, line.Perfects };
                for (int c = 0; c < values.Length; c++)
                    surface.Text(values[c].ToString(), left + 640 + c * 195, y, 180, 57, 29, false, Align.Center, Look.White);
            }
            result.Draw(surface);
            DrawRewards(surface);
        }
    }
}
