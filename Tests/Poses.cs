using System.IO;
using System.Linq;
using Volleyball.Core;

// Saves the first moment of each pose, or every frame of a match, so the players can be looked at outside Unity.
static class Poses
{
    public static void Dump(string path)
    {
        var match = new Match(Roster.Players.Take(4).Select(c => c.Stats).ToArray(), 3);
        var ai = match.Players.Select(p => new ComputerPlayer(match, p, p.Id)).ToArray();
        var bodies = match.Players.Select(p => new Skeleton(p.Stats.HeightMeters, ModelTests.Load(p.Stats.Name).Rest)).ToArray();
        var seen = new System.Collections.Generic.HashSet<string>();
        var held = new float[4];
        var last = new Pose[4];
        using var file = new StreamWriter(path);
        var inputs = new PlayerInput[4];
        for (int tick = 0; tick < 120 * 400; tick++)
        {
            for (int i = 0; i < 4; i++) inputs[i] = ai[i].Think();
            match.Step(inputs);
            foreach (var p in match.Players)
            {
                bodies[p.Id].Update(p, match.Ball.Position, Match.TickSeconds);
                held[p.Id] = last[p.Id] == p.Pose ? held[p.Id] + Match.TickSeconds : 0;
                last[p.Id] = p.Pose;
                string name = p.Stats.Name + ":" + p.Pose + (p.Airborne ? "-air" : p.Velocity.Length() > 2.5f ? "-run" : "");
                float wait = p.Pose == Pose.Swing ? .05f : p.Pose == Pose.AttackLoad || p.Pose == Pose.Block ? .12f : .2f;
                if (held[p.Id] < wait || !seen.Add(name)) continue;
                file.WriteLine(name + ";" + p.Position.X + "," + p.Position.Z + ";" + match.Ball.Position.X + "," + match.Ball.Position.Y + "," + match.Ball.Position.Z + ";"
                    + string.Join("|", bodies[p.Id].Positions.Zip(bodies[p.Id].Rotations, (j, q) => $"{j.X},{j.Y},{j.Z},{q.X},{q.Y},{q.Z},{q.W}")));
            }
        }
    }

    /// <summary>Saves one still of each pose, for a player standing at the middle of the world.</summary>
    public static void Sheet(string path, string id)
    {
        using var file = new StreamWriter(path);
        void Still(string name, Pose pose, Mood mood = Mood.Playing, float seconds = 0.7f, float forward = 0, float height = 0, float rising = 0, float timer = 0.3f, int first = 0)
        {
            PlayerStats stats = Roster.Find(id).Stats;
            var p = new Player(0, 0, stats) { Pose = pose, PoseTimer = timer, Velocity = new System.Numerics.Vector2(0, forward), VerticalSpeed = rising };
            var body = new Skeleton(stats.HeightMeters, ModelTests.Load(id).Rest) { FirstCelebration = first };
            for (float t = 0; t < seconds; t += Match.TickSeconds)
            {
                p.Position = new System.Numerics.Vector3(0, height, 0);
                body.Update(p, new System.Numerics.Vector3(0.6f, 2.2f, 5), Match.TickSeconds, mood);
            }
            file.WriteLine(name + ";" + string.Join("|", body.Positions.Zip(body.Rotations, (j, q) => $"{j.X},{j.Y},{j.Z},{q.X},{q.Y},{q.Z},{q.W}")));
        }
        Still("relaxed", Pose.Ready, Mood.Relaxed, 1.5f);
        Still("ready", Pose.Ready);
        Still("run 1", Pose.Ready, forward: 4, seconds: 0.62f);
        Still("run 2", Pose.Ready, forward: 4, seconds: 0.72f);
        Still("run 3", Pose.Ready, forward: 4, seconds: 0.84f);
        Still("pass", Pose.PassArmed);
        Still("set", Pose.SetArmed);
        Still("load", Pose.AttackLoad);
        Still("load in the air", Pose.AttackLoad, height: 0.6f, rising: 1);
        Still("hit", Pose.Swing, height: 0.7f, timer: 0.05f);
        Still("after the hit", Pose.Swing, height: 0.5f, rising: -2, timer: 0.2f);
        Still("serve", Pose.ServeLoad);
        Still("block", Pose.Block, height: 0.6f, rising: 0.5f);
        Still("dive", Pose.Dive, forward: 3);
        for (int i = 0; i < Skeleton.Celebrations; i++) Still("happy " + i, Pose.Ready, Mood.Happy, 1.3f, first: i + Skeleton.Celebrations - 4);
        for (int i = 0; i < Skeleton.Letdowns; i++) Still("sad " + i, Pose.Ready, Mood.Sad, 1.5f, first: i + Skeleton.Letdowns - 1);
    }

    /// <summary>Saves a stretch of a match, 24 times a second: the ball, then every bone of all four players.</summary>
    public static void Film(string path, int seconds)
    {
        var match = new Match(new[] { 1, 0, 2, 4 }.Select(i => Roster.Players[i].Stats).ToArray(), 12, 21);
        var ai = match.Players.Select(p => new ComputerPlayer(match, p, p.Id + 3) { Skill = 0.9f }).ToArray();
        var bodies = match.Players.Select(p => new Skeleton(p.Stats.HeightMeters, ModelTests.Load(p.Stats.Name).Rest)).ToArray();
        var inputs = new PlayerInput[4];
        var camera = new MatchCamera();
        using var file = new StreamWriter(path);
        for (int tick = 0; tick < 120 * seconds; tick++)
        {
            for (int i = 0; i < 4; i++) inputs[i] = ai[i].Think();
            match.Step(inputs);
            foreach (var p in match.Players) bodies[p.Id].Update(p, match.Ball.Position, Match.TickSeconds,
                match.Phase != Phase.PointOver ? Mood.Playing : match.PointWinner == p.Team ? Mood.Happy : Mood.Sad);
            camera.Update(match, Match.TickSeconds);
            if (tick % 5 != 0) continue;
            var b = match.Ball.Position;
            file.WriteLine($"{b.X:0.000},{b.Y:0.000},{b.Z:0.000};{(match.Phase == Phase.PointOver ? "Over" : match.LastTouch.ToString())};" + string.Join(";", bodies.Select(body => string.Join(",",
                body.Positions.Zip(body.Rotations, (j, q) => $"{j.X:0.000},{j.Y:0.000},{j.Z:0.000},{q.X:0.0000},{q.Y:0.0000},{q.Z:0.0000},{q.W:0.0000}")))) + $";{camera.Position.X},{camera.Position.Y},{camera.Position.Z},{camera.LookAt.X},{camera.LookAt.Y},{camera.LookAt.Z}");
        }
    }
}
