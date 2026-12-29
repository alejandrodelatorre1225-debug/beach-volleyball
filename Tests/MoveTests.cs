using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Volleyball.Core;

// Checks one play at a time: dives, set types and hit types.
static class MoveTests
{
    static PlayerStats Sure(int defense = 75) => new PlayerStats { Accuracy = 99, Passing = 99, Setting = 99, Defense = defense };
    static Match NewMatch(int seed, int defense = 75) => new Match(Enumerable.Range(0, 4).Select(_ => Sure(defense)).ToArray(), seed);

    // Plays a match and measures how often the blue players or the ball leave the picture during a rally.
    static (float ball, float feet) OutOfPicture(int seed, CameraAngle angle)
    {
        var match = new Match(new[] { 1, 0, 2, 4 }.Select(i => Roster.Players[i].Stats).ToArray(), seed, 21);
        var ai = match.Players.Select(p => new ComputerPlayer(match, p, p.Id + seed)).ToArray();
        var camera = new MatchCamera { Angle = angle };
        float half = MathF.Tan(MatchCamera.FieldOfView * MathF.PI / 360);
        int ticks = 0, ball = 0, feet = 0;
        bool Seen(Vector3 point)
        {
            Vector3 ahead = Vector3.Normalize(camera.LookAt - camera.Position), right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, ahead));
            Vector3 up = Vector3.Cross(ahead, right), to = point - camera.Position;
            float depth = Vector3.Dot(to, ahead);
            return depth > 0 && Math.Abs(Vector3.Dot(to, up)) < depth * half && Math.Abs(Vector3.Dot(to, right)) < depth * half * 16 / 9;
        }
        for (int i = 0; i < 120 * 240 && match.Phase != Phase.MatchOver; i++)
        {
            match.Step(ai.Select(a => a.Think()).ToArray());
            camera.Update(match, Match.TickSeconds);
            if (match.Phase != Phase.Rally && match.Phase != Phase.Serving) continue;
            ticks++;
            if (!Seen(match.Ball.Position)) ball++;
            if (match.Players.Any(p => (p.Team == 0 || angle == CameraAngle.Side) && !Seen(p.Position))) feet++;
        }
        return (ball / (float)ticks, feet / (float)ticks);
    }

    // From the side, blue is on the left, and pushing the stick at the other team moves and aims that way for both people.
    static void SideView(Action<bool, string> check)
    {
        var camera = new MatchCamera { Angle = CameraAngle.Side };
        Vector3 ahead = Vector3.Normalize(camera.LookAt - camera.Position), right = Vector3.Cross(Vector3.UnitY, ahead);
        bool sides = Vector3.Dot(new Vector3(0, 0, -5), right) < -4 && Vector3.Dot(new Vector3(0, 0, 5), right) > 4;
        // Up on the stick must be away from the camera, and right must be to the right.
        Vector2 up = camera.ToCourt(new Vector2(0, 1)), across = camera.ToCourt(new Vector2(1, 0));
        bool turned = Vector3.Dot(new Vector3(up.X, 0, up.Y), ahead) > 0.8f && Vector3.Dot(new Vector3(across.X, 0, across.Y), right) > 0.8f;
        var match = NewMatch(5);
        var inputs = new PlayerInput[4];
        HumanTeam blue = new HumanTeam(match, 0, 1), red = new HumanTeam(match, 1, 2);
        blue.Apply(new PadState { Stick = camera.ToCourt(new Vector2(1, 0)) }, inputs);
        red.Apply(new PadState { Stick = camera.ToCourt(new Vector2(-1, 0)) }, inputs);
        bool fair = inputs[blue.Active.Id].Aim.Y > 0.9f && inputs[red.Active.Id].Aim.Y > 0.9f;
        check(sides && turned && fair, "from the side, blue is on the left and the stick goes the way it's pushed");
        check(MatchCamera.UsualFor(GameMode.Versus) == CameraAngle.Side && MatchCamera.UsualFor(GameMode.Solo) == CameraAngle.Behind
            && MatchCamera.UsualFor(GameMode.Together) == CameraAngle.Behind, "playing against a friend starts with the side view");
    }

    // With a friend on the same team, either person can take the net, both can, and letting go of the stick never drags anyone into a job.
    static void FreeRoles(Action<bool, string> check)
    {
        bool free = true, covers = true;
        for (int runner = 0; runner < 2; runner++)
        for (int tall = 0; tall < 2; tall++)
        {
            var stats = Enumerable.Range(0, 4).Select(i => new PlayerStats { Blocking = i == tall ? 95 : 40 }).ToArray();
            foreach (bool friend in new[] { true, false })
            {
                var match = new Match(stats, 3 + tall);
                var people = friend ? new[] { new HumanTeam(match, 0, 1, match.Players[0]), new HumanTeam(match, 0, 2, match.Players[1]) } : new[] { new HumanTeam(match, 0, 1) { OnePlayer = true } };
                if (!friend && runner == 1) people[0].Apply(new PadState { SwitchPressed = true }, new PlayerInput[4]);
                var ai = new[] { 2, 3 }.Select(i => new ComputerPlayer(match, match.Players[i], i) { Skill = .8f }).ToArray();
                var inputs = new PlayerInput[4];
                int defending = 0;
                Player one = match.Players[runner], other = match.Players[1 - runner];
                for (int i = 0; i < 120 * 200; i++)
                {
                    defending = match.Phase == Phase.Rally && !match.BallComingTo(0) ? defending + 1 : 0;
                    for (int j = 0; j < people.Length; j++)
                    {
                        // This person runs to the net for the first second and then lets go of everything.
                        bool run = (friend ? j == runner : true) && defending > 0 && defending < 100;
                        people[j].Apply(new PadState { Stick = run ? new Vector2(0, 1) : Vector2.Zero, PassPressed = i % 30 == 0 }, inputs);
                    }
                    foreach (var a in ai) inputs[a.Player.Id] = a.Think();
                    match.Step(inputs);
                    // A computer teammate needs a moment to run back.
                    if (defending != (friend ? 160 : 240)) continue;
                    if (friend) free &= one.Position.Z > -2.6f && other.Position.Z < -2.6f;
                    else covers &= people[0].Active.Position.Z > -2.6f && match.Teammate(people[0].Active).Position.Z < -2.6f;
                }
            }
        }
        check(free, "with a friend, whoever goes to the net stays there and the other isn't moved, whatever their ratings");
        check(covers, "a computer teammate covers the back when the person takes the net");
    }

    // Drops a ball beside a standing player and reports whether they got it up.
    static bool Digs(float distance, bool dive, int defense)
    {
        var match = NewMatch(1, defense);
        var p = match.Players[0];
        p.Position = new Vector3(0, 0, -5);
        match.Players[1].Position = new Vector3(3.9f, 0, -1);
        match.SetUpRally(new Vector3(distance, 3f, -5), Vector3.Zero, 0, 0, match.Players[2]);
        bool touched = false;
        match.Touched += e => touched |= e.Player == p && (e.Move == "Dive") == dive;
        var inputs = new PlayerInput[4];
        for (int i = 0; i < 140 && match.Phase == Phase.Rally; i++)
        {
            inputs[0] = new PlayerInput();
            if (dive) inputs[0].DivePressed = match.Ball.TimeToFallTo(.4f) < .3f;
            else inputs[0].PassPressed = match.TimeToPass(p) <= .01f;
            match.Step(inputs);
        }
        return touched;
    }

    static (float seconds, float x, string name) Set(bool quick, float aim)
    {
        var match = NewMatch(2);
        var p = match.Players[0];
        p.Position = new Vector3(0, 0, -2.2f);
        match.SetUpRally(new Vector3(0, 4.8f, -2.2f), Vector3.Zero, 0, 1, match.Players[1]);
        string name = null;
        match.Touched += e => name = e.Move;
        var inputs = new PlayerInput[4];
        for (int i = 0; i < 200 && name == null; i++)
        {
            inputs[0] = new PlayerInput { Aim = new Vector2(aim, 0), QuickSet = quick, PassPressed = match.TimeToPass(p) <= .005f };
            match.Step(inputs);
        }
        float t = match.TimeToAttack(match.Players[1]);
        return (t, match.Ball.At(t).X, name);
    }

    // Uses a person's buttons for the hit, and reports the move and where it lands.
    static (string name, Vector3 land, float seconds) Hit(bool soft, bool tap, Vector2 stick)
    {
        var match = NewMatch(3);
        var human = new HumanTeam(match, 0, 4);
        match.Players[0].Position = new Vector3(0, 0, -2.5f);
        match.Players[1].Position = new Vector3(2, 0, -5);
        match.SetUpRally(new Vector3(0, 5.2f, -1.1f), Vector3.Zero, 0, 2, match.Players[1]);
        string name = null;
        match.Touched += e => name = e.Move;
        var inputs = new PlayerInput[4];
        for (int i = 0; i < 200 && name == null; i++)
        {
            bool held = tap ? i >= 5 && i < 15 : match.TimeToAttack(human.Active) > .004f;
            human.Apply(new PadState { Stick = stick, AttackHeld = held, Soft = soft && held }, inputs);
            match.Step(inputs);
        }
        float t = match.Ball.TimeToFallTo(Ball.Radius);
        return (name, match.Ball.At(t), t);
    }

    /// <summary>How each serve does: points won by the server's team, aces, and misses.</summary>
    static (double won, double aces, double missed) Serves(ServeKind kind, float skill, int points, float? spread = null, System.Collections.Generic.Dictionary<Grade, (int won, int n)> grades = null, int accuracy = PlayerStats.SkyServeNeeds)
    {
        // Four good all-round players, with at least the accuracy that a skyball needs.
        var stats = new PlayerStats { Speed = 80, Jump = 80, Power = 80, Accuracy = accuracy, Passing = 80, Setting = 80, Blocking = 74, Defense = 78 };
        Grade grade = default;
        int won = 0, aces = 0, missed = 0, n = 0;
        for (int seed = 0; n < points; seed++)
        {
            var match = new Match(Enumerable.Repeat(stats, 4).ToArray(), seed);
            var ai = match.Players.Select(p => new ComputerPlayer(match, p, p.Id + seed * 7) { Skill = skill, OnlyServe = kind, ServeSpread = spread }).ToArray();
            int server = 0;
            match.Touched += e => { if (e.Touch == Touch.Serve) (server, grade) = (e.Player.Team, e.Grade); };
            match.PointEnded += () =>
            {
                n++;
                if (match.PointWinner == server) won++;
                if (grades != null) { grades.TryGetValue(grade, out var g); grades[grade] = (g.won + (match.PointWinner == server ? 1 : 0), g.n + 1); }
                if (match.RallyTouches <= 2 && match.PointWinner == server) aces++;
                if (match.RallyTouches <= 1 && match.PointWinner != server) missed++;
            };
            var inputs = new PlayerInput[4];
            for (int tick = 0; tick < 120 * 60 * 3; tick++)
            {
                for (int i = 0; i < 4; i++) inputs[i] = ai[i].Think();
                match.Step(inputs);
            }
        }
        return (won / (double)n, aces / (double)n, missed / (double)n);
    }

    // The three serves: who can use them, how they look, and that the harder ones pay off.
    static void ServeKinds(Action<bool, string> check)
    {
        var plain = new PlayerStats { Jump = 60, Accuracy = 60 };
        var match = new Match(new[] { plain, plain, Sure(), Sure() }, 3);
        var inputs = new PlayerInput[4];
        inputs[match.Server.Id].NextServe = 1;
        match.Step(inputs);
        bool locked = match.Server.Serve == ServeKind.Standing;
        // The bumpers go round only the serves a player has, and don't switch players while they do.
        ServeKind After(PlayerStats who, int way, bool pass = false)
        {
            var m = new Match(new[] { who, who, Sure(), Sure() }, 3);
            var human = new HumanTeam(m, 0, 1);
            var pressed = new PlayerInput[4];
            human.Apply(default, pressed);
            Player was = human.Active;
            human.Apply(new PadState { NextServe = way, SwitchPressed = way < 0, PassPressed = pass }, pressed);
            m.Step(pressed);
            return human.Active == was && m.Server == was ? m.Server.Serve : (ServeKind)(-1);
        }
        var jumper = new PlayerStats { Jump = 90, Accuracy = 60 };
        var both = new PlayerStats { Jump = 90, Accuracy = 90 };
        check(After(both, 1) == ServeKind.Jump && After(both, -1) == ServeKind.Sky && After(jumper, -1) == ServeKind.Jump && After(both, 0, true) == ServeKind.Standing,
            "the bumpers pick between the serves a player can do, both ways, and pass no longer does");

        bool behind = true, high = true, free = true;
        float top = 0, contact = 0;
        foreach (ServeKind kind in Enum.GetValues<ServeKind>())
        {
            var star = new PlayerStats { Jump = 90, Accuracy = 90 };
            match = new Match(new[] { star, star, star, star }, 5);
            Player server = match.Server;
            var ai = new ComputerPlayer(match, server, 1) { Skill = 1, OnlyServe = kind };
            float left = 0;
            for (int i = 0; i < 120 * 6 && match.Phase == Phase.Serving; i++)
            {
                inputs = new PlayerInput[4];
                inputs[server.Id] = ai.Think();
                float before = Math.Abs(server.Position.Z);
                bool ground = !server.Airborne;
                match.Step(inputs);
                if (ground && server.Airborne) left = before;
            }
            free &= match.Phase == Phase.Rally && server.Serve == kind;
            if (kind == ServeKind.Jump) (behind, contact) = (left > Court.HalfLength + 0.2f, server.Position.Y);
            if (kind == ServeKind.Sky) top = match.Ball.ApexHeight;
        }
        high = top > 10 && contact > 0.5f;
        check(locked && free, "jump serves and skyballs need the ratings for them");
        check(behind && high, $"a jump serve takes off behind the line and hits {contact:0.00} m up, and a skyball climbs to {top:0.0} m");

        // Steady timing makes the harder serves worth it. Shaky timing makes the skyball the worst choice.
        double Won(ServeKind kind, float spread) => Serves(kind, 0.7f, 12000, spread).won;
        double standing = Won(ServeKind.Standing, 0.02f), jump = Won(ServeKind.Jump, 0.02f), sky = Won(ServeKind.Sky, 0.02f);
        check(jump > standing + 0.01 && sky > jump + 0.005 && sky < standing + 0.14, $"harder serves win more points when they're timed well (standing {standing:P0}, jump {jump:P0}, skyball {sky:P0})");
        double fine = Serves(ServeKind.Jump, 0.7f, 12000, 0.05f).won, usual = Serves(ServeKind.Sky, 0.7f, 12000, 0.05f).won;
        check(usual < fine + 0.01, $"with usual timing the jump serve is at least as good as the skyball (jump {fine:P1}, skyball {usual:P1})");
        check(fine > Won(ServeKind.Standing, 0.05f) + 0.01, "with usual timing the jump serve is a little better than the standing one");
        double safe = Won(ServeKind.Standing, 0.13f), fast = Won(ServeKind.Jump, 0.13f), wild = Won(ServeKind.Sky, 0.13f);
        check(wild < safe - 0.01 && wild < fast - 0.01 && safe > fast + 0.02, $"with shaky timing the standing serve is best and the skyball worst (standing {safe:P0}, jump {fast:P0}, skyball {wild:P0})");
        check(Serves(ServeKind.Sky, 0.3f, 3000).missed > Serves(ServeKind.Standing, 0.3f, 3000).missed + 0.03, "a skyball with sloppy timing is missed more often");
    }

    // Power makes serves faster, and they still land in.
    static void ServePower(Action<bool, string> check)
    {
        (float speed, double inside) Hit(ServeKind kind, int power)
        {
            float speed = 0;
            int inside = 0;
            for (int seed = 0; seed < 400; seed++)
            {
                var stats = new PlayerStats { Jump = 80, Accuracy = 90, Power = power };
                var match = new Match(new[] { stats, stats, stats, stats }, seed);
                match.Server.Serve = kind;
                var inputs = new PlayerInput[4];
                while (match.Phase == Phase.Serving)
                {
                    inputs[match.Server.Id].AttackHeld = match.Server.Pose != Pose.ServeLoad || match.ServeMeter < Match.ServeSweetSpot - 0.003f;
                    match.Step(inputs);
                }
                speed += match.Ball.Velocity.Length() / 400;
                if (Court.IsIn(match.Ball.At(match.Ball.TimeToFallTo(Ball.Radius)))) inside++;
            }
            return (speed, inside / 400.0);
        }
        foreach (ServeKind kind in new[] { ServeKind.Standing, ServeKind.Jump })
        {
            var weak = Hit(kind, 50);
            var strong = Hit(kind, 97);
            check(strong.speed > weak.speed * 1.08f && strong.inside > 0.95, $"hit power makes a {Match.ServeName(kind).ToLower()} faster ({weak.speed:0.0} to {strong.speed:0.0} m/s) and it still lands in ({strong.inside:P0})");
        }
    }

    // A player at the net while the other team has the ball stands square to it with both palms facing it.
    static void Blockers(Action<bool, string> check)
    {
        var match = new Match(new[] { 0, 1, 2, 4 }.Select(i => Roster.Players[i].Stats).ToArray(), 21);
        var ai = match.Players.Select(p => new ComputerPlayer(match, p, p.Id)).ToArray();
        var bodies = match.Players.Select(p => new Skeleton(p.Stats.HeightMeters)).ToArray();
        var waited = new float[4];
        int seen = 0, facing = 0;
        float low = 9, highest = 0;
        for (int tick = 0; tick < 120 * 120; tick++)
        {
            match.Step(ai.Select(a => a.Think()).ToArray());
            foreach (Player p in match.Players)
            {
                Skeleton b = bodies[p.Id];
                b.Update(p, match.Ball.Position, Match.TickSeconds);
                waited[p.Id] = p.Guarding ? waited[p.Id] + Match.TickSeconds : 0;
                if (waited[p.Id] < 0.5f) continue;
                seen++;
                foreach (var (hand, index, pinky, side) in new[] { (Bone.HandL, Bone.IndexL, Bone.PinkyL, -1), (Bone.HandR, Bone.IndexR, Bone.PinkyR, 1) })
                {
                    Vector3 fingers = Vector3.Normalize((b[index] + b[pinky]) / 2 - b[hand]), across = Vector3.Normalize(b[index] - b[pinky]);
                    Vector3 palm = Vector3.Normalize(Vector3.Cross(fingers, across)) * side;
                    if (palm.Z * -Court.Side(p.Team) > 0.6f && fingers.Y > 0.2f) facing++;
                    float height = b[hand].Y / p.Stats.HeightMeters;
                    (low, highest) = (Math.Min(low, height), Math.Max(highest, height));
                }
            }
        }
        check(seen > 1000 && facing > seen * 2 * 0.95f && low > 0.5f && highest < 0.8f,
            $"blockers wait with their palms to the net, hands at chest height ({facing / (seen * 2f):P0} of the time, {low:0.00} to {highest:0.00} of their height)");
    }

    // How far each serve lands from the aim, and how often it goes out or into the net, when nobody plays it.
    public static void ServeMisses()
    {
        foreach (ServeKind kind in Enum.GetValues<ServeKind>())
        {
            var found = new System.Collections.Generic.Dictionary<Grade, System.Collections.Generic.List<(float miss, bool net, bool fault)>>();
            for (int seed = 0; seed < 12000; seed++)
            {
                var star = new PlayerStats { Jump = 90, Accuracy = 90, Power = 90 };
                var match = new Match(new[] { star, star, star, star }, seed);
                Player server = match.Server;
                var ai = new ComputerPlayer(match, server, seed + 5) { OnlyServe = kind, ServeSpread = 0.11f };
                Vector2 aim = default;
                float miss = 0;
                Grade grade = default;
                match.Touched += e =>
                {
                    Vector3 lands = match.Ball.At(match.Ball.TimeToFallTo(Ball.Radius)), to = Match.AimPoint(server.Team, aim);
                    (miss, grade) = (Vector2.Distance(new Vector2(lands.X, lands.Z), new Vector2(to.X, to.Z)), e.Grade);
                };
                var inputs = new PlayerInput[4];
                while (match.Phase == Phase.Serving || match.Phase == Phase.Rally)
                {
                    if (match.Phase == Phase.Serving) { inputs[server.Id] = ai.Think(); if (inputs[server.Id].AttackHeld) aim = inputs[server.Id].Aim; }
                    else inputs[server.Id] = default;
                    match.Step(inputs);
                }
                if (!found.TryGetValue(grade, out var list)) found[grade] = list = new();
                list.Add((miss, Court.TeamAt(match.Ball.Position.Z) == server.Team, match.PointWinner != server.Team));
            }
            foreach (var g in found.OrderBy(g => g.Key))
                Console.WriteLine($"{kind,-9} {g.Key,-8} misses by {g.Value.Average(v => v.miss) * 100:0} cm, out {g.Value.Count(v => v.fault && !v.net) / (double)g.Value.Count:P0}, net {g.Value.Count(v => v.net) / (double)g.Value.Count:P0} ({g.Value.Count})");
        }
    }

    public static void ServeTable()
    {
        foreach (float skill in new[] { .3f, .5f, .7f, .85f, 1f })
            foreach (ServeKind kind in Enum.GetValues<ServeKind>())
            {
                var r = Serves(kind, skill, 3000);
                Console.WriteLine($"skill {skill} {kind,-9} won {r.won:P0} aces {r.aces:P0} missed {r.missed:P0}");
            }
        // The same players, but with steadier and shakier serve timing.
        foreach (int accuracy in new[] { PlayerStats.SkyServeNeeds, 90 })
        foreach (ServeKind kind in Enum.GetValues<ServeKind>())
        {
            var grades = new System.Collections.Generic.Dictionary<Grade, (int won, int n)>();
            var won = new[] { .02f, .035f, .05f, .065f, .08f, .1f, .13f }.Select(s => $"{s * 1000:0} ms {Serves(kind, .7f, 8000, s, grades, accuracy).won:P0}").ToArray();
            Console.WriteLine($"accuracy {accuracy} {kind,-9} off by {string.Join(", ", won)}; by grade {string.Join(", ", grades.OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Value.won / (double)g.Value.n:P0}"))}");
        }
    }

    public static void Run(Action<bool, string> check)
    {
        ServeKinds(check);
        ServePower(check);
        // A ball that comes over outside the antenna and is dug anyway doesn't spoil the rest of the rally.
        var wide = NewMatch(11);
        wide.SetUpRally(new Vector3(4.6f, 3, -0.3f), new Vector3(-1, 1, 4), 0, 3, wide.Players[0]);
        var press = new PlayerInput[4];
        while (wide.Ball.Position.Z < 0.2f) wide.Step(press);
        Vector3 down = wide.Ball.At(wide.Ball.TimeToFallTo(0.9f));
        wide.Players[2].Position = new Vector3(down.X, 0, down.Z + 0.3f);
        for (int i = 0; i < 400 && wide.LastTouchTeam == 0 && wide.Phase == Phase.Rally; i++)
        {
            press[2].PassPressed = wide.TimeToPass(wide.Players[2]) < 0.02f;
            wide.Step(press);
        }
        bool dug = wide.Phase == Phase.Rally;
        wide.SetUpRally(new Vector3(0, 3, 1), new Vector3(0, 0, -7), 1, 3, wide.Players[2]);
        press = new PlayerInput[4];
        while (wide.Phase == Phase.Rally) wide.Step(press);
        check(dug && wide.PointWinner == 1 && wide.PointReason == PointReason.LandedIn, "a ball dug from outside the antenna keeps the rally fair");
        Blockers(check);
        foreach (CameraAngle angle in Enum.GetValues<CameraAngle>())
        {
        var lost = Enumerable.Range(1, 5).Select(i => OutOfPicture(i, angle)).ToArray();
        check(lost.Average(l => l.ball) < 0.02f && lost.Average(l => l.feet) < 0.01f,
            $"the camera {(angle == CameraAngle.Side ? "at the side" : "behind")} keeps the ball and the players in the picture (ball out {lost.Average(l => l.ball):P1}, players out {lost.Average(l => l.feet):P1})");
        }
        SideView(check);
        FreeRoles(check);
        check(Digs(.7f, false, 75) && !Digs(1.5f, false, 75), "a standing pass reaches close balls only");
        check(Digs(1.5f, true, 75), "a dive reaches a ball that a standing pass can't");
        check(Digs(2f, true, 99) && !Digs(2f, true, 20), "the Defense rating sets how far a dive reaches");

        var high = Set(false, 0); var quick = Set(true, 0); var shoot = Set(true, 1);
        Console.WriteLine($"   seconds until the hit: high {high.seconds:F2}, quick {quick.seconds:F2}, shoot {shoot.seconds:F2}; shoot lands at x {shoot.x:F1}");
        check(high.name == "High set" && quick.name == "Quick set" && shoot.name == "Shoot set", "the quick button and stick pick the set");
        check(quick.seconds < high.seconds - .3f && shoot.seconds < high.seconds - .3f, "quick and shoot sets are faster than high sets");
        check(shoot.x > 2.5f && Math.Abs(quick.x) < 1.5f, "shoot sets go to the sideline and quick sets stay close");

        var hard = Hit(false, false, new Vector2(0, 0)); var roll = Hit(true, false, new Vector2(0, .8f));
        var cut = Hit(true, false, new Vector2(1, 0)); var poke = Hit(true, true, Vector2.Zero);
        foreach (var h in new[] { hard, roll, cut, poke }) Console.WriteLine($"   {h.name}: lands x {h.land.X:F1}, {h.land.Z:F1} m past the net, after {h.seconds:F2} s");
        check(hard.name == "Hard hit" && roll.name == "Roll shot" && cut.name == "Cut shot" && poke.name == "Poke", "each button makes the right hit");
        check(hard.seconds < .5f && hard.seconds < roll.seconds, "hard hits are the fastest");
        check(roll.land.Z > 5.5f && cut.land.Z < 3.5f && cut.land.X > 2.4f && poke.land.Z < 4f, "roll shots go deep, cuts go sharp and pokes go short");
    }
}
