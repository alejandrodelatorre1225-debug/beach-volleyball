using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Volleyball.Core;

// Finds hands and forearms that sink into the rest of the body.
static class Clipping
{
    static bool OnArm(int bone) => ((Bone)bone).ToString() is string name && new[] { "Hand", "Fingers", "Wrist", "Tips", "Thumb", "Index", "Ring", "Pinky", "Little", "Forearm" }.Any(name.StartsWith);
    static bool OnShoulder(int bone) => ((Bone)bone).ToString() is string name && new[] { "UpperArm", "Shoulder", "Clavicle" }.Any(name.StartsWith);
    static readonly bool[] arm = Enumerable.Range(0, Skeleton.Count).Select(OnArm).ToArray(), shoulder = Enumerable.Range(0, Skeleton.Count).Select(OnShoulder).ToArray();

    public static string Where = "";

    /// <summary>How far the deepest point of a hand or forearm is inside the hips, belly or legs, in metres.</summary>
    public static float Depth(PlayerModel m, Skeleton body)
    {
        var points = new Vector3[m.Points.Length];
        var normals = new Vector3[m.Points.Length];
        var hands = new List<int>();
        var rest = new Dictionary<(int, int, int), List<int>>();
        const float cell = 0.05f;
        (int, int, int) Cell(Vector3 p) => ((int)MathF.Floor(p.X / cell), (int)MathF.Floor(p.Y / cell), (int)MathF.Floor(p.Z / cell));
        for (int i = 0; i < points.Length; i++)
        {
            int main = m.Bones[i * 4];
            for (int k = 0; k < 4; k++)
            {
                float pull = m.Pull[i * 4 + k] / 255f;
                if (pull == 0) continue;
                int b = m.Bones[i * 4 + k];
                points[i] += pull * (body.Positions[b] + Vector3.Transform(m.Points[i] - m.Rest[b], body.Rotations[b]));
                normals[i] += pull * Vector3.Transform(m.Normals[i], body.Rotations[b]);
            }
            if (arm[main]) { if (i % 2 == 0) hands.Add(i); }
            else if (!shoulder[main])
            {
                // Cloth has an inside too, which faces the body. Only what can be seen from outside counts.
                Vector3 from = body.Positions[main], to = body.Positions[main is (int)Bone.ThighL or (int)Bone.ThighR or (int)Bone.ShinL or (int)Bone.ShinR ? main + 1 : main is (int)Bone.Pelvis or (int)Bone.Spine or (int)Bone.Chest ? main + 1 : main];
                Vector3 line = to - from;
                Vector3 outward = points[i] - from - (line.LengthSquared() > 0 ? line * (Vector3.Dot(points[i] - from, line) / line.LengthSquared()) : Vector3.Zero);
                if (Vector3.Dot(outward, normals[i]) < 0.3f * outward.Length() * normals[i].Length()) continue;
                if (!rest.TryGetValue(Cell(points[i]), out var list)) rest[Cell(points[i])] = list = new List<int>();
                list.Add(i);
            }
        }
        float deepest = 0;
        foreach (int h in hands)
        {
            (int x, int y, int z) = Cell(points[h]);
            float best = 0.05f;
            int near = -1;
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) for (int c = -1; c <= 1; c++)
                if (rest.TryGetValue((x + a, y + b, z + c), out var list))
                    foreach (int i in list)
                    {
                        float far = Vector3.Distance(points[i], points[h]);
                        if (far < best) (best, near) = (far, i);
                    }
            if (near < 0) continue;
            float inside = -Vector3.Dot(points[h] - points[near], Vector3.Normalize(normals[near]));
            if (inside > deepest) (deepest, Where) = (inside, $"{(Bone)m.Bones[h * 4]} at {points[h] - body.Positions[0]:0.00} in {(Bone)m.Bones[near * 4]}, {points[near] - body.Positions[0]:0.00}");
        }
        return deepest;
    }

    /// <summary>The deepest a player's hands go in while standing, walking or sulking.</summary>
    public static (float stand, float walk, float sad, float happy) Worst(PlayerModel m, PlayerStats stats, bool quick = false)
    {
        float Try(Mood mood, float speed, int first = 0)
        {
            var p = new Player(1, 0, stats);
            var body = new Skeleton(stats.HeightMeters, m.Rest) { FirstCelebration = first, Hips = m.Hips() };
            float worst = 0; string at = "";
            p.Velocity = new Vector2(0, speed);
            for (int t = 0; t < 240; t++)
            {
                p.Position += new Vector3(p.Velocity.X, 0, p.Velocity.Y) * Match.TickSeconds;
                body.Update(p, p.Position + new Vector3(0, 1.6f, 5), Match.TickSeconds, mood);
                if (t > 100 && t % 14 == 0) { float d = Depth(m, body); if (d > worst) (worst, at) = (d, Where); }
            }
            if (Environment.GetEnvironmentVariable("WHERE") != null) Console.WriteLine($"   {mood} {speed} {first}: {worst * 1000:0} mm, {at}");
            return worst;
        }
        if (quick) return (Try(Mood.Relaxed, 0), Try(Mood.Relaxed, 1.3f), 0, 0);
        return (Try(Mood.Relaxed, 0), Math.Max(Try(Mood.Relaxed, 1.3f), Try(Mood.Playing, 4)), Enumerable.Range(0, Skeleton.Letdowns).Max(i => Try(Mood.Sad, 0, i)), Enumerable.Range(0, Skeleton.Celebrations).Max(i => Try(Mood.Happy, 0, i)));
    }

    public static void Report()
    {
        foreach (PlayerCard card in Roster.Players) Console.WriteLine($"{card.Id}: hips {ModelTests.Load(card.Id).Hips():0.000} {Say(Worst(ModelTests.Load(card.Id), card.Stats))} {Where}");
        foreach (var p in Mixes())
        {
            PlayerModel m = Model(p);
            Console.WriteLine($"{PlayerPaint.Files(p)[0]} build {p.Build} {p.HeightCm} cm: hips {m.Hips():0.000} {Say(Worst(m, p.ToCard().Stats))}");
        }
    }

    public static void Check(Action<bool, string> check)
    {
        var all = Roster.Players.Select(c => (ModelTests.Load(c.Id), c.Stats)).Concat(Mixes().Select(p => (Model(p), p.ToCard().Stats))).Select(x => Worst(x.Item1, x.Item2)).ToArray();
        check(all.Max(w => w.stand) < 0.014f, $"hanging hands stay out of the body, for every build ({all.Max(w => w.stand) * 1000:0} mm in at most)");
        check(all.Max(w => Math.Max(w.walk, Math.Max(w.sad, w.happy))) < 0.03f, $"moving hands stay out too ({all.Max(w => w.walk) * 1000:0} mm walking and running, {all.Max(w => w.sad) * 1000:0} let down, {all.Max(w => w.happy) * 1000:0} celebrating)");
    }

    static string Say((float a, float b, float c, float d) w) => $"stand {w.a * 1000:0} mm, move {w.b * 1000:0} mm, sad {w.c * 1000:0} mm, happy {w.d * 1000:0} mm";

    public static IEnumerable<CustomPlayer> Mixes()
    {
        foreach (bool woman in new[] { false, true })
            foreach (int build in new[] { -5, 0, 5 })
                foreach (ShirtStyle shirt in new[] { (ShirtStyle)0, (ShirtStyle)2 })
                    yield return new CustomPlayer { Id = $"mix-{woman}-{build}-{shirt}", Woman = woman, Build = build, Shirt = shirt, Shorts = (ShortsStyle)(build == 0 ? 1 : 0), HeightCm = woman ? 180 : 195 };
    }

    public static PlayerModel Model(CustomPlayer p) =>
        PlayerModel.Read(System.IO.File.ReadAllBytes(System.IO.Path.Combine(ModelTests.Folder, "../Parts", PlayerPaint.Files(p)[0] + "-model.bytes"))).Shaped(PlayerPaint.Shape(p), p.HeightCm / 100f);
}
