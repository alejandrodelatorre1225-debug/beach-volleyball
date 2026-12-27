using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Volleyball.Core;

// Checks the player models and the animation that moves them.
static class ModelTests
{
    static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Volleyball/Resources/Players");

    public static PlayerModel Load(string id) => PlayerModel.Read(File.ReadAllBytes(Path.Combine(Folder, id + "-model.bytes")));

    public static void Run(Action<bool, string> check)
    {
        foreach (PlayerCard card in Roster.Players)
        {
            PlayerModel m = Load(card.Id);
            float tall = m.Points.Max(p => p.Y);
            bool sound = m.Triangles.All(i => i < m.Points.Length) && m.Bones.All(b => b < Skeleton.Count)
                && Enumerable.Range(0, m.Points.Length).All(i => m.Pull.Skip(i * 4).Take(4).Sum(b => b) == 255);
            check(sound && Math.Abs(tall - card.Stats.HeightMeters) < 0.06f && m.Triangles.Length / 3 <= 18000,
                $"{card.Id}'s model is sound: {tall:0.00} m tall with hair, {m.Triangles.Length / 3} triangles");
        }

        // Watch the computer play, and check the bodies stay whole and reach the ball.
        var match = new Match(new[] { 0, 1, 2, 4 }.Select(i => Roster.Players[i].Stats).ToArray(), 8);
        var ai = match.Players.Select(p => new ComputerPlayer(match, p, p.Id)).ToArray();
        var models = match.Players.Select(p => Load(p.Stats.Name)).ToArray();
        var bodies = match.Players.Select((p, i) => new Skeleton(p.Stats.HeightMeters, models[i].Rest)).ToArray();
        (Bone, Bone)[] limbs = { (Bone.UpperArmL, Bone.ForearmL), (Bone.ForearmR, Bone.HandR), (Bone.ThighL, Bone.ShinL), (Bone.ShinR, Bone.FootR), (Bone.Spine, Bone.Chest) };
        float stretch = 0, lowest = 1, reach = 0, planted = 0;
        int touches = 0, standing = 0;
        bool broken = false;
        string lowestAt = "";
        match.Touched += e =>
        {
            if (e.Touch == Touch.Block) return;
            Skeleton body = bodies[e.Player.Id];
            reach += Math.Min(Vector3.Distance(body[Bone.HandR], match.Ball.Position), Vector3.Distance(body[Bone.HandL], match.Ball.Position));
            touches++;
        };
        var inputs = new PlayerInput[4];
        for (int tick = 0; tick < 120 * 120; tick++)
        {
            for (int i = 0; i < 4; i++) inputs[i] = ai[i].Think();
            foreach (Player p in match.Players)
            {
                Skeleton b = bodies[p.Id];
                b.Update(p, match.Ball.Position, Match.TickSeconds);
                foreach ((Bone from, Bone to) in limbs)
                    stretch = Math.Max(stretch, Math.Abs(Vector3.Distance(b[from], b[to]) - Vector3.Distance(models[p.Id].Rest[(int)from], models[p.Id].Rest[(int)to])));
                broken |= b.Rotations.Any(q => float.IsNaN(q.X) || Math.Abs(q.Length() - 1) > 0.01f);
                for (int k = 0; k < Skeleton.Count; k++) if (b.Positions[k].Y < lowest) { lowest = b.Positions[k].Y; lowestAt = (Bone)k + " in " + p.Pose; }
                if (p.Pose == Pose.Ready && !p.Airborne && p.Velocity.Length() < 0.1f)
                {
                    planted += Math.Abs(b[Bone.FootL].Y - models[p.Id].Rest[(int)Bone.FootL].Y);
                    standing++;
                }
            }
            match.Step(inputs);
        }
        check(!broken && stretch < 0.01f, $"bones keep their length (worst change {stretch * 1000:0.0} mm)");
        check(lowest > -0.02f, $"no joint goes under the sand (lowest {lowest:0.00} m, {lowestAt})");
        check(planted / standing < 0.03f, $"feet stay on the sand when standing ({planted / standing * 100:0.0} cm off)");
        check(reach / touches < 0.75f, $"hands are near the ball when it is touched (average {reach / touches:0.00} m)");
    }
}
