using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Volleyball.Core;
using Volleyball.Screens;

/// <summary>Plays many matches with people and computers in every mix and looks for anything that shouldn't happen.</summary>
static class HuntTests
{
    enum Hands { Sharp, Sloppy, Masher, Idle }

    /// <summary>One made-up person on a controller.</summary>
    class Fan
    {
        readonly Hands hands;
        readonly Random random;
        int touch = -1;
        float error;
        Vector2 aim;
        PadState last;
        int hold;

        public Fan(Hands hands, int seed) { this.hands = hands; random = new Random(seed); }

        public PadState Press(Match match, HumanTeam me)
        {
            var pad = new PadState();
            Player who = me.Active;
            if (hands == Hands.Idle)
            {
                // Only serves, because nobody else can.
                pad.AttackHeld = match.Phase == Phase.Serving && match.ServeMeter < 0.8f;
                return pad;
            }
            if (hands == Hands.Masher)
            {
                if (--hold > 0) { last.PassPressed = last.DivePressed = last.SwitchPressed = last.ModePressed = false; last.NextServe = 0; return last; }
                hold = random.Next(1, 50);
                double Roll() => random.NextDouble();
                double a = Roll() * Math.PI * 2;
                return last = new PadState
                {
                    Stick = Roll() < 0.3 ? Vector2.Zero : new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * (float)Roll() * 1.4f,
                    PassPressed = Roll() < 0.3, AttackHeld = Roll() < 0.5, Soft = Roll() < 0.3, DivePressed = Roll() < 0.1, Quick = Roll() < 0.3,
                    SwitchPressed = Roll() < 0.1, ModePressed = Roll() < 0.02, NextServe = random.Next(-1, 2)
                };
            }
            if (touch != match.TouchCount)
            {
                touch = match.TouchCount;
                error = (float)(random.NextDouble() * 2 - 1) * (hands == Hands.Sharp ? 0.03f : 0.2f);
                aim = new Vector2((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1);
            }
            if (match.Phase == Phase.Serving && match.Server == who)
            {
                if (who.Pose == Pose.ServeReady && random.NextDouble() < 0.01) pad.NextServe = 1;
                pad.AttackHeld = match.ServeMeter < Match.ServeSweetSpot + error * 0.5f;
                pad.Stick = aim;
            }
            else if (match.CanTouch(who) && match.BallComingTo(who.Team))
            {
                if (match.Touches[who.Team] == 2) { float t = match.TimeToAttack(who); pad.AttackHeld = t < 0.9f && t > -error; pad.Soft = aim.Y > 0.6f; if (t < 0.9f) pad.Stick = aim; }
                else { float t = match.TimeToPass(who); pad.PassPressed = t <= -error && t > -error - 0.02f; pad.Quick = aim.Y > 0.4f; }
            }
            else if (match.Phase == Phase.Rally && Math.Abs(who.Position.Z) < 1.4f)
                foreach (Player p in match.Players)
                    if (p.Team != who.Team && p.IsLoadingAttack && match.TimeToAttack(p) < 0.2f) pad.AttackHeld = true;
            return pad;
        }
    }

    enum Kind { Solo, OnePlayer, Career, Together, Versus, Computers }

    public static void Run(Action<bool, string> check, int each = 6)
    {
        var problems = new SortedDictionary<string, (int n, string first)>();
        void Problem(string what, string where)
        {
            lock (problems) problems[what] = problems.TryGetValue(what, out var p) ? (p.n + 1, p.first) : (1, where);
        }
        var jobs = (from kind in Enum.GetValues<Kind>() from hands in Enum.GetValues<Hands>() from seed in Enumerable.Range(0, each) select (kind, hands, seed)).ToArray();
        int points = 0, matches = 0;
        double ballSeen = 0, meSeen = 0, looked = 0;
        jobs.AsParallel().ForAll(j =>
        {
            string where = $"{j.kind} {j.hands} {j.seed}";
            try
            {
                var r = Play(j.kind, j.hands, j.seed, what => Problem(what, where));
                lock (problems) { points += r.points; matches++; ballSeen += r.ball; meSeen += r.me; looked += r.looked; }
            }
            catch (Exception e) { Problem(e.GetType().Name + " " + e.Message + " " + e.StackTrace.Split('\n')[0].Trim(), where); }
        });
        foreach (var p in problems) Console.WriteLine($"   {p.Value.n} x {p.Key} (first in {p.Value.first})");
        Console.WriteLine($"   ball on the screen {ballSeen / looked:P1} of the time, the person's player {meSeen / looked:P1}");
        check(problems.Count == 0, $"{matches} whole matches in every mode, {points} points, with good, sloppy, silly and no button presses, and nothing goes wrong");
    }

    static (int points, double ball, double me, double looked) Play(Kind kind, Hands hands, int seed, Action<string> problem)
    {
        var random = new Random(seed * 31 + (int)kind * 7 + (int)hands);
        PlayerStats Any() => random.Next(2) == 0 ? Roster.Players[random.Next(6)].Stats : new PlayerStats
        {
            HeightMeters = 1.6f + 0.5f * (float)random.NextDouble(), Speed = random.Next(25, 100), Jump = random.Next(25, 100), Power = random.Next(25, 100), Accuracy = random.Next(25, 100),
            Passing = random.Next(25, 100), Setting = random.Next(25, 100), Defense = random.Next(25, 100), Blocking = random.Next(25, 100)
        };
        var match = new Match(new[] { Any(), Any(), Any(), Any() }, seed, new[] { 5, 11, 15 }[seed % 3]);
        var stats = new MatchStats(match);
        var people = new List<(HumanTeam team, Fan fan)>();
        void Person(int team, Player only = null) => people.Add((new HumanTeam(match, team, seed + people.Count * 9, only), new Fan(hands, seed * 13 + people.Count)));
        if (kind == Kind.Together) { Person(0, match.Players[0]); Person(0, match.Players[1]); }
        else if (kind == Kind.Versus) { Person(0); Person(1); }
        else if (kind != Kind.Computers) Person(0);
        if (kind == Kind.OnePlayer) people[0].team.OnePlayer = true;
        if (kind == Kind.Career) { people[0].team.OnePlayer = seed % 2 == 0; people[0].team.Own = match.Players[0]; }
        var computers = match.Players.Where(p => kind == Kind.Computers || kind != Kind.Versus && p.Team == 1).Select(p => new ComputerPlayer(match, p, seed + 20 + p.Id) { Skill = MatchSetup.SkillOf((Difficulty)(seed % 4)) }).ToArray();
        var bodies = match.Players.Select(p => new Skeleton(p.Stats.HeightMeters)).ToArray();
        var cameras = new[] { new MatchCamera { Angle = CameraAngle.Behind }, new MatchCamera { Angle = CameraAngle.Side } };
        int points = 0, ended = 0, touchesInRow = 0;
        Player lastWho = null;
        double ballSeen = 0, meSeen = 0, looked = 0;
        float phaseStart = 0;
        Phase phase = match.Phase;
        match.PointEnded += () => points++;
        match.MatchEnded += () => ended++;
        match.Touched += e =>
        {
            if (e.Touch == Touch.Serve) { lastWho = null; touchesInRow = 0; }
            if (e.Player == lastWho && e.Touch != Touch.Block && match.RallyTouches > 1) touchesInRow++;
            lastWho = e.Touch == Touch.Block ? null : e.Player;
            if (touchesInRow > 0) problem("someone touched the ball twice in a row");
            if (e.Touch != Touch.Serve && e.Touch != Touch.Block)
            {
                var to = new Vector2(e.Player.Position.X - match.Ball.Position.X, e.Player.Position.Z - match.Ball.Position.Z);
                if (to.Length() > 1.3f) problem("a touch from too far away");
                if (Court.TeamAt(match.Ball.Position.Z) != e.Player.Team && Math.Abs(match.Ball.Position.Z) > 0.5f) problem("a touch on the other side of the net");
            }
        };
        var inputs = new PlayerInput[4];
        var before = new Vector3[4];
        for (long tick = 0; match.Phase != Phase.MatchOver; tick++)
        {
            if (tick > 120 * 60 * 40) { problem($"a match that never ends, stuck in {match.Phase}"); break; }
            foreach (var (team, fan) in people)
            {
                PadState pad = fan.Press(match, team);
                Player active = team.Active;
                bool tossing = active.Pose == Pose.ServeLoad;
                team.Apply(pad, inputs);
                if (tossing && team.Active != active) problem("control left a player in the middle of a serve");
                if (team.Active.Team != active.Team) problem("control went to the other team");
                if (kind == Kind.Career && team.OnePlayer && team.Active != match.Players[0] && match.Phase != Phase.Serving) problem("a career as one player with the wrong player");
            }
            if (people.Count == 2 && kind == Kind.Together && people[0].team.Active == people[1].team.Active) problem("two people on one player");
            foreach (ComputerPlayer c in computers) inputs[c.Player.Id] = c.Think();
            for (int i = 0; i < 4; i++) before[i] = match.Players[i].Position;
            Phase was = match.Phase;
            match.Step(inputs);
            if (match.Phase != phase) { phase = match.Phase; phaseStart = match.Time; }
            float inPhase = match.Time - phaseStart;
            if (phase == Phase.Rally && inPhase > 240) { problem("a rally over four minutes"); phaseStart = match.Time; }
            if (phase == Phase.Serving && inPhase > 20 && hands != Hands.Masher) { problem("nobody serves"); break; }
            if (phase == Phase.Serving && inPhase > 60) { problem("mashing never serves"); break; }

            Vector3 ball = match.Ball.Position;
            if (!float.IsFinite(ball.X + ball.Y + ball.Z)) { problem("the ball is nowhere"); break; }
            if (ball.Y < 0.1f) problem("the ball is under the sand");
            if (match.Players.Any(p => !float.IsFinite(p.Position.X + p.Position.Y + p.Position.Z))) { problem("a player is nowhere"); break; }
            foreach (Player p in match.Players)
            {
                if (p.Position.Y < 0 || p.Position.Y > 1.4f) problem($"a player {(p.Position.Y < 0 ? "under the sand" : "too high up")}");
                if ((p.Team == 0) != (p.Position.Z < 0)) problem("a player on the other side");
                float moved = Vector3.Distance(p.Position, before[p.Id]);
                if (moved > 0.2f && !(match.Phase == Phase.Serving && was != Phase.Serving)) problem($"a player jumped {moved:0.0} m in one step during {match.Phase}");
            }
            if (match.Score[0] + match.Score[1] != points) problem("the score doesn't add up");
            if (tick % 2 != 0) continue;
            Mood mood = match.Phase == Phase.PointOver || match.Phase == Phase.MatchOver ? match.PointWinner == 0 ? Mood.Happy : Mood.Sad : Mood.Playing;
            foreach (Player p in match.Players)
            {
                bodies[p.Id].Update(p, ball, Match.TickSeconds * 2, mood);
                foreach (Vector3 joint in bodies[p.Id].Positions)
                    if (!float.IsFinite(joint.X + joint.Y + joint.Z) || Vector3.Distance(joint, p.Position) > 3.2f) { problem($"a body came apart in {p.Pose}"); break; }
            }
            foreach (MatchCamera camera in cameras)
            {
                camera.Update(match, Match.TickSeconds * 2);
                if (match.Phase != Phase.Rally) continue;
                looked++;
                if (Sees(camera, ball)) ballSeen++;
                if (people.Count == 0 || Sees(camera, people[0].team.Active.Position + Vector3.UnitY)) meSeen++;
            }
        }
        if (match.Phase == Phase.MatchOver)
        {
            int high = Math.Max(match.Score[0], match.Score[1]), low = Math.Min(match.Score[0], match.Score[1]);
            if (ended != 1) problem("the match ended more than once");
            if (high < match.PointsToWin || high - low < 2 || high > match.PointsToWin && high - low != 2) problem($"a match that ended {high} to {low}");
            if (match.Score[match.Winner] != high) problem("the wrong winner");
            if (stats.Players.Take(2).Sum(p => p.Points) > match.Score[0] || stats.Players.Skip(2).Sum(p => p.Points) > match.Score[1]) problem("more kills, aces and blocks than points");
        }
        return (points, ballSeen, meSeen, looked);
    }

    /// <summary>Presses everything at random in the menus, plays what gets started, and saves and loads along the way.</summary>
    public static void Menus(Action<bool, string> check, int walks = 40)
    {
        CustomPlayer[] kept = Roster.Custom.ToArray();
        CustomPlayer career = Roster.Career;
        var problems = new SortedDictionary<string, (int n, string first)>();
        int presses = 0, matches = 0, saves = 0;
        var pages = new HashSet<MenuPage>();
        for (int walk = 0; walk < walks; walk++)
        {
            Roster.Custom.Clear();
            Roster.Career = null;
            Roster.Refresh();
            var random = new Random(walk);
            var menu = new GameMenu();
            string careerFile = null;
            var files = new Dictionary<string, string>();
            string last = "";
            void Problem(string what) => problems[what] = problems.TryGetValue(what, out var p) ? (p.n + 1, p.first) : (1, $"walk {walk}, {last}");
            menu.Saved += p => { files[p.Id] = p.Save(); saves++; };
            menu.Removed += p => files.Remove(p.Id);
            menu.CareerChanged += () => careerFile = menu.Career.Save();
            menu.PhoneOpened += () => menu.PhoneAddress = "http://192.168.1.20:8080";
            menu.Started += setup =>
            {
                matches++;
                if (setup.Cards == null && (setup.Picks.Distinct().Count() != 4 || setup.Picks.Any(i => i < 0 || i >= Roster.Players.Length))) { Problem("a match with players who aren't there"); return; }
                var match = new Match(setup.Stats(), walk + matches, setup.Points);
                var stats = new MatchStats(match);
                // Sometimes the person is good, so the career moves on.
                float skill = random.Next(3) > 0 ? 1.2f : 0.2f;
                var ai = match.Players.Select(p => new ComputerPlayer(match, p, walk + p.Id) { Skill = p.Team == 0 ? skill : -1 }).ToArray();
                var inputs = new PlayerInput[4];
                while (match.Phase != Phase.MatchOver)
                {
                    for (int i = 0; i < 4; i++) inputs[i] = ai[i].Think();
                    match.Step(inputs);
                }
                menu.OpenResult(match, stats);
            };
            for (int step = 0; step < 1500; step++, presses++)
            {
                string picks = string.Join(",", menu.Setup.Picks.Select(i => Roster.Players[i].Id));
                int people = Roster.Players.Length;
                last = $"step {step} on {menu.Page}";
                try
                {
                    double d = random.NextDouble();
                    int way = random.Next(2) * 2 - 1;
                    if (menu.Page == MenuPage.Builder && menu.Builder.Typing)
                    {
                        if (d < 0.8) menu.Builder.Type((char)random.Next(1, 300)); else if (d < 0.9) menu.Builder.Erase(); else menu.Builder.StopTyping();
                    }
                    else if (d < 0.25) menu.Move(way);
                    else if (d < 0.5) menu.Side(way);
                    else if (d < 0.75) menu.Confirm(random.Next(3), "Controller");
                    else if (d < 0.80) menu.Back();
                    else if (menu.Point(random.Next(1920), random.Next(1080))) menu.Confirm(-1, "Mouse", true);
                    pages.Add(menu.Page);

                    // What the game reads every frame.
                    menu.Device = (Device)random.Next(4);
                    PlayerCard shown = menu.Shown;
                    if (shown?.Custom != null) PlayerPaint.Files(shown.Custom).ToArray();
                    if (step % 5 != 0) continue;
                    var recorder = new Recorder();
                    menu.Draw(recorder);
                    foreach (var a in recorder.Texts)
                    {
                        if (a.x < 0 || a.right > 1900 || a.bottom > 1079) Problem($"text off the screen on {menu.Page}: {a.text}");
                        foreach (var b in recorder.Texts)
                            if (!a.Equals(b) && Math.Abs(a.y - b.y) < 8 && a.x < b.x && a.right > b.x + 6 && !menu.Builder.Asking) Problem($"text over text on {menu.Page}: {a.text} / {b.text}");
                    }
                    if (people <= Roster.Players.Length && menu.Page != MenuPage.Settings && string.Join(",", menu.Setup.Picks.Select(i => Roster.Players[i].Id)) != picks) Problem($"the chosen players changed by themselves on {menu.Page}");
                }
                catch (Exception e) { Problem(e.GetType().Name + ": " + e.Message + e.StackTrace.Split('\n')[0]); break; }

                foreach (CustomPlayer p in Roster.Custom.Append(menu.Career.Player).Where(p => p != null))
                {
                    if (p.PointsLeft < 0) Problem("more points spent than there are");
                    if (Enum.GetValues<Rating>().Any(r => p[r] > p.Cap(r) || p[r] < CustomPlayer.Lowest)) Problem("a rating past its limit");
                }
                if (menu.Page == MenuPage.Builder) continue;
                if (Roster.Custom.Count > Roster.MostCustom) Problem("too many players");
                if (!files.Keys.OrderBy(k => k).SequenceEqual(Roster.Custom.Select(p => p.Id).OrderBy(k => k))) Problem("the files don't match the players");
                foreach (CustomPlayer p in Roster.Custom)
                    if (files.TryGetValue(p.Id, out string text) && (text != p.Save() || CustomPlayer.Load(text).Save() != text)) Problem($"a saved player comes back different: {p.FullName}");
                if (careerFile != null && menu.Page != MenuPage.CareerStart)
                {
                    var again = new Career();
                    again.Load(careerFile);
                    if ((again.Player == null) != (menu.Career.Player == null) || again.Beaten != menu.Career.Beaten || again.Player != null && again.Player.Save() != menu.Career.Player.Save()) Problem("the career comes back different");
                }
            }
        }
        foreach (var p in problems) Console.WriteLine($"   {p.Value.n} x {p.Key} (first in {p.Value.first})");
        check(problems.Count == 0, $"{presses} random presses on {pages.Count} menu pages, {matches} matches started and {saves} players saved, and nothing breaks");
        Roster.Custom.Clear();
        Roster.Custom.AddRange(kept);
        Roster.Career = career;
        Roster.Refresh();
    }

    /// <summary>Lists the moments when a hand changes speed too suddenly, over many matches.</summary>
    public static void Jerks(int matches, float most)
    {
        int found = 0, steps = 0;
        var lines = new System.Collections.Concurrent.ConcurrentBag<(float size, string text)>();
        Enumerable.Range(0, matches).AsParallel().ForAll(seed =>
        {
            var match = new Match(Enumerable.Range(0, 4).Select(i => Roster.Players[(i + seed) % 6].Stats).ToArray(), seed);
            var ai = match.Players.Select(p => new ComputerPlayer(match, p, p.Id + seed * 7) { Skill = 0.6f }).ToArray();
            var bodies = match.Players.Select(p => { PlayerModel m = ModelTests.Load(p.Stats.Name); return new Skeleton(p.Stats.HeightMeters, m.Rest) { Hips = m.Hips() }; }).ToArray();
            var last = new Vector3[4, 2, 2];
            var pose = new Pose[4];
            var old = new Pose[4];
            var since = new float[4];
            var inputs = new PlayerInput[4];
            for (int tick = 0; tick < 120 * 120; tick++)
            {
                for (int i = 0; i < 4; i++) inputs[i] = ai[i].Think();
                Phase was = match.Phase;
                match.Step(inputs);
                foreach (Player p in match.Players)
                {
                    Mood mood = match.Phase == Phase.PointOver ? match.PointWinner == p.Team ? Mood.Happy : Mood.Sad : Mood.Playing;
                    bodies[p.Id].Update(p, match.Ball.Position, Match.TickSeconds, mood);
                    if (p.Pose != pose[p.Id]) (old[p.Id], pose[p.Id], since[p.Id]) = (pose[p.Id], p.Pose, match.Time);
                    for (int h = 0; h < 2; h++)
                    {
                        Vector3 hand = bodies[p.Id][h == 0 ? Bone.HandL : Bone.HandR] - p.Position, speed = (hand - last[p.Id, h, 0]) / Match.TickSeconds;
                        float jump = (speed - last[p.Id, h, 1]).Length();
                        (last[p.Id, h, 0], last[p.Id, h, 1]) = (hand, speed);
                        System.Threading.Interlocked.Increment(ref steps);
                        if (jump < most || match.Phase == Phase.Serving || was == Phase.Serving || tick < 3) continue;
                        System.Threading.Interlocked.Increment(ref found);
                        lines.Add((jump, $"{jump:0.0} seed {seed} t {match.Time:0.00} {p.Stats.Name} {(h == 0 ? "left" : "right")} {match.Phase} {p.Pose} after {old[p.Id]} for {match.Time - since[p.Id]:0.00} s, receive {p.Receive.Active} {p.Receive.Clock:0.00} over {p.Receive.Overhead} hold {p.Receive.HoldSeconds:0.00}, up {p.Position.Y:0.00}, runs {p.Velocity.Length():0.0}, last {match.LastTouch} {match.Time - match.LastTouchTime:0.00} s ago"));
                    }
                }
            }
        });
        Console.WriteLine($"{found} of {steps} steps over {most} m/s");
        foreach (var l in lines.OrderByDescending(l => l.size).Take(40)) Console.WriteLine("   " + l.text);
    }

    static bool Sees(MatchCamera camera, Vector3 spot)
    {
        Vector3 forward = Vector3.Normalize(camera.LookAt - camera.Position), right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, forward)), up = Vector3.Cross(forward, right), to = spot - camera.Position;
        float deep = Vector3.Dot(to, forward), tall = MathF.Tan(MatchCamera.FieldOfView * MathF.PI / 360);
        return deep > 0 && Math.Abs(Vector3.Dot(to, up)) < deep * tall && Math.Abs(Vector3.Dot(to, right)) < deep * tall * 16 / 9;
    }

    /// <summary>How close the hitter and the setter get between the set and the hit: average, and how often under 0.8 m.</summary>
    public static (double average, double close, double attacks) Room(int matches)
    {
        double total = 0; int n = 0, close = 0, hits = 0;
        for (int seed = 0; seed < matches; seed++)
        {
            var match = new Match(new[] { Roster.Find("Leo").Stats, Roster.Find("Maya").Stats, Roster.Find("Kai").Stats, Roster.Find("Marcus").Stats }, seed);
            var ai = match.Players.Select(p => new ComputerPlayer(match, p, p.Id + seed * 7) { Skill = 0.7f }).ToArray();
            float nearest = -1;
            match.Touched += e =>
            {
                if (e.Touch == Touch.Set) nearest = 99;
                else if (nearest > 0) { total += nearest; n++; if (nearest < 0.8f) close++; if (e.Touch == Touch.Spike) hits++; nearest = -1; }
            };
            var inputs = new PlayerInput[4];
            for (int tick = 0; tick < 120 * 120; tick++)
            {
                for (int i = 0; i < 4; i++) inputs[i] = ai[i].Think();
                match.Step(inputs);
                if (nearest < 0 || match.Phase != Phase.Rally) { if (match.Phase != Phase.Rally) nearest = -1; continue; }
                Player a = match.TeamPlayer(match.LastTouchTeam, 0), b = match.TeamPlayer(match.LastTouchTeam, 1);
                nearest = Math.Min(nearest, Vector2.Distance(new Vector2(a.Position.X, a.Position.Z), new Vector2(b.Position.X, b.Position.Z)));
            }
        }
        return (total / n, close / (double)n, hits / (double)n);
    }
}
