using System.IO;
using System.Linq;
using Volleyball.Core;

// Saves the first moment of each pose, so the players can be looked at outside Unity.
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
}
