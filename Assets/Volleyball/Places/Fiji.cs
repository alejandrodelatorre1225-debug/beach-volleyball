using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Volleyball.Core;
using static Volleyball.Places.Shapes;

namespace Volleyball.Places
{
    /// <summary>
    /// A beach in Fiji: pale coral sand around a bay, a turquoise lagoon inside a reef, green islands, and a village under the palms.
    /// The camera behind the court looks out to sea. The camera at the side looks at the village, with the sea on the right.
    /// </summary>
    static class Fiji
    {
        public const float SeaLevel = -0.55f;
        public static readonly Paint
            Sand = new Paint { Picture = "sand", Bumps = 1, Prints = true, Shine = 0.05f },
            Turf = new Paint { Picture = "grass", Bumps = 1, Tint = new Vector3(0.86f, 0.92f, 0.62f) },
            Forest = new Paint { Picture = "treetops", Bumps = 1 },
            Thatch = new Paint { Picture = "thatch", Bumps = 1 },
            Wood = new Paint { Picture = "planks", Bumps = 1 },
            Rock = new Paint { Picture = "rock", Bumps = 1, Tint = new Vector3(0.52f, 0.49f, 0.46f) },
            Cloth = new Paint { Tint = new Vector3(0.96f, 0.95f, 0.92f) },
            Gloss = new Paint { Shine = 0.65f };

        /// <summary>Where the sea meets the sand. The beach curves around a bay on the left, and the open sea wraps around on the right.</summary>
        static float ShoreAt(float x) => 25.5f + 2.2f * MathF.Sin(x * 0.055f + 0.6f) + 58 * Step(-34, -125, x) - 24 * Step(26, 90, x);

        /// <summary>Metres from the waterline, with the sea above 0.</summary>
        static float OutToSea(float x, float z) => (z - ShoreAt(x)) * 0.86f;

        public static float Height(float x, float z)
        {
            float outside = Math.Max(Math.Abs(x) - 9f, Math.Abs(z) - 13f);
            float rise = Step(0, 9, outside), dunes = Noise.Layered(x * 0.075f + 40, z * 0.075f + 40, 3, 11);
            float land = rise * (dunes - 0.30f) * 1.1f + Step(14, 34, -x) * 1.5f + Step(16, 40, -z) * 1.2f + Step(30, 60, x) * 0.8f;
            float sea = OutToSea(x, z);
            // The beach slopes to the water, and the lagoon floor carries on gently.
            float beach = Step(-10, 1.5f, sea);
            float height = Mix(land, SeaLevel - 0.03f, beach);
            return height - Math.Max(0, sea) * 0.055f - Step(4, 40, sea) * 1.4f;
        }

        static float ForestEdge(float x, float z) => -x - 24.5f - 3 * MathF.Sin(z * 0.16f) - 2 * MathF.Sin(z * 0.37f + 1) - 4 * Step(8, 22, z);

        public static Scenery Build()
        {
            var place = new Scenery
            {
                Sky = "sky_beach",
                Sun = Vector3.Normalize(new Vector3(0.42f, 0.66f, -0.40f)), SunColor = new Vector3(1f, 0.945f, 0.82f), SunPower = 1.75f,
                Above = new Vector3(0.44f, 0.62f, 0.86f), Around = new Vector3(0.56f, 0.62f, 0.62f), Below = new Vector3(0.52f, 0.44f, 0.32f),
                Fog = new Vector3(0.68f, 0.87f, 0.95f), FogFrom = 55, FogTo = 900, Saturation = 30, Contrast = 12
            };
            var b = new Builder(12);

            Vector3 SandTint(float x, float z)
            {
                // Sand is darker where waves have wet it, and in patches.
                float sea = OutToSea(x, z), wet = Step(-4.2f, -1.2f, sea + (Noise.Smooth(x * 0.3f, z * 0.3f, 4) - 0.5f) * 1.6f);
                float patch = 0.95f + 0.08f * Noise.Layered(x * 0.06f, z * 0.06f, 3, 71);
                return Vector3.Lerp(new Vector3(1.0f, 1.03f, 1.10f) * patch, new Vector3(0.66f, 0.62f, 0.58f), wet);
            }
            // Finer where the camera is close, and only where there's something to see.
            Add(place, "Sand", Sand, Land(Height, new Vector2(-62, -44), new Vector2(62, 56), 124, 100, 3, SandTint));
            Add(place, "Far sand", Sand, Land(Height, new Vector2(-190, -44), new Vector2(-62, 110), 48, 58, 3, SandTint));
            Add(place, "Far sand", Sand, Land(Height, new Vector2(62, -60), new Vector2(150, 40), 30, 34, 3, SandTint));
            Add(place, "Undergrowth", Turf, Trim(Land(Height, new Vector2(-120, -44), new Vector2(-18, 74), 68, 78, 3, (x, z) => Gray(0.62f + 0.42f * Noise.Layered(x * 0.12f, z * 0.12f, 3, 9)),
                null, 0.05f), p => Math.Min(ForestEdge(p.X, p.Z), -9 - OutToSea(p.X, p.Z))));

            Palms(b);
            Undergrowth(b);
            Village(b);
            Shore(b);
            Hills(place);
            place.Water = Lagoon();
            b.Finish(place);
            return place;
        }

        static void Add(Scenery place, string name, Paint paint, MeshData shape, bool shadow = false) =>
            place.Pieces.Add(new Piece { Name = name, Paint = paint, Shape = shape, Shadow = shadow });

        static Vector3 On(float x, float z) => new Vector3(x, Height(x, z), z);

        static void Palms(Builder b)
        {
            var spots = new List<Vector2>();
            bool Free(Vector2 p, float room) => !spots.Exists(s => Vector2.Distance(s, p) < room);
            void Plant(float x, float z, float height, float lean, float toward)
            {
                spots.Add(new Vector2(x, z));
                Plants.Palm(b, On(x, z), height, lean, toward);
            }
            // A few leaning over the sand, placed by hand to frame the view from behind and throw shade near the court.
            Plant(-13.2f, 11.5f, 7.6f, 3.4f, 0.9f);
            Plant(-15.5f, 16.8f, 9.0f, 4.2f, 1.2f);
            Plant(-14.4f, 2.5f, 8.2f, 2.2f, 0.4f);
            Plant(-14.8f, -8.5f, 7.6f, 2.2f, -0.5f);
            Plant(15.8f, 17.2f, 8.6f, 4.4f, 1.9f);
            Plant(18.6f, 14.6f, 7.2f, 2.4f, 2.4f);
            Plant(22.5f, 19.0f, 9.4f, 3.6f, 1.5f);
            Plant(13.5f, -20.5f, 8.4f, 2.4f, 0.9f);
            Plant(-12.5f, -19.0f, 8.8f, 1.8f, 1.9f);
            for (int tries = 0; tries < 900 && spots.Count < 62; tries++)
            {
                var p = new Vector2(-b.Range(16, 72), b.Range(-34, 44));
                // The village has its own clearing.
                if (OutToSea(p.X, p.Y) > -8 || !Free(p, p.X > -30 ? 3.6f : 4.6f) || p.X > -31 && p.X < -17 && (Math.Abs(p.Y + 5.5f) < 4.2f || Math.Abs(p.Y - 6.5f) < 4.2f)) continue;
                Plant(p.X, p.Y, b.Range(6.5f, 11), b.Range(0.6f, 3.4f), b.Range(-0.9f, 0.9f));
            }
            for (int i = 0; i < 48; i++)
            {
                // Along the far side of the bay, and behind both cameras.
                bool bay = i < 18, back = i >= 30;
                float x = bay ? b.Range(-165, -72) : back ? b.Range(-14, 62) : b.Range(27, 60), z = bay ? ShoreAt(x) - b.Range(9, 24) : back ? b.Range(-42, -24) : b.Range(-22, ShoreAt(x) - 9);
                if (!Free(new Vector2(x, z), 4) || OutToSea(x, z) > -7) continue;
                Plant(x, z, b.Range(7, 11), b.Range(0.5f, 3), b.Range(0, 6));
            }
        }

        static void Undergrowth(Builder b)
        {
            for (int i = 0; i < 620; i++)
            {
                float z = b.Range(-38, 46), x = -b.Range(18, 58), edge = ForestEdge(x, z);
                if (edge < -1.2f || OutToSea(x, z) > -8 || x > -31 && x < -18 && (Math.Abs(z + 5.5f) < 3.4f || Math.Abs(z - 6.5f) < 3.4f)) continue;
                Vector3 at = On(x, z);
                double kind = b.Random.NextDouble();
                if (edge < 1.6f) Plants.Grass(b, Plants.DuneGrass, at, b.Range(0.5f, 1.0f));
                else if (kind < 0.30) Plants.Shrub(b, Plants.Hibiscus, at, b.Range(1.0f, 1.9f));
                else if (kind < 0.58) Plants.Shrub(b, Plants.Bush, at, b.Range(1.0f, 2.6f), 18);
                else if (kind < 0.70) Plants.Rosette(b, Plants.Banana, at, 8, b.Range(1.8f, 2.6f), 0.62f, 1.15f, 1.3f, b.Range(0.8f, 1.8f));
                else if (kind < 0.86) Plants.Rosette(b, Plants.Fern, at, 11, b.Range(1.0f, 1.5f), 0.48f, 0.9f, 1.4f);
                else Plants.Grass(b, Plants.Tuft, at, b.Range(0.5f, 1.0f));
            }
            // Bushes close the view behind the cameras.
            for (int i = 0; i < 90; i++)
            {
                float x = b.Range(-16, 60), z = b.Range(-43, -26);
                if (i % 3 == 0) (x, z) = (b.Range(34, 60), b.Range(-30, 8));
                if (OutToSea(x, z) > -8) continue;
                if (i % 4 == 0) Plants.Shrub(b, Plants.Hibiscus, On(x, z), b.Range(1.0f, 1.9f));
                else if (i % 4 == 1) Plants.Rosette(b, Plants.Banana, On(x, z), 8, b.Range(1.8f, 2.6f), 0.62f, 1.15f, 1.3f, b.Range(0.8f, 1.8f));
                else Plants.Shrub(b, Plants.Bush, On(x, z), b.Range(1.2f, 2.8f), 18);
            }
            // Grass on the low dunes in view of both cameras.
            for (int i = 0; i < 150; i++)
            {
                float x = b.Random.Next(3) == 0 ? b.Range(24, 46) : -b.Range(11, 26), z = b.Range(-26, 22);
                float clump = Noise.Smooth(x * 0.22f, z * 0.22f, 14);
                if (clump < 0.54f || OutToSea(x, z) > -7) continue;
                for (int k = 0; k < 3; k++) Plants.Grass(b, Plants.DuneGrass, On(x + b.Range(-0.7f, 0.7f), z + b.Range(-0.7f, 0.7f)), b.Range(0.4f, 0.9f));
            }
        }

        static void Village(Builder b)
        {
            Bure(b, On(-23.5f, -5.5f), 5.2f, 1.57f);
            Bure(b, On(-25f, 6.5f), 6.0f, 1.45f);
            Bure(b, On(-36f, 20f), 5.2f, 1.1f);
            Bure(b, On(-37f, -16f), 5.6f, 1.8f);

            Shade(b, On(-12.6f, 7.2f), 0.2f, new Vector3(0.10f, 0.55f, 0.66f));
            Shade(b, On(-13.4f, -2.6f), -0.1f, new Vector3(0.95f, 0.42f, 0.28f));
            Shade(b, On(14.6f, 13.8f), 2.9f, new Vector3(0.98f, 0.72f, 0.20f));

            // Surfboards stuck in the sand, in front of the first hut.
            var boards = new[] { new Vector3(0.95f, 0.36f, 0.26f), new Vector3(0.98f, 0.80f, 0.28f), new Vector3(0.12f, 0.62f, 0.72f), new Vector3(0.95f, 0.94f, 0.90f) };
            for (int i = 0; i < boards.Length; i++) Surfboard(b, On(-17.6f - 0.15f * i, 0.4f + i * 0.72f), boards[i], b.Range(-0.12f, 0.12f), i);

            // A net of flags between two palms.
            var flags = new[] { new Vector3(0.95f, 0.30f, 0.28f), new Vector3(0.98f, 0.76f, 0.22f), new Vector3(0.14f, 0.62f, 0.70f), new Vector3(0.96f, 0.95f, 0.92f) };
            Vector3 from = On(-14.0f, 3.0f) + new Vector3(0, 3.6f, 0), to = On(-13.4f, 11.3f) + new Vector3(0, 3.4f, 0);
            var rope = new List<Vector3>();
            for (int i = 0; i <= 20; i++)
            {
                float t = i / 20f;
                rope.Add(Vector3.Lerp(from, to, t) - new Vector3(0, 0.9f * 4 * t * (1 - t), 0));
            }
            Tube(b.At(Cloth, from), rope, _ => 0.012f, 4, 1);
            for (int i = 0; i < 20; i++)
            {
                MeshData mesh = b.At(Flag, from);
                Vector3 a = rope[i], c = rope[i + 1], tip = (a + c) / 2 - new Vector3(0, 0.36f, 0), color = flags[i % 4];
                int first = mesh.Add(Vector3.Lerp(a, c, 0.12f), Vector3.UnitX, Vector2.Zero, color);
                mesh.Add(Vector3.Lerp(a, c, 0.88f), Vector3.UnitX, Vector2.Zero, color);
                mesh.Add(tip, Vector3.UnitX, Vector2.Zero, color, 0.8f);
                mesh.Triangle(first, first + 1, first + 2);
            }
        }

        static readonly Paint Flag = new Paint { Cut = true, Glow = 0.5f, Wind = 0.12f };

        /// <summary>A Fijian house: a steep thatched roof over woven walls, on a low stone base.</summary>
        static void Bure(Builder b, Vector3 at, float size, float turn)
        {
            float wide = size, deep = size * 0.72f, wall = 2.1f, over = 0.75f, high = size * 0.62f;
            Quaternion spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
            Vector3 To(float x, float y, float z) => at + Vector3.Transform(new Vector3(x, y, z), spin);
            Box(b.At(Rock, at), To(0, 0.05f, 0), new Vector3(wide + 0.9f, 0.7f, deep + 0.9f), 2, Gray(1.3f), turn);
            Box(b.At(Wood, at), To(0, 0.4f + wall / 2, 0), new Vector3(wide, wall, deep), 1.6f, new Vector3(1.05f, 0.92f, 0.74f), turn);
            // The door faces along +Z before turning, with a window each side.
            MeshData dark = b.At(Shadow, at, false);
            foreach ((float x, float y, float w, float h) in new[] { (0f, 0.4f, 1.1f, 1.8f), (-wide * 0.33f, 1.2f, 0.8f, 0.75f), (wide * 0.33f, 1.2f, 0.8f, 0.75f) })
            {
                Vector3 right = Vector3.Transform(Vector3.UnitX, spin), front = Vector3.Transform(Vector3.UnitZ, spin);
                Card(dark, To(x - w / 2, y, deep / 2 + 0.02f), right * w, Vector3.UnitY * h, null, null, front);
                for (int s = -1; s <= 1; s += 2) Box(b.At(Wood, at), To(x + s * (w / 2 + 0.05f), y + h / 2, deep / 2 + 0.05f), new Vector3(0.10f, h + 0.1f, 0.10f), 1, Gray(0.8f), turn);
                Box(b.At(Wood, at), To(x, y + h + 0.05f, deep / 2 + 0.05f), new Vector3(w + 0.3f, 0.10f, 0.12f), 1, Gray(0.8f), turn);
            }
            // Porch posts and the roof.
            for (int i = 0; i < 4; i++)
            {
                Vector3 post = To((i / 3f - 0.5f) * (wide + over), 0, deep / 2 + over);
                Tube(b.At(Wood, at), post, post + new Vector3(0, 0.35f + wall, 0), 0.07f, 7, 1, Gray(0.85f));
            }
            MeshData roof = b.At(Thatch, at);
            float eave = 0.28f + wall, ex = wide / 2 + over, ez = deep / 2 + over * 1.35f, ridge = (wide - deep) / 2 + 0.35f;
            Vector3 A = To(-ridge, eave + high, 0), B = To(ridge, eave + high, 0);
            Vector3[] corner = { To(-ex, eave, ez), To(ex, eave, ez), To(ex, eave, -ez), To(-ex, eave, -ez) };
            void Slope(Vector3 p, Vector3 q, Vector3 r, Vector3 s, float light)
            {
                Vector3 normal = Vector3.Normalize(Vector3.Cross(q - p, r - p));
                if (normal.Y < 0) normal = -normal;
                float w = Vector3.Distance(p, q) / 1.5f, h = Vector3.Distance((p + q) / 2, (r + s) / 2) / 1.5f, inset = (w - Vector3.Distance(r, s) / 1.5f) / 2;
                int first = roof.Add(p, normal, new Vector2(0, 0), Gray(light * 0.92f));
                roof.Add(q, normal, new Vector2(w, 0), Gray(light * 0.92f));
                roof.Add(r, normal, new Vector2(w - inset, h), Gray(light * 1.05f));
                roof.Add(s, normal, new Vector2(inset, h), Gray(light * 1.05f));
                roof.Quad(first, first + 1, first + 2, first + 3);
                // A thick, shaggy edge.
                Vector3 outward = Vector3.Normalize(new Vector3(normal.X, 0, normal.Z)), drop = new Vector3(0, -0.24f, 0);
                first = roof.Add(p, outward, new Vector2(0, 0.35f), Gray(0.85f));
                roof.Add(q, outward, new Vector2(w, 0.35f), Gray(0.85f));
                roof.Add(q + drop, outward, new Vector2(w, 0.17f), Gray(0.55f));
                roof.Add(p + drop, outward, new Vector2(0, 0.17f), Gray(0.55f));
                roof.Quad(first, first + 1, first + 2, first + 3);
            }
            Slope(corner[0], corner[1], B, A, 1);
            Slope(corner[2], corner[3], A, B, 1);
            Slope(corner[1], corner[2], B, B, 1);
            Slope(corner[3], corner[0], A, A, 1);
            Tube(roof, A + new Vector3(0, 0.03f, 0), B + new Vector3(0, 0.03f, 0), 0.16f, 7, 1.2f, Gray(0.9f));
            // Underneath the eaves it's dark.
            int under = dark.Points.Count;
            foreach (Vector3 c in corner) dark.Add(c + new Vector3(0, -0.02f, 0), -Vector3.UnitY, Vector2.Zero, Gray(4));
            dark.Quad(under, under + 1, under + 2, under + 3);
        }

        static readonly Paint Shadow = new Paint { Tint = new Vector3(0.045f, 0.035f, 0.03f) };

        /// <summary>A thatched umbrella with two loungers and towels under it.</summary>
        static void Shade(Builder b, Vector3 at, float turn, Vector3 towel)
        {
            Tube(b.At(Wood, at), at - new Vector3(0, 0.2f, 0), at + new Vector3(0, 2.75f, 0), 0.055f, 8, 1, Gray(0.85f));
            Cone(b.At(Thatch, at), at + new Vector3(0, 3.05f, 0), 1.75f, 0.85f, 18, 1.4f, 0, null, 0.05f);
            Cone(b.At(Thatch, at), at + new Vector3(0, 3.18f, 0), 0.75f, 0.42f, 14, 1.4f, 0.2f, Gray(1.08f), 0.05f);
            Quaternion spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 To(float x, float y, float z) => at + Vector3.Transform(new Vector3(x, y, z), spin);
                Box(b.At(Wood, at), To(0.2f, 0.30f, s * 0.85f), new Vector3(1.35f, 0.07f, 0.62f), 1, Gray(1.1f), turn);
                Box(b.At(Cloth, at), To(0.2f, 0.37f, s * 0.85f), new Vector3(1.33f, 0.07f, 0.58f), 1, null, turn);
                Box(b.At(Cloth, at), To(0.45f, 0.41f, s * 0.85f), new Vector3(0.62f, 0.02f, 0.60f), 1, towel * 1.04f, turn);
                var back = new MeshData();
                Box(back, new Vector3(-0.32f, 0, 0), new Vector3(0.68f, 0.07f, 0.60f), 1);
                Quaternion lean = spin * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -0.75f);
                for (int i = 0; i < back.Points.Count; i++)
                {
                    back.Points[i] = Vector3.Transform(back.Points[i], lean);
                    back.Normals[i] = Vector3.Transform(back.Normals[i], lean);
                }
                b.At(Cloth, at).Append(back, To(-0.46f, 0.37f, s * 0.85f));
                for (int i = 0; i < 4; i++) Tube(b.At(Wood, at), To(i < 2 ? -0.40f : 0.80f, -0.1f, s * 0.85f + (i % 2 - 0.5f) * 0.5f), To(i < 2 ? -0.40f : 0.80f, 0.3f, s * 0.85f + (i % 2 - 0.5f) * 0.5f), 0.028f, 5, 1);
            }
        }

        static void Surfboard(Builder b, Vector3 at, Vector3 color, float lean, int seed)
        {
            MeshData mesh = b.At(Gloss, at);
            const int rows = 14, columns = 9;
            for (int face = -1; face <= 1; face += 2)
            {
                int first = mesh.Points.Count;
                for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    float t = r / (rows - 1f), s = c / (columns - 1f) * 2 - 1;
                    float half = 0.265f * MathF.Pow(MathF.Sin(MathF.PI * Math.Clamp(t * 0.93f + 0.05f, 0, 1)), 0.55f);
                    float thick = 0.035f * MathF.Sqrt(Math.Max(0, 1 - s * s)) * MathF.Sin(MathF.PI * Math.Clamp(t, 0.03f, 0.97f));
                    var p = new Vector3(face * thick - 0.10f * t * t + t * 0.35f, t * 2.05f - 0.3f, s * half + lean * t);
                    bool stripe = Math.Abs(s) < 0.12f || seed % 2 == 0 && t > 0.70f && t < 0.78f;
                    mesh.Add(at + p, Vector3.Normalize(new Vector3(face, 0.1f, s * 0.6f)), Vector2.Zero, stripe ? new Vector3(0.97f) : color);
                }
                mesh.Sheet(first, columns, rows);
            }
        }

        static void Shore(Builder b)
        {
            Canoe(b, On(-9.6f, 18.4f) + new Vector3(0, -0.06f, 0), 0.55f);
            // A driftwood log, some coconuts, and black volcanic rocks where the beach ends.
            var log = new List<Vector3>();
            for (int i = 0; i <= 8; i++) log.Add(On(9.4f + i * 0.42f, 18.8f + 0.5f * MathF.Sin(i * 0.5f)) + new Vector3(0, 0.12f + 0.05f * MathF.Sin(i * 1.3f), 0));
            Tube(b.At(Plants.PalmBark, log[0]), log, t => 0.17f - 0.07f * t, 9, 1.5f, _ => new Vector3(1.25f, 1.2f, 1.15f));
            for (int i = 0; i < 9; i++)
            {
                float x = i < 6 ? -b.Range(11, 17) : b.Range(12, 20), z = i < 6 ? b.Range(-6, 17) : b.Range(14.5f, 19);
                Ball(b.At(Plants.Coconut, On(x, z)), On(x, z) + new Vector3(0, 0.07f, 0), new Vector3(0.12f, 0.11f, 0.14f), 6, 1, new Vector3(1.25f, 0.95f, 0.8f), 0, 0, i);
            }
            for (int i = 0; i < 46; i++)
            {
                bool right = i % 3 == 0;
                float x = right ? b.Range(30, 52) : -b.Range(52, 112), z = ShoreAt(x) + b.Range(-3, 9);
                float size = b.Range(0.4f, 1.9f);
                var at = new Vector3(x, Math.Max(Height(x, z), SeaLevel - 0.6f) + size * 0.12f, z);
                Ball(b.At(Rock, at), at, new Vector3(size, size * b.Range(0.5f, 0.8f), size * b.Range(0.7f, 1.1f)), 8, 2.2f, Gray(b.Range(0.8f, 1.15f)), 0.5f, i + 3, b.Range(0, 6));
            }
        }

        /// <summary>An outrigger canoe pulled up on the sand.</summary>
        static void Canoe(Builder b, Vector3 at, float turn)
        {
            var hull = new MeshData();
            const int rows = 18, columns = 9;
            for (int side = 0; side < 2; side++)
            {
                int first = hull.Points.Count;
                for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    float t = r / (rows - 1f) * 2 - 1, a = c / (columns - 1f) * MathF.PI, end = 1 - MathF.Pow(Math.Abs(t), 2.6f);
                    float wide = 0.34f * MathF.Pow(end, 0.6f) - side * 0.03f, deep = 0.50f - side * 0.04f, sheer = 0.28f * t * t;
                    var p = new Vector3(t * 2.7f, 0.5f + sheer - MathF.Sin(a) * deep * (0.35f + 0.65f * MathF.Pow(end, 0.4f)), MathF.Cos(a) * wide);
                    Vector3 normal = Vector3.Normalize(new Vector3(t * 0.25f, -MathF.Sin(a), MathF.Cos(a))) * (side == 0 ? 1 : -1);
                    bool band = side == 0 && (c == 0 || c == columns - 1);
                    hull.Add(p, normal, new Vector2(t * 2.7f, a), side == 1 ? new Vector3(0.50f, 0.34f, 0.20f) : band ? new Vector3(0.96f, 0.90f, 0.75f) : new Vector3(0.10f, 0.46f, 0.52f));
                }
                hull.Sheet(first, columns, rows);
            }
            b.At(Gloss, at).Append(hull, at, turn);
            Quaternion spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
            Vector3 To(float x, float y, float z) => at + Vector3.Transform(new Vector3(x, y, z), spin);
            var floater = new List<Vector3>();
            for (int i = 0; i <= 8; i++) floater.Add(To((i / 8f - 0.5f) * 3.4f, 0.10f + 0.22f * MathF.Pow(Math.Abs(i / 4f - 1), 3), 1.45f));
            Tube(b.At(Wood, at), floater, t => 0.10f * MathF.Pow(MathF.Sin(MathF.PI * Math.Clamp(t, 0.04f, 0.96f)), 0.4f), 8, 1, _ => Gray(1.1f));
            foreach (float x in new[] { -0.9f, 0.9f })
            {
                var arm = new List<Vector3>();
                for (int i = 0; i <= 7; i++) arm.Add(To(x, 0.60f + 0.16f * MathF.Sin(i / 7f * MathF.PI) - 0.45f * MathF.Pow(i / 7f, 3), -0.35f + i / 7f * 1.8f));
                Tube(b.At(Wood, at), arm, _ => 0.035f, 6, 1, _ => Gray(0.95f));
            }
            foreach (float x in new[] { -1.5f, 0f, 1.5f }) Box(b.At(Wood, at), To(x, 0.56f, 0), new Vector3(0.24f, 0.04f, 0.56f), 1, Gray(1.1f), turn);
        }

        /// <summary>The green hills behind the village, and islands out past the reef.</summary>
        static void Hills(Scenery place)
        {
            float Ridge(float x, float z, float seed) => 1 - Math.Abs(Noise.Layered(x * 0.012f + seed, z * 0.012f, 4, 33) - 0.5f) * 3.2f;
            float Inland(float x, float z)
            {
                float back = Step(-72, -185, x) * Step(80, 12, z - 45 * Step(-90, -200, x));
                return -2.5f + back * (34 + 38 * Ridge(x, z, 0)) + Noise.Layered(x * 0.09f, z * 0.09f, 3, 8) * 5 * back;
            }
            Add(place, "Hills", Forest, Land(Inland, new Vector2(-330, -190), new Vector2(-66, 130), 72, 80, 15, (x, z) => Vector3.Lerp(new Vector3(0.92f, 1.0f, 0.85f), new Vector3(1.55f, 1.40f, 1.0f), Step(30, 75, Inland(x, z)) * 0.7f), (x, z) => Inland(x, z) > -1.5f));

            Island(place, new Vector3(-150, 0, 420), 118, 78, 1);
            Island(place, new Vector3(58, 0, 520), 92, 52, 2);
            Island(place, new Vector3(205, 0, 400), 64, 30, 3);
            Island(place, new Vector3(-20, 0, 300), 24, 9, 4);
        }

        static void Island(Scenery place, Vector3 middle, float size, float high, int seed)
        {
            float Shape(float x, float z)
            {
                float dx = (x - middle.X) / size, dz = (z - middle.Z) / size, bend = Noise.Layered(x * 0.02f + seed * 7, z * 0.02f, 3, seed) - 0.5f;
                float d = MathF.Sqrt(dx * dx * 0.7f + dz * dz * 1.6f) + bend * 0.5f;
                float peak = MathF.Exp(-d * d * 5.5f), second = MathF.Exp(-((dx + 0.42f) * (dx + 0.42f) + dz * dz) * 16) * 0.5f, ridge = 1 - Math.Abs(Noise.Layered(x * 0.035f, z * 0.035f + seed, 4, seed + 20) - 0.5f) * 2.2f;
                return Math.Max(peak, second) * (0.45f + 0.62f * ridge) * high + Step(0.72f, 0.60f, d) * 1.6f - 1.4f;
            }
            var from = new Vector2(middle.X - size * 1.05f, middle.Z - size);
            var to = new Vector2(middle.X + size * 1.05f, middle.Z + size * 0.5f);
            Add(place, "Island", Forest, Land(Shape, from, to, 46, 34, 24, (x, z) =>
            {
                float h = Shape(x, z);
                // A ring of white sand at the bottom, forest above, and bare rock near the top.
                Vector3 green = Vector3.Lerp(new Vector3(0.95f, 1.05f, 0.85f), new Vector3(1.5f, 1.45f, 1.05f), Step(high * 0.4f, high * 0.9f, h) * 0.6f);
                return Vector3.Lerp(new Vector3(6.5f, 4.4f, 7.5f), green, Step(0.7f, 1.6f, h));
            }, (x, z) => Shape(x, z) > SeaLevel - 0.7f));
        }

        static Water Lagoon()
        {
            const float width = 420;
            var water = new Water { From = new Vector2(-210, 0), Width = width, Picture = new Vector4[Water.Size * Water.Size], Surface = new MeshData() };
            Parallel.For(0, Water.Size, row =>
            {
                for (int column = 0; column < Water.Size; column++)
                {
                    float x = water.From.X + (column + 0.5f) / Water.Size * width, z = water.From.Y + (row + 0.5f) / Water.Size * width;
                    float sea = OutToSea(x, z), depth = Math.Max(0, SeaLevel - Height(x, z));
                    float patches = Noise.Layered(x * 0.028f, z * 0.045f, 4, 61), coral = Noise.Layered(x * 0.10f, z * 0.13f, 4, 62);
                    // Pale over sand, then turquoise, then the dark blue of deep water beyond the reef.
                    Vector3 color = Vector3.Lerp(new Vector3(0.66f, 0.93f, 0.86f), new Vector3(0.20f, 0.80f, 0.79f), Step(0.05f, 1.1f, depth));
                    color = Vector3.Lerp(color, new Vector3(0.03f, 0.62f, 0.72f), Step(8, 60, sea));
                    color = Vector3.Lerp(color, new Vector3(0.42f, 0.90f, 0.84f), Step(0.54f, 0.66f, patches) * Step(10, 26, sea) * Step(140, 80, sea) * 0.75f);
                    color = Vector3.Lerp(color, new Vector3(0.06f, 0.36f, 0.38f), Step(0.56f, 0.66f, coral) * Step(16, 34, sea) * Step(0.62f, 0.46f, patches) * 0.62f);
                    float reef = sea + (patches - 0.5f) * 50;
                    color = Vector3.Lerp(color, new Vector3(0.16f, 0.52f, 0.46f), MathF.Exp(-MathF.Pow((reef - 138) / 12, 2)) * 0.7f);
                    color = Vector3.Lerp(color, new Vector3(0.012f, 0.22f, 0.50f), Step(142, 190, reef));
                    float surf = MathF.Exp(-MathF.Pow((reef - 150) / 4.5f, 2)) * Step(0.42f, 0.60f, coral);
                    color = Vector3.Lerp(color, new Vector3(0.94f, 0.98f, 0.98f), surf * 0.9f);
                    water.Picture[row * Water.Size + column] = new Vector4(color, Step(0, 0.55f, depth) * 0.94f);
                }
            });
            // Rows are close together near the beach, where waves are easy to see.
            const int columns = 90, rows = 66;
            for (int r = 0; r <= rows; r++)
            for (int c = 0; c <= columns; c++)
            {
                float t = r / (float)rows, s = c / (float)columns * 2 - 1;
                float x = 1100 * (0.075f * s + 0.925f * MathF.Pow(Math.Abs(s), 3.2f) * Math.Sign(s)), z = -6 + 76 * t + 1300 * MathF.Pow(t, 4.5f);
                water.Surface.Add(new Vector3(x, SeaLevel, z), Vector3.UnitY, Vector2.Zero, Vector3.One);
            }
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                int i = r * (columns + 1) + c;
                Vector3 middle = (water.Surface.Points[i] + water.Surface.Points[i + columns + 2]) / 2;
                if (OutToSea(middle.X, middle.Z) < -6 && middle.X > -200) continue;
                water.Surface.Quad(i, i + columns + 1, i + columns + 2, i + 1);
            }
            return water;
        }
    }
}
