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

    public static void Run(Action<bool, string> check)
    {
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
