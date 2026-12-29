using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Volleyball.Core;

// Checks the player models and the animation that moves them.
static class ModelTests
{
    public static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Volleyball/Resources/Players");

    public static PlayerModel Load(string id) => PlayerModel.Read(File.ReadAllBytes(Path.Combine(Folder, id + "-model.bytes")));

    public static void Run(Action<bool, string> check)
    {
        // A texture point past the edge shows a line of some other colour, like skin across the hair.
        string stray = "";
        foreach (string file in Directory.GetFiles(Folder, "*-model.bytes").Concat(Directory.GetFiles(Path.Combine(Folder, "../Parts"), "*-model.bytes")))
            if (PlayerModel.Read(File.ReadAllBytes(file)).TexturePoints.Any(t => t.X < -0.005f || t.X > 1.005f || t.Y < -0.005f || t.Y > 1.005f)) stray += " " + Path.GetFileName(file);
        check(stray == "", "every model's colours come from inside its own picture" + stray);

        foreach (PlayerCard card in Roster.Players)
        {
            PlayerModel m = Load(card.Id);
            float tall = m.Points.Max(p => p.Y);
            bool sound = m.Triangles.All(i => i < m.Points.Length) && m.Bones.All(b => b < Skeleton.Count)
                && Enumerable.Range(0, m.Points.Length).All(i => m.Pull.Skip(i * 4).Take(4).Sum(b => b) == 255);
            check(sound && Math.Abs(tall - card.Stats.HeightMeters) < 0.06f && m.Triangles.Length / 3 <= 50000 && m.Moves.Length == Expression.Count && m.Moves.All(v => v.Ids.Length > 50) && File.Exists(Path.Combine(Folder, card.Id + "-bumps.bytes")),
                $"{card.Id}'s model is sound: {tall:0.00} m tall with hair, {m.Triangles.Length / 3} triangles");
        }

        // Every mix of built player has its files, and hair, hats and glasses move with the body.
        string parts = Path.Combine(Folder, "../Parts");
        var parted = new System.Collections.Generic.Dictionary<string, PlayerModel>();
        PlayerModel Part(string file) => parted.TryGetValue(file, out PlayerModel m) ? m : parted[file] = PlayerModel.Read(File.ReadAllBytes(Path.Combine(parts, file + "-model.bytes")));
        bool whole = true, fits = true;
        int most = 0;
        foreach (bool woman in new[] { false, true })
            foreach (ShirtStyle shirt in Enum.GetValues(typeof(ShirtStyle)))
                foreach (ShortsStyle shorts in Enum.GetValues(typeof(ShortsStyle)))
                    foreach (HairStyle hair in Enum.GetValues(typeof(HairStyle)))
                        foreach (HeadStyle head in Enum.GetValues(typeof(HeadStyle)))
                        {
                            var p = new CustomPlayer { Woman = woman, Shirt = shirt, Shorts = shorts, Hair = hair, Head = head, Glasses = true, HeightCm = 205, Build = 4, Face = 3 };
                            var files = PlayerPaint.Files(p);
                            most = Math.Max(most, files.Sum(f => Part(f).Triangles.Length / 3));
                            foreach (string file in files)
                            {
                                PlayerModel m = Part(file);
                                whole &= File.Exists(Path.Combine(parts, file + "-texture.bytes")) && File.Exists(Path.Combine(parts, file + "-bumps.bytes")) && m.ShapeCount == PlayerPaint.Shape(p).Length && m.Triangles.All(i => i < m.Points.Length);
                                for (int b = 0; b < Skeleton.Count; b++) fits &= Vector3.Distance(m.Rest[b], Part(files[0]).Rest[b]) < 0.002f;
                            }
                        }
        bool alive = Directory.GetFiles(parts, "*-t*-*-model.bytes").Concat(Directory.GetFiles(parts, "*-long-*-model.bytes")).Select(f => Part(Path.GetFileName(f).Replace("-model.bytes", "")))
            .Where(m => m.ShapeCount > 0 && m.Points.Length > 15000).All(m => m.Moves.Length == Expression.Count && m.Moves.All(v => v.Ids.Length > 50));
        check(alive, "built players' faces and arms can move");
        PlayerModel built = Part("male-tank-long").Shaped(PlayerPaint.Shape(new CustomPlayer { Build = 5 }), 2.05f);
        float top = built.Points.Max(p => p.Y);
        check(whole && fits && most < 52000, $"every mix of built player has its parts, on the same bones ({most} triangles at most)");
        check(Math.Abs(top - 2.05f) < 0.05f, $"a built player is as tall as they were set to be ({top:0.00} m for 2.05 m)");

        // Watch the computer play, and check the bodies stay whole and reach the ball.
        var match = new Match(new[] { 0, 1, 2, 4 }.Select(i => Roster.Players[i].Stats).ToArray(), 8);
        var ai = match.Players.Select(p => new ComputerPlayer(match, p, p.Id)).ToArray();
        var models = match.Players.Select(p => Load(p.Stats.Name)).ToArray();
        var bodies = match.Players.Select((p, i) => new Skeleton(p.Stats.HeightMeters, models[i].Rest) { Hips = models[i].Hips() }).ToArray();
        (Bone, Bone)[] limbs = { (Bone.UpperArmL, Bone.ForearmL), (Bone.ForearmR, Bone.HandR), (Bone.ThighL, Bone.ShinL), (Bone.ShinR, Bone.FootR), (Bone.Spine, Bone.Chest) };
        float stretch = 0, lowest = 1, reach = 0, planted = 0;
        int touches = 0, standing = 0;
        bool broken = false;
        string lowestAt = "";
        int hits = 0, sets = 0, bumps = 0;
        float apart = 0, cupped = 0, armed = 0, worstSet = 0, worstBump = 0;
        float off = 0, jump = 0;
        var last = new Vector3[4, 2];
        string jumpAt = "";
        match.Touched += e =>
        {
            if (e.Touch == Touch.Block) return;
            Skeleton body = bodies[e.Player.Id];
            reach += Math.Min(Vector3.Distance(body[Bone.HandR], match.Ball.Position), Vector3.Distance(body[Bone.HandL], match.Ball.Position));
            touches++;
            if (e.Touch == Touch.Spike || e.Touch == Touch.Serve) (hits, off) = (hits + 1, off + Vector3.Distance(body[Bone.FingersR], match.Ball.Position));
        };
        var inputs = new PlayerInput[4];
        for (int tick = 0; tick < 120 * 120; tick++)
        {
            for (int i = 0; i < 4; i++) inputs[i] = ai[i].Think();
            foreach (Player p in match.Players)
            {
                Skeleton b = bodies[p.Id];
                b.Update(p, match.Ball.Position, Match.TickSeconds);
                if (p.Receive.Clock >= 0 && p.Receive.Clock < 0.012f)
                {
                    Vector3 middle = match.Ball.Position;
                    if (p.Receive.Overhead)
                    {
                        float far = Math.Max(Vector3.Distance(b[Bone.FingersL], middle), Vector3.Distance(b[Bone.FingersR], middle));
                        (sets, cupped, worstSet) = (sets + 1, cupped + far, Math.Max(worstSet, far));
                    }
                    else
                    {
                        float Off(Bone elbow, Bone hand)
                        {
                            Vector3 along = b[hand] - b[elbow];
                            float t = Math.Clamp(Vector3.Dot(middle - b[elbow], along) / along.LengthSquared(), 0, 1);
                            return Vector3.Distance(b[elbow] + along * t, middle);
                        }
                        float far = Math.Max(Off(Bone.ForearmL, Bone.HandL), Off(Bone.ForearmR, Bone.HandR));
                        apart = Math.Max(apart, Vector3.Distance(b[Bone.FingersL], b[Bone.FingersR]));
                        (bumps, armed, worstBump) = (bumps + 1, armed + far, Math.Max(worstBump, far));
                    }
                }
                // How suddenly the hitting hand changes speed, in metres per second from one step to the next.
                Vector3 hand = b[Bone.HandR] - p.Position, speed = (hand - last[p.Id, 0]) / Match.TickSeconds;
                if (tick > 2 && (speed - last[p.Id, 1]).Length() > jump && match.Phase != Phase.Serving) (jump, jumpAt) = ((speed - last[p.Id, 1]).Length(), p.Pose.ToString());
                (last[p.Id, 0], last[p.Id, 1]) = (hand, speed);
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

        check(off / hits < 0.33f, $"the hand meets the ball on hits and serves (average {off / hits * 100:0} cm from its middle)");
        check(cupped / sets < 0.2f, $"setters take the ball in their fingers (hands {cupped / sets * 100:0} cm from its middle on average, worst {worstSet * 100:0})");
        check(armed / bumps < 0.2f, $"bumps come off the forearms (arms {armed / bumps * 100:0} cm from the ball's middle on average, worst {worstBump * 100:0})");
        check(apart < 0.09f, $"hands are joined for every bump (knuckles at most {apart * 100:0} cm apart)");
        check(jump < 13, $"arms never jerk (biggest change in one step {jump:0.0} m/s, in {jumpAt})");

        // One player wins point after point. Each time looks different, and the arms never come apart.
        var winner = new Player(0, 0, Roster.Players[0].Stats);
        var poses = new System.Collections.Generic.List<(Vector3 left, Vector3 right)>();
        var party = new Skeleton(winner.Stats.HeightMeters, models[0].Rest) { Hips = models[0].Hips() };
        for (int i = 0; i < Skeleton.Celebrations; i++)
        {
            for (int t = 0; t < 60; t++) party.Update(winner, new Vector3(0, 1, 5), Match.TickSeconds, Mood.Playing);
            Vector3 left = default, right = default;
            const int ticks = 160;
            for (int t = 0; t < ticks; t++)
            {
                party.Update(winner, new Vector3(0, 1, 5), Match.TickSeconds, Mood.Happy);
                left += party[Bone.HandL] / ticks;
                right += party[Bone.HandR] / ticks;
            }
            poses.Add((left, right));
        }
        float alike = Enumerable.Range(0, poses.Count).SelectMany(a => Enumerable.Range(0, a).Select(b => Vector3.Distance(poses[a].left, poses[b].left) + Vector3.Distance(poses[a].right, poses[b].right))).Min();
        check(alike > 0.08f, $"nine wins in a row bring nine different celebrations (the closest two are {alike * 100:0} cm apart)");

        Clipping.Check(check);

        // Faces work: a player blinks now and then, grits their teeth in a hit and smiles after a point.
        var hitter = new Player(1, 0, Roster.Players[0].Stats);
        var face = new Skeleton(hitter.Stats.HeightMeters, models[0].Rest) { Hips = models[0].Hips() };
        float Most(FaceMove move, int ticks, Mood mood)
        {
            float top = 0;
            for (int t = 0; t < ticks; t++)
            {
                face.Update(hitter, new Vector3(0, 2, 5), Match.TickSeconds, mood);
                top = Math.Max(top, face.Face.Amounts[(int)move]);
            }
            return top;
        }
        bool blinks = Most(FaceMove.Blink, 1200, Mood.Playing) > 0.95f, calm = face.Face.Amounts[(int)FaceMove.Grit] < 0.05f;
        hitter.Pose = Pose.Swing;
        bool grits = Most(FaceMove.Grit, 60, Mood.Playing) > 0.5f;
        hitter.Pose = Pose.Ready;
        bool smiles = Most(FaceMove.Smile, 600, Mood.Happy) > 0.6f || Most(FaceMove.Open, 600, Mood.Happy) > 0.6f;
        check(blinks && calm && grits && smiles, $"faces blink ({blinks}), stay calm ({calm}), show effort ({grits}) and joy ({smiles})");

        party.Still = true;
        for (int t = 0; t < 240; t++) party.Update(winner, new Vector3(0, 1, -5), Match.TickSeconds, Mood.Relaxed);
        Vector3 before = party[Bone.Head];
        float moved = 0;
        for (int t = 0; t < 480; t++)
        {
            party.Update(winner, new Vector3(0, 1, -5), Match.TickSeconds, Mood.Relaxed);
            moved = Math.Max(moved, Vector3.Distance(before, party[Bone.Head]));
        }
        check(moved < 0.0005f, $"a player being looked at up close stands still (moves {moved * 1000:0.0} mm)");

        // Walk and run in a straight line, sideways and backwards. A foot on the sand must not slide.
        float slide = 0;
        string slideAt = "";
        var strides = new System.Collections.Generic.Dictionary<string, float>();
        foreach (PlayerCard card in Roster.Players.Take(6))
            foreach ((float x, float z) in new[] { (0f, 1.4f), (0f, 3f), (0f, 5f), (2f, 0f), (-4.5f, 0f), (0f, -2.5f), (3f, 3f) })
            {
                var runner = new Player(0, 0, card.Stats);
                var body = new Skeleton(card.Stats.HeightMeters, Load(card.Id).Rest);
                float slid = 0, down = 0;
                int steps = 0;
                bool was = true;
                for (int t = 0; t < 480; t++)
                {
                    runner.Velocity = new Vector2(x, z) * Math.Min(1, t / 30f);
                    runner.Position += new Vector3(runner.Velocity.X, 0, runner.Velocity.Y) * Match.TickSeconds;
                    // The sole, because the ankle rolls forward over a foot that stays put.
                    float ankle = Load(card.Id).Rest[(int)Bone.FootL].Y;
                    Vector3 Sole() => body[Bone.FootL] - Vector3.Transform(new Vector3(0, ankle, 0), body.Rotations[(int)Bone.FootL]);
                    Vector3 was0 = Sole();
                    // Someone running on past the ball would turn around, so it stays ahead.
                    body.Update(runner, runner.Position + new Vector3(0, 1, 12), Match.TickSeconds);
                    if (t < 120) continue;
                    if (was && body.Steps.Left.Planted && Math.Abs(body.Steps.Left.Pitch) < 0.03f)
                    {
                        Vector3 went = Sole() - was0;
                        slid += new Vector2(went.X, went.Z).Length();
                        down += Match.TickSeconds;
                    }
                    if (was && !body.Steps.Left.Planted) steps++;
                    was = body.Steps.Left.Planted;
                }
                if (down > 0.1f && slid / down > slide) (slide, slideAt) = (slid / down, $"{card.Id} going {x}, {z}");
                if (x == 0 && z == 5) strides[card.Id] = steps / 3f;
            }
        check(slide < 0.12f, $"feet don't slide while they're on the sand (at most {slide * 100:0} cm a second, {slideAt})");
        check(strides["Kai"] > strides["Marcus"] * 1.05f, $"small players take quicker steps ({string.Join(", ", strides.Select(s => $"{s.Key} {s.Value * 120:0}"))} a minute)");
    }
}
