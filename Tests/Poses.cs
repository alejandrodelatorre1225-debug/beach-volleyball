using System.IO;
using System.Linq;
using Volleyball.Core;

// Saves the first moment of each pose, so the stand-in players can be looked at outside Unity.
static class Poses
{
    public static void Dump(string path)
    {
        var match = new Match(Enumerable.Range(0, 4).Select(_ => new PlayerStats()).ToArray(), 3);
        var ai = match.Players.Select(p => new ComputerPlayer(match, p, p.Id)).ToArray();
        var bodies = match.Players.Select(_ => new Skeleton()).ToArray();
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
                string name = p.Pose + (p.Airborne ? "-air" : p.Velocity.Length() > 2.5f ? "-run" : "");
                float wait = p.Pose == Pose.Swing ? .05f : p.Pose == Pose.AttackLoad || p.Pose == Pose.Block ? .12f : .2f;
                if (p.Team != 0 || held[p.Id] < wait || !seen.Add(name)) continue;
                file.WriteLine(name + ";" + p.Position.X + "," + p.Position.Z + ";" + match.Ball.Position.X + "," + match.Ball.Position.Y + "," + match.Ball.Position.Z + ";"
                    + string.Join("|", bodies[p.Id].Joints.Select(j => j.X + "," + j.Y + "," + j.Z)));
            }
        }
    }
}
