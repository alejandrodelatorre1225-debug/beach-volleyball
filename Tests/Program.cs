using System;
using System.Collections.Generic;
using System.Linq;
using Volleyball.Core;

// Plays computer-vs-computer matches and checks that the rules, timing and ratings behave.
static class Program
{
    static int failures;

    static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    static PlayerStats Rated(int all) => new PlayerStats
    {
        Speed = all, Jump = all, Power = all, Accuracy = all,
        Passing = all, Setting = all, Defense = all, Blocking = all
    };

    class Result
    {
        public int[] Points = new int[2];
        public List<int> Rallies = new List<int>();
        public Dictionary<Touch, int> Touches = new Dictionary<Touch, int>();
        public Dictionary<string, int> Endings = new Dictionary<string, int>();
        public Dictionary<string, int> Used = new Dictionary<string, int>(), Won = new Dictionary<string, int>(), Blocked = new Dictionary<string, int>();
        public bool Broken;
        public double Seconds;
        /// <summary>Share of rally time that teammates stand inside each other, and the closest they get.</summary>
        public double Overlap, Closest = 99;
        /// <summary>How often both teammates were diving at once.</summary>
        public int TwoDives, OverDiver;
        public double Average => Rallies.Average();
    }

    static Result Play(PlayerStats[] stats, float[] skill, int points, int seed)
    {
        var match = new Match(stats, seed);
        var ai = match.Players.Select(p => new ComputerPlayer(match, p, seed * 31 + p.Id) { Skill = skill[p.Team] }).ToArray();
        var result = new Result();
        Player lastPlayer = null;
        Touch lastTouch = Touch.Serve;
        int run = 0, lastTeam = -1;
        string lastHit = null, lastSet = null; int hitTeam = -1;
        void Add(Dictionary<string, int> d, string k) => d[k] = d.GetValueOrDefault(k) + 1;
        match.Touched += e =>
        {
            Add(result.Used, e.Move);
            if (e.Touch == Touch.Block && lastHit != null) { Add(result.Blocked, lastHit); if (lastSet != null) Add(result.Blocked, lastSet); }
            if (e.Touch == Touch.Set) lastSet = e.Move;
            else if (e.Touch == Touch.Spike || e.Touch == Touch.SoftShot) { lastHit = e.Move; hitTeam = e.Player.Team; }
            else { lastHit = null; lastSet = null; }
            result.Touches[e.Touch] = result.Touches.GetValueOrDefault(e.Touch) + 1;
            if (e.Touch != Touch.Serve)
            {
                if (e.Player == lastPlayer && lastTouch != Touch.Block) result.Broken = true;
                run = e.Player.Team == lastTeam ? run + 1 : 1;
                if (run > 3) { result.Broken = true; }
            }
            else run = 3;
            lastPlayer = e.Player; lastTouch = e.Touch; lastTeam = e.Player.Team;
        };
        match.PointEnded += () =>
        {
            result.Rallies.Add(match.RallyTouches);
            if (lastHit != null && match.PointWinner == hitTeam) { Add(result.Won, lastHit); if (lastSet != null) Add(result.Won, lastSet); }
            lastHit = lastSet = null;
            result.Points[match.PointWinner]++;
            string how = match.LastTouch + (match.PointWinner == match.LastTouchTeam ? " won" : " lost") + " " + match.PointReason;
            result.Endings[how] = result.Endings.GetValueOrDefault(how) + 1;
            lastPlayer = null; lastTeam = -1; run = 0;
        };
        var inputs = new PlayerInput[4];
        long ticks = 0, rally = 0, inside = 0;
        while (result.Rallies.Count < points && ticks < points * 120L * 90)
        {
            for (int i = 0; i < 4; i++) inputs[i] = ai[i].Think();
            match.Step(inputs);
            ticks++;
            if (match.Phase == Phase.Rally)
                for (int team = 0; team < 2; team++)
                {
                    Player one = match.TeamPlayer(team, 0), two = match.TeamPlayer(team, 1);
                    double apart = Player.Between(one, two).Length();
                    if ((one.Lying || two.Lying) && apart < .5) result.OverDiver++;
                    rally++;
                    // A dive that starts beside a teammate is close for a moment. That has its own check.
                    if (!one.Lying && !two.Lying) result.Closest = Math.Min(result.Closest, apart);
                    if (apart < .6) inside++;
                    if (one.IsDiving && two.IsDiving) result.TwoDives++;
                }
            var b = match.Ball.Position;
            if (float.IsNaN(b.X + b.Y + b.Z) || Math.Abs(b.Z) > 60) result.Broken = true;
        }
        result.Overlap = inside / (double)rally;
        result.Seconds = ticks / 120.0 / points;
        if (result.Rallies.Count < points) result.Broken = true;
        return result;
    }

    static double WinRate(Action<PlayerStats> strong, Action<PlayerStats> weak)
    {
        var s = Enumerable.Range(0, 4).Select(_ => Rated(70)).ToArray();
        strong(s[0]); strong(s[1]); weak(s[2]); weak(s[3]);
        // Many matches instead of one endless one: chance evens out, and the match clock stays exact.
        return Enumerable.Range(1, 20).AsParallel().Average(seed => Play(s, new[] { .6f, .6f }, 1000, seed * 31).Points[0] / 1000.0);
    }

    // Presses buttons the way a person would, with the stick left alone, against the computer.
    static double PersonWinRate(float sloppiness, bool useButtons, int points, float cpuSkill = .3f, bool friend = false)
    {
        var match = new Match(Enumerable.Range(0, 4).Select(_ => Rated(75)).ToArray(), 5);
        var humans = friend ? new[] { new HumanTeam(match, 0, 6, match.Players[0]), new HumanTeam(match, 0, 15, match.Players[1]) } : new[] { new HumanTeam(match, 0, 6) };
        var cpu = new[] { 2, 3 }.Select(i => new ComputerPlayer(match, match.Players[i], 40 + i) { Skill = cpuSkill }).ToArray();
        var random = new Random(9);
        var inputs = new PlayerInput[4];
        int touch = -1, played = 0;
        float error = 0;
        var aim = System.Numerics.Vector2.Zero;
        match.PointEnded += () => played++;
        for (long tick = 0; played < points && tick < points * 120L * 90; tick++)
        {
            if (touch != match.TouchCount) { touch = match.TouchCount; error = (float)(random.NextDouble() * 2 - 1) * sloppiness; aim = new System.Numerics.Vector2(random.NextDouble() < .5 ? -.8f : .8f, .2f); }
            foreach (var human in humans)
            {
                var pad = new PadState();
                var me = human.Active;
                if (useButtons && match.Phase == Phase.Serving && match.Server == me)
                    pad.AttackHeld = match.ServeMeter < Match.ServeSweetSpot + error * .5f;
                else if (useButtons && match.CanTouch(me) && match.BallComingTo(0))
                {
                    if (match.Touches[0] == 2) { float t = match.TimeToAttack(me); pad.AttackHeld = t < .9f && t > -error; if (t < .9f) pad.Stick = aim; }
                    else { float t = match.TimeToPass(me); pad.PassPressed = t <= -error && t > -error - .02f; }
                }
                human.Apply(pad, inputs);
            }
            foreach (var c in cpu) inputs[c.Player.Id] = c.Think();
            match.Step(inputs);
        }
        return played < points ? double.NaN : match.Score[0] / (double)points;
    }

    // The person switches to the blocker on defense, then never touches the pass button.
    static (int passes, int wrongSwitches) StayAsBlocker(bool wholeMatch)
    {
        var match = new Match(Enumerable.Range(0, 4).Select(_ => Rated(75)).ToArray(), 21);
        var human = new HumanTeam(match, 0, 22);
        var cpu = new[] { 2, 3 }.Select(i => new ComputerPlayer(match, match.Players[i], 60 + i)).ToArray();
        var inputs = new PlayerInput[4];
        int passes = 0, wrong = 0, played = 0;
        Player chosen = null;
        match.Touched += e => { if (chosen != null && e.Player.Team == 0 && e.Player != chosen && e.Touch == Touch.Pass) passes++; };
        match.PointEnded += () => { played++; if (!wholeMatch) chosen = null; };
        bool first = true;
        for (long tick = 0; played < 200 && tick < 200 * 120L * 60; tick++)
        {
            var pad = new PadState();
            if (wholeMatch && first) { pad.ModePressed = true; first = false; }
            else if (match.Phase == Phase.Serving && match.Server == human.Active) pad.AttackHeld = match.ServeMeter < .8f;
            else if (!wholeMatch && chosen == null && match.Phase == Phase.Rally) pad.SwitchPressed = true;
            human.Apply(pad, inputs);
            if (pad.SwitchPressed || pad.ModePressed) chosen = human.Active;
            if (chosen != null && match.Phase == Phase.Rally && human.Active != chosen) wrong++;
            foreach (var c in cpu) inputs[c.Player.Id] = c.Think();
            match.Step(inputs);
        }
        return (played < 200 ? 0 : passes, wrong);
    }

    // Holds a hit and lets go of every button to swing. The shot must stay the type that was loaded.
    static bool ShotTypeSurvivesRelease(bool soft)
    {
        var match = new Match(Enumerable.Range(0, 4).Select(_ => Rated(75)).ToArray(), 33);
        var ai = match.Players.Select(p => new ComputerPlayer(match, p, 70 + p.Id)).ToArray();
        var inputs = new PlayerInput[4];
        int right = 0, wrong = 0;
        match.Touched += e => { if (e.Touch == Touch.Spike || e.Touch == Touch.SoftShot) { if ((e.Touch == Touch.SoftShot) == soft) right++; else wrong++; } };
        for (int tick = 0; tick < 120 * 200; tick++)
        {
            for (int i = 0; i < 4; i++) { inputs[i] = ai[i].Think(); inputs[i].Hit = soft && inputs[i].AttackHeld ? HitKind.Roll : HitKind.Hard; }
            match.Step(inputs);
        }
        return right > 10 && wrong == 0;
    }

    /// <summary>Dives forward from wherever a player stands during a rally, and checks nobody's head goes under the net.</summary>
    static void NetDives()
    {
        float over = -9, back = 0;
        int dives = 0;
        for (int seed = 0; seed < 60; seed++)
        {
            var match = new Match(Enumerable.Range(0, 4).Select(_ => Rated(75)).ToArray(), seed);
            var ai = match.Players.Select(p => new ComputerPlayer(match, p, seed + p.Id) { Skill = .6f }).ToArray();
            var inputs = new PlayerInput[4];
            bool started = false;
            for (int tick = 0; tick < 1500; tick++)
            {
                for (int i = 0; i < 4; i++) inputs[i] = ai[i].Think();
                Player p = match.Players[seed % 4];
                float side = Court.Side(p.Team), before = Math.Abs(p.Position.Z);
                if (!started && match.Phase == Phase.Rally && before > 1.2f && before < 2.5f)
                {
                    inputs[p.Id].DivePressed = true;
                    inputs[p.Id].Move = new System.Numerics.Vector2(0, -side);
                }
                match.Step(inputs);
                if (!p.IsDiving) { if (started) break; continue; }
                if (!started) dives++;
                started = true;
                over = Math.Max(over, 0.93f - Math.Abs(p.Position.Z));      // the top of the head is 0.93 m ahead of the middle
                back = Math.Max(back, Math.Abs(p.Position.Z) - before);
            }
        }
        Check(dives > 20 && over < 0 && back < .06f, $"a dive at the net stops with the head on the player's own side ({dives} dives, closest {-over:0.00} m, pushed back {back:0.00} m)");
    }

    static int Main(string[] args)
    {
        if (args.Length > 5 && args[0] == "run")
        {
            Poses.Run(args[1], args[2], float.Parse(args[3]), float.Parse(args[4]), int.Parse(args[5]), args.Length > 6 ? Mood.Relaxed : Mood.Playing);
            return 0;
        }
        if (args.Length > 1 && args[0] == "pause") { foreach (var d in new[] { Volleyball.Screens.Device.Keyboard, Volleyball.Screens.Device.PlayStation }) ScreenTests.Save($"{args[1]}/pause-{d}.html", d); ScreenTests.Save($"{args[1]}/pause-sound.html", Volleyball.Screens.Device.Xbox, true); return 0; }
        if (args.Length > 1 && args[0] == "menus") { MenuTests.Save(args[1]); return 0; }
        if (args.Length == 1 && args[0] == "ladder")
        {
            foreach (float skill in new[] { 0, 0.3f, 0.6f, 0.85f }) Console.WriteLine($"skill {skill:0.00}: " + string.Join(" ", MenuTests.Odds(skill, 120).Select(w => $"{w * 100,4:0}%")));
            return 0;
        }
        if (args.Length == 1 && args[0] == "places") { PlaceTests.Run(Check); return 0; }
        if (args.Length > 2 && args[0] == "sound") { PlaceDump.SaveSound(args[1], args[2]); return 0; }
        if (args.Length > 2 && args[0] == "place") { PlaceDump.Save(args[1], args[2]); return 0; }
        if (args.Length > 4 && args[0] == "looks") { LookDump.Save(args[1], args[2], args[3], args[4]); return 0; }
        if (args.Length > 1 && args[0] == "film") { Poses.Film(args[1], 30, args.Length > 2 ? CameraAngle.Side : CameraAngle.Behind); return 0; }
        if (args.Length > 0 && args[0] == "model") { ModelTests.Run(Check); return 0; }
        if (args.Length > 0 && args[0] == "clipping") { Clipping.Report(); return 0; }
        if (args.Length > 2 && args[0] == "sheet") { Poses.Sheet(args[1], args[2]); return 0; }
        if (args.Length > 0 && args[0] == "misses") { MoveTests.ServeMisses(); return 0; }
        if (args.Length > 0 && args[0] == "hunt") { HuntTests.Run(Check, int.Parse(args[1])); return 0; }
        if (args.Length > 0 && args[0] == "press") { HuntTests.Menus(Check, int.Parse(args[1])); return 0; }
        if (args.Length > 0 && args[0] == "jerks") { HuntTests.Jerks(int.Parse(args[1]), 10); return 0; }
        if (args.Length > 0 && args[0] == "room") { Console.WriteLine(HuntTests.Room(60)); return 0; }
        if (args.Length > 0 && args[0] == "serves") { MoveTests.ServeTable(); return 0; }
        if (args.Length > 6 && args[0] == "strip") { Poses.Strip(args[1], args[2], Enum.Parse<Touch>(args[3]), int.Parse(args[4]), int.Parse(args[5]), int.Parse(args[6]), args.Length > 7 ? int.Parse(args[7]) : 0); return 0; }
        if (args.Length > 0) { Poses.Dump(args[0]); return 0; }
        ScreenTests.Run(Check);
        MenuTests.Run(Check);
        ModelTests.Run(Check);
        PlaceTests.Run(Check);
        MoveTests.Run(Check);
        HuntTests.Run(Check);
        HuntTests.Menus(Check);
        var rally = StayAsBlocker(false);
        var whole = StayAsBlocker(true);
        Console.WriteLine($"Teammate passes while the person stays put: {rally.passes} (one rally), {whole.passes} (whole match)");
        Check(rally.passes > 20 && whole.passes > 20, "the computer passes for a person who stays as one player");
        Check(rally.wrongSwitches == 0 && whole.wrongSwitches == 0, "control never jumps away from a player the person chose");
        Check(ShotTypeSurvivesRelease(true) && ShotTypeSurvivesRelease(false), "letting go to swing keeps the shot type");
        double sharpPerson = PersonWinRate(.03f, true, 600), casual = PersonWinRate(.15f, true, 600), wild = PersonWinRate(.35f, true, 600);
        Console.WriteLine($"One person, both players: sharp {sharpPerson:P0}, casual {casual:P0}, wild {wild:P0}");
        Check(sharpPerson > casual && casual > wild, "a person's timing decides how many points they win");
        Check(casual > .3 && casual < .75, "casual timing gives a fair game against the computer");
        var levels = Enum.GetValues<Difficulty>().Select(d => (d, alone: PersonWinRate(.15f, true, 600, MatchSetup.SkillOf(d)), friends: PersonWinRate(.15f, true, 600, MatchSetup.SkillOf(d), true))).ToArray();
        foreach (var l in levels) Console.WriteLine($"   {l.d,-10} casual person wins {l.alone:P0} of points alone, {l.friends:P0} with a friend");
        Check(levels.Zip(levels.Skip(1)).All(l => l.First.friends > l.Second.friends && l.First.alone > l.Second.alone), "each difficulty is harder than the one before");
        var even = Enumerable.Range(0, 4).Select(_ => Rated(75)).ToArray();
        var r = Play(even, new[] { .6f, .6f }, 1500, 1);
        Console.WriteLine($"Even teams: {r.Average:F1} touches per rally, {r.Seconds:F1}s per point, longest {r.Rallies.Max()}, score {r.Points[0]}-{r.Points[1]}");
        foreach (var e in r.Endings.OrderByDescending(e => e.Value)) Console.WriteLine($"   {e.Value,5}  {e.Key}");
        Console.WriteLine("   " + string.Join(", ", r.Touches.Select(t => t.Key + " " + t.Value)));
        foreach (var m in new[] { "High set", "Quick set", "Shoot set", "Hard hit", "Roll shot", "Cut shot", "Poke" })
            Console.WriteLine($"   {m,-10} used {r.Used.GetValueOrDefault(m),5}, won the point {r.Won.GetValueOrDefault(m) / (double)Math.Max(1, r.Used.GetValueOrDefault(m)),4:P0}, blocked {r.Blocked.GetValueOrDefault(m) / (double)Math.Max(1, r.Used.GetValueOrDefault(m)),4:P0}");
        Console.WriteLine($"   dives that got the ball up: {r.Used.GetValueOrDefault("Dive")}");
        Check(new[] { "Dive", "Quick set", "Shoot set", "Cut shot", "Poke", "Roll shot" }.All(m => r.Used.GetValueOrDefault(m) > 50), "computer players use every move");
        Console.WriteLine($"   teammates inside each other {r.Overlap:P2} of the time, closest {r.Closest:0.00} m");
        Check(r.Overlap < .001 && r.Closest > .45, "teammates give each other room");
        Check(r.OverDiver < 60, $"nobody stands over a teammate who is lying down ({r.OverDiver / 120f:0.00} seconds in 1500 points)");
        NetDives();
        Check(r.TwoDives < 30, $"teammates don't dive for the same ball ({r.TwoDives / 120f:0.00} seconds of both diving)");
        Check(!r.Broken, "no double touches, no fourth touches, no stuck rallies");
        Check(r.Average > 5 && r.Average < 25, "rallies are a playable length");
        Check(Math.Abs(r.Points[0] / 1500.0 - .5) < .06, "even teams win about equally");
        Check(r.Touches.GetValueOrDefault(Touch.Spike) > 1000, "most rallies include spikes");
        Check(r.Touches.GetValueOrDefault(Touch.Block) > 50, "blocks happen");

        var sharp = Play(even, new[] { .9f, .3f }, 1500, 3);
        Check(sharp.Points[0] > 900, $"better timing wins ({sharp.Points[0] / 15.0:F0}% of points)");

        var ratings = new (string, Action<PlayerStats, int>)[]
        {
            ("Speed", (p, v) => p.Speed = v), ("Jump", (p, v) => p.Jump = v), ("Power", (p, v) => p.Power = v),
            ("Accuracy", (p, v) => p.Accuracy = v), ("Passing", (p, v) => p.Passing = v), ("Setting", (p, v) => p.Setting = v),
            ("Defense", (p, v) => p.Defense = v), ("Blocking", (p, v) => p.Blocking = v),
        };
        var rates = ratings.AsParallel().AsOrdered().Select(x => (x.Item1, WinRate(p => x.Item2(p, 95), p => x.Item2(p, 40)))).ToList();
        foreach (var (name, w) in rates)
        {
            Check(w > .515, $"{name} 95 beats {name} 40 ({w:P0} of points)");
        }
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks failed");
        return failures;
    }
}
