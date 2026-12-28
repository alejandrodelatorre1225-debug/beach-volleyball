using System;
using System.Collections.Generic;
using System.Numerics;
using static Volleyball.Places.Shapes;

namespace Volleyball.Places
{
    /// <summary>
    /// A sand court on a college lawn in early autumn: brick halls with white trim, a clock tower, oaks turning gold and paths between them.
    /// The camera behind the court looks across the lawn at the main hall. The camera at the side looks at the bleachers and the library.
    /// </summary>
    static class Campus
    {
        const float Lawn = 0.06f, PitX = 10.5f, PitZ = 14.5f;

        static readonly Paint
            Sand = new Paint { Picture = "sand", Bumps = 1, Prints = true, Shine = 0.05f, Tint = new Vector3(0.93f, 0.92f, 0.90f) },
            Grass = new Paint { Picture = "grass", Bumps = 1, Tint = new Vector3(1.15f, 1.12f, 0.95f) },
            Brick = new Paint { Picture = "brick", Bumps = 0.8f },
            Pavers = new Paint { Picture = "pavers", Bumps = 0.8f },
            Slate = new Paint { Picture = "roof", Bumps = 1 },
            Stone = new Paint { Tint = new Vector3(0.93f, 0.91f, 0.86f), Shine = 0.1f },
            Metal = new Paint { Tint = new Vector3(0.16f, 0.17f, 0.19f), Shine = 0.5f },
            Silver = new Paint { Tint = new Vector3(0.72f, 0.74f, 0.77f), Shine = 0.6f },
            Copper = new Paint { Tint = new Vector3(0.40f, 0.62f, 0.55f), Shine = 0.25f },
            Timber = new Paint { Picture = "planks", Bumps = 1 },
            Window = new Paint { Picture = "window", Shine = 0.55f },
            Door = new Paint { Picture = "door", Shine = 0.2f },
            Banner = new Paint { Picture = "banner", Cut = true, Glow = 0.25f, Wind = 0.05f },
            Clock = new Paint { Picture = "clock", Cut = true },
            Woods = new Paint { Picture = "treetops", Bumps = 1 },
            Plastic = new Paint { Shine = 0.4f };

        static readonly Vector3 Navy = new Vector3(0.09f, 0.25f, 0.43f), Gold = new Vector3(0.95f, 0.70f, 0.20f);

        public static Scenery Build()
        {
            var place = new Scenery
            {
                Sky = "sky_campus",
                Sun = Vector3.Normalize(new Vector3(0.62f, 0.60f, -0.50f)), SunColor = new Vector3(1f, 0.92f, 0.76f), SunPower = 1.75f,
                Above = new Vector3(0.44f, 0.60f, 0.86f), Around = new Vector3(0.54f, 0.58f, 0.60f), Below = new Vector3(0.36f, 0.38f, 0.26f),
                Fog = new Vector3(0.80f, 0.88f, 0.94f), FogFrom = 60, FogTo = 620, Wind = 0.6f, Saturation = 24, Contrast = 10,
                Lines = new Vector3(0.10f, 0.26f, 0.60f), Tape = new Vector3(0.96f, 0.96f, 0.94f), Posts = new Vector3(0.09f, 0.22f, 0.42f)
            };
            var b = new Builder(5);
            Ground(place, b);
            // The main hall with its tower at the far end, the library on the left, and more halls around the lawn.
            MainHall(b);
            Hall(b, new Vector3(-43, Lawn, 2), 46, 15, 3, MathF.PI / 2, true);
            Hall(b, new Vector3(-40, Lawn, 52), 26, 14, 3, MathF.PI / 4 + 0.35f, false);
            Hall(b, new Vector3(47, Lawn, 26), 40, 15, 3, -MathF.PI / 2, true);
            Hall(b, new Vector3(4, Lawn, -52), 50, 15, 3, MathF.PI * 0, true);
            Trees(b);
            Paths(b);
            CourtSide(b);
            Beyond(place, b);
            b.Finish(place);
            return place;
        }

        static void Add(Scenery place, string name, Paint paint, MeshData shape) => place.Pieces.Add(new Piece { Name = name, Paint = paint, Shape = shape });

        static bool Pit(float x, float z) => Math.Abs(x) < PitX && Math.Abs(z) < PitZ;

        static void Ground(Scenery place, Builder b)
        {
            Add(place, "Sand", Sand, Land((x, z) => -0.10f * Step(-0.8f, 0, Math.Max(Math.Abs(x) - PitX, Math.Abs(z) - PitZ)), new Vector2(-PitX, -PitZ), new Vector2(PitX, PitZ), 22, 30, 3,
                (x, z) => Gray((0.97f + 0.06f * Noise.Layered(x * 0.2f, z * 0.2f, 3, 7)) * (1 - 0.35f * Step(-0.5f, 0, Math.Max(Math.Abs(x) - PitX, Math.Abs(z) - PitZ))))));
            // Mown in stripes. Fallen leaves gather in warmer patches.
            Vector3 Mown(float x, float z)
            {
                float stripe = MathF.Sin((x + z) * 0.74f) > 0 ? 1.06f : 0.90f, far = Step(60, 110, MathF.Sqrt(x * x + z * z));
                float dry = Step(0.52f, 0.75f, Noise.Layered(x * 0.07f, z * 0.07f, 3, 15));
                return Vector3.Lerp(Gray(Mix(stripe, 0.95f, far)), new Vector3(1.35f, 1.08f, 0.85f), dry * 0.35f) * (0.92f + 0.14f * Noise.Layered(x * 0.25f, z * 0.25f, 2, 4));
            }
            foreach ((float x1, float z1, float x2, float z2) in new[] { (-130f, -130f, -PitX, 130f), (PitX, -130f, 130f, 130f), (-PitX, PitZ, PitX, 130f), (-PitX, -130f, PitX, -PitZ) })
                Add(place, "Lawn", Grass, Land((x, z) => Lawn, new Vector2(x1, z1), new Vector2(x2, z2), (int)((x2 - x1) / 1.9f), (int)((z2 - z1) / 1.9f), 2.6f, Mown));
            // Timber around the sand.
            foreach (int s in new[] { -1, 1 })
            {
                Box(b.At(Timber, Vector3.Zero), new Vector3(s * (PitX + 0.12f), 0.05f, 0), new Vector3(0.26f, 0.26f, PitZ * 2 + 0.5f), 1.2f, new Vector3(1.15f, 1.05f, 0.9f));
                Box(b.At(Timber, Vector3.Zero), new Vector3(0, 0.05f, s * (PitZ + 0.12f)), new Vector3(PitX * 2 + 0.5f, 0.26f, 0.26f), 1.2f, new Vector3(1.15f, 1.05f, 0.9f));
            }
        }

        // ---------------------------------------------------------------- buildings

        const float Floor = 3.9f;

        /// <summary>A brick hall with rows of windows, white stone bands and a slate roof. Its front faces +Z before turning.</summary>
        static void Hall(Builder b, Vector3 at, float wide, float deep, int floors, float turn, bool door)
        {
            Quaternion spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
            Vector3 To(float x, float y, float z) => at + Vector3.Transform(new Vector3(x, y, z), spin);
            Vector3 Way(float x, float y, float z) => Vector3.Transform(new Vector3(x, y, z), spin);
            float high = 0.9f + floors * Floor;
            Box(b.At(Brick, at), To(0, high / 2 + 0.4f, 0), new Vector3(wide, high - 0.8f, deep), 2.4f, null, turn);
            Box(b.At(Stone, at), To(0, 0.4f, 0), new Vector3(wide + 0.3f, 1.0f, deep + 0.3f), 1, Gray(0.92f), turn);
            Box(b.At(Stone, at), To(0, 0.9f + Floor, 0), new Vector3(wide + 0.16f, 0.26f, deep + 0.16f), 1, null, turn);
            Box(b.At(Stone, at), To(0, high - 0.1f, 0), new Vector3(wide + 0.5f, 0.5f, deep + 0.5f), 1, null, turn);
            Box(b.At(Stone, at), To(0, high + 0.25f, 0), new Vector3(wide + 1.1f, 0.24f, deep + 1.1f), 1, null, turn, 0, true);
            for (int cx = -1; cx <= 1; cx += 2)
            for (int cz = -1; cz <= 1; cz += 2)
            for (int i = 0; i < (int)((high - 1) / 0.6f); i++)
                Box(b.At(Stone, at), To(cx * wide / 2, 1.2f + i * 0.6f, cz * deep / 2), new Vector3(i % 2 == 0 ? 1.3f : 0.9f, 0.52f, i % 2 == 0 ? 0.9f : 1.3f) + new Vector3(0.08f, 0, 0.08f), 1, Gray(0.97f), turn);

            Roof(b, at, spin, high + 0.36f, wide / 2 + 0.6f, deep / 2 + 0.6f, deep * 0.42f);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(b.At(Brick, at), To(s * wide * 0.30f, high + deep * 0.40f, deep * 0.12f), new Vector3(1.5f, deep * 0.5f, 1.1f), 2.4f, Gray(0.95f), turn);
                Box(b.At(Stone, at), To(s * wide * 0.30f, high + deep * 0.65f, deep * 0.12f), new Vector3(1.75f, 0.25f, 1.35f), 1, null, turn);
            }

            void Row(float length, float out1, bool ends)
            {
                int count = Math.Max(2, (int)(length / 3.3f));
                for (int i = 0; i < count; i++)
                for (int f = 0; f < floors; f++)
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = (i + 0.5f - count / 2f) * (length - 2.4f) / count;
                    if (door && !ends && f == 0 && Math.Abs(x) < 2.6f && s > 0) continue;
                    const float w = 1.35f, h = 2.35f;
                    float y = 0.9f + f * Floor + 0.95f;
                    Vector3 normal = ends ? Way(s, 0, 0) : Way(0, 0, s), right = ends ? Way(0, 0, 1) : Way(1, 0, 0);
                    Vector3 middle = ends ? To(s * (out1 + 0.03f), y, x) : To(x, y, s * (out1 + 0.03f));
                    Card(b.At(Window, at, false), middle - right * w / 2, right * w, Vector3.UnitY * h, Gray(b.Range(0.85f, 1.1f)), null, normal);
                    // Sill, and a stone arch in flat pieces.
                    float along = turn + (ends ? MathF.PI / 2 : 0);
                    Box(b.At(Stone, at), middle + normal * 0.07f - new Vector3(0, 0.09f, 0), new Vector3(w + 0.35f, 0.18f, 0.3f), 1, null, along);
                    Box(b.At(Stone, at), middle + normal * 0.04f + new Vector3(0, h + 0.16f, 0), new Vector3(w + 0.45f, 0.32f, 0.2f), 1, null, along);
                    Box(b.At(Stone, at), middle + normal * 0.06f + new Vector3(0, h + 0.2f, 0), new Vector3(0.28f, 0.48f, 0.24f), 1, Gray(0.96f), along);
                }
            }
            Row(wide, deep / 2, false);
            Row(deep, wide / 2, true);
            if (!door) return;
            // An entrance with four columns.
            Porch(b, at, spin, turn, deep / 2, 7.2f, Floor + 0.5f, 4, 0.24f);
        }

        /// <summary>A hipped roof over a rectangle.</summary>
        static void Roof(Builder b, Vector3 at, Quaternion spin, float y, float x, float z, float rise)
        {
            MeshData mesh = b.At(Slate, at);
            float ridge = Math.Max(0, x - z);
            Vector3 To(float px, float py, float pz) => at + Vector3.Transform(new Vector3(px, py, pz), spin);
            void Slope(Vector3 p, Vector3 q, Vector3 r, Vector3 s)
            {
                Vector3 normal = Vector3.Normalize(Vector3.Cross(q - p, r - p));
                if (normal.Y < 0) normal = -normal;
                const float metres = 2.4f;
                float w = Vector3.Distance(p, q) / metres, h = Vector3.Distance((p + q) / 2, (r + s) / 2) / metres, inset = (w - Vector3.Distance(r, s) / metres) / 2;
                int first = mesh.Add(p, normal, Vector2.Zero);
                mesh.Add(q, normal, new Vector2(w, 0));
                mesh.Add(r, normal, new Vector2(w - inset, h));
                mesh.Add(s, normal, new Vector2(inset, h));
                mesh.Quad(first, first + 1, first + 2, first + 3);
            }
            Vector3 a = To(-ridge, y + rise, 0), c = To(ridge, y + rise, 0);
            Slope(To(-x, y, z), To(x, y, z), c, a);
            Slope(To(x, y, -z), To(-x, y, -z), a, c);
            Slope(To(x, y, z), To(x, y, -z), c, c);
            Slope(To(-x, y, -z), To(-x, y, z), a, a);
        }

        static void Column(Builder b, Vector3 foot, float high, float thick)
        {
            MeshData mesh = b.At(Stone, foot);
            Box(mesh, foot + new Vector3(0, 0.12f, 0), new Vector3(thick * 2.9f, 0.24f, thick * 2.9f), 1);
            Tube(mesh, new[] { foot + new Vector3(0, 0.24f, 0), foot + new Vector3(0, 0.42f, 0) }, t => thick * (1.3f - 0.2f * t), 14, 1);
            var shaft = new List<Vector3>();
            for (int i = 0; i <= 6; i++) shaft.Add(foot + new Vector3(0, 0.4f + (high - 0.8f) * i / 6f, 0));
            Tube(mesh, shaft, t => thick * (1 - 0.14f * t * t), 14, 1);
            Tube(mesh, new[] { foot + new Vector3(0, high - 0.45f, 0), foot + new Vector3(0, high - 0.2f, 0) }, t => thick * (0.95f + 0.4f * t), 14, 1);
            Box(mesh, foot + new Vector3(0, high - 0.1f, 0), new Vector3(thick * 2.9f, 0.22f, thick * 2.9f), 1, null, 0, 0, true);
        }

        /// <summary>Steps, columns, a triangle on top, and doors behind.</summary>
        static void Porch(Builder b, Vector3 at, Quaternion spin, float turn, float front, float wide, float high, int columns, float thick)
        {
            Vector3 To(float x, float y, float z) => at + Vector3.Transform(new Vector3(x, y, z), spin);
            float deep = Math.Max(2.6f, high * 0.34f);
            MeshData stone = b.At(Stone, at);
            for (int i = 0; i < 5; i++)
                Box(stone, To(0, 0.09f + i * 0.17f, front + (deep + (4 - i) * 0.36f) / 2), new Vector3(wide + (4 - i) * 0.5f, 0.18f, deep + (4 - i) * 0.36f), 1, Gray(0.86f + 0.03f * i), turn);
            for (int i = 0; i < columns; i++) Column(b, To(((i + 0.5f) / columns - 0.5f) * (wide - 0.2f), 0.84f, front + deep - thick * 2), high, thick);
            Box(stone, To(0, 0.84f + high + 0.38f, front + deep / 2 - 0.05f), new Vector3(wide + 0.3f, 0.76f, deep + 0.2f), 1, null, turn, 0, true);
            Box(stone, To(0, 0.84f + high + 0.84f, front + deep / 2), new Vector3(wide + 0.8f, 0.18f, deep + 0.6f), 1, null, turn, 0, true);
            // The gable: a flat triangle with a raised edge and a slate roof behind it.
            float y = 0.84f + high + 0.93f, half = wide / 2 + 0.4f, peak = wide * 0.19f, z = front + deep + 0.12f;
            Vector3 forward = Vector3.Transform(Vector3.UnitZ, spin);
            int first = stone.Add(To(-half + 0.2f, y, z - 0.15f), forward, Vector2.Zero, Gray(0.93f));
            stone.Add(To(half - 0.2f, y, z - 0.15f), forward, Vector2.Zero, Gray(0.93f));
            stone.Add(To(0, y + peak, z - 0.15f), forward, Vector2.Zero, Gray(0.93f));
            stone.Triangle(first, first + 1, first + 2);
            for (int s = -1; s <= 1; s += 2)
            {
                Tube(stone, To(s * half, y + 0.04f, z), To(0, y + peak + 0.1f, z), 0.15f, 4);
                MeshData slate = b.At(Slate, at);
                Vector3 up = Vector3.Normalize(Vector3.Transform(new Vector3(s * peak, half, 0), spin));
                float back = front - 2.5f, long1 = MathF.Sqrt(half * half + peak * peak) / 2.4f, deep1 = (z - back) / 2.4f;
                first = slate.Add(To(s * half, y + 0.1f, z), up, new Vector2(0, 0));
                slate.Add(To(0, y + peak + 0.18f, z), up, new Vector2(0, long1));
                slate.Add(To(0, y + peak + 0.18f, back), up, new Vector2(deep1, long1));
                slate.Add(To(s * half, y + 0.1f, back), up, new Vector2(deep1, 0));
                slate.Quad(first, first + 1, first + 2, first + 3);
            }
            Card(b.At(Door, at, false), To(-1.2f, 0.86f, front + 0.05f), Vector3.Transform(new Vector3(2.4f, 0, 0), spin), new Vector3(0, 3.3f, 0), null, null, forward);
        }

        static void MainHall(Builder b)
        {
            var at = new Vector3(0, Lawn, 62);
            const float turn = MathF.PI;
            Hall(b, at, 64, 17, 3, turn, false);
            Quaternion spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
            // The middle steps forward, with six tall columns.
            Vector3 middle = at - new Vector3(0, 0, 8.5f + 1.2f);
            Box(b.At(Brick, at), middle + new Vector3(0, 6.7f, 0), new Vector3(17, 13.4f, 3), 2.4f);
            Porch(b, at, spin, turn, 11.2f, 15.5f, 9.6f, 6, 0.50f);

            // The clock tower: brick, a white belfry with open arches, and a green copper dome.
            Vector3 foot = at + new Vector3(0, 12, -3);
            Box(b.At(Brick, at), foot + new Vector3(0, 7, 0), new Vector3(7, 14, 7), 2.4f);
            for (int cx = -1; cx <= 1; cx += 2)
            for (int cz = -1; cz <= 1; cz += 2)
                Box(b.At(Stone, at), foot + new Vector3(cx * 3.4f, 7, cz * 3.4f), new Vector3(0.7f, 14, 0.7f), 1);
            Box(b.At(Stone, at), foot + new Vector3(0, 14.2f, 0), new Vector3(8.2f, 0.5f, 8.2f), 1, null, 0, 0, true);
            Box(b.At(Stone, at), foot + new Vector3(0, 6.2f, 0), new Vector3(7.4f, 0.35f, 7.4f), 1, null, 0, 0, true);
            foreach ((Vector3 way, Vector3 right) in new[] { (-Vector3.UnitZ, -Vector3.UnitX), (Vector3.UnitZ, Vector3.UnitX), (Vector3.UnitX, -Vector3.UnitZ), (-Vector3.UnitX, Vector3.UnitZ) })
                Card(b.At(Clock, at, false), foot + new Vector3(0, 10.2f, 0) + way * 3.56f - right * 1.8f - new Vector3(0, 1.8f, 0), right * 3.6f, new Vector3(0, 3.6f, 0), null, null, way);
            Box(b.At(Stone, at), foot + new Vector3(0, 15.1f, 0), new Vector3(6.2f, 1.4f, 6.2f), 1);
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * MathF.PI / 4;
                Column(b, foot + new Vector3(MathF.Cos(a) * 2.6f, 15.8f, MathF.Sin(a) * 2.6f), 4.0f, 0.24f);
            }
            Tube(b.At(Stone, at), new[] { foot + new Vector3(0, 15.8f, 0), foot + new Vector3(0, 19.8f, 0) }, _ => 1.5f, 12, 1, _ => Gray(0.55f));
            Tube(b.At(Stone, at), new[] { foot + new Vector3(0, 19.7f, 0), foot + new Vector3(0, 19.95f, 0), foot + new Vector3(0, 20.3f, 0) }, t => t > 0.9f ? 3.0f : 3.25f, 24, 1);
            var dome = new List<Vector3>();
            for (int i = 0; i <= 10; i++) dome.Add(foot + new Vector3(0, 20.3f + 3.6f * MathF.Sin(i / 10f * MathF.PI / 2), 0));
            Tube(b.At(Copper, at), dome, t => 2.95f * MathF.Max(0.05f, MathF.Cos(t * MathF.PI / 2)), 24, 1);
            Tube(b.At(Copper, at), foot + new Vector3(0, 23.8f, 0), foot + new Vector3(0, 27.4f, 0), 0.09f, 6);
            Ball(b.At(Copper, at), foot + new Vector3(0, 24.4f, 0), new Vector3(0.36f), 6, 1, new Vector3(2.0f, 1.25f, 0.35f));
        }

        // ---------------------------------------------------------------- the lawn

        static void Trees(Builder b)
        {
            void Oak(float x, float z, float size, bool gold)
            {
                Vector3 tint = gold ? new Vector3(1, b.Range(0.8f, 1.1f), 1) : new Vector3(b.Range(0.95f, 1.25f), 1.05f, 0.95f);
                Plants.Tree(b, new Vector3(x, Lawn, z), 9.5f * size, 5.2f * size, Plants.OakBark, gold ? Plants.GoldLeaves : Plants.OakLeaves, 1.6f * size, 48, 0.36f * size, 0.27f, tint);
                if (!gold && b.Random.Next(3) > 0) return;
                // Fallen leaves under the ones that are turning.
                for (int i = 0; i < 60; i++)
                {
                    float a = b.Range(0, 6.28f), r = 5.5f * size * MathF.Sqrt((float)b.Random.NextDouble()), px = x + MathF.Cos(a) * r, pz = z + MathF.Sin(a) * r, s = b.Range(0.10f, 0.17f);
                    if (Math.Abs(px) < PitX + 0.5f && Math.Abs(pz) < PitZ + 0.5f) continue;
                    MeshData mesh = b.At(Litter, new Vector3(x, 0, z), false);
                    Vector3 right = new Vector3(MathF.Cos(a * 7), 0.1f, MathF.Sin(a * 7)) * s, up = new Vector3(-MathF.Sin(a * 7), 0.15f, MathF.Cos(a * 7)) * s;
                    Vector3 color = Vector3.Lerp(new Vector3(0.78f, 0.36f, 0.10f), new Vector3(0.90f, 0.68f, 0.18f), (float)b.Random.NextDouble());
                    int first = mesh.Add(new Vector3(px, Lawn + 0.03f, pz) - up, Vector3.UnitY, Vector2.Zero, color);
                    mesh.Add(new Vector3(px, Lawn + 0.03f, pz) - right * 0.5f, Vector3.UnitY, Vector2.Zero, color);
                    mesh.Add(new Vector3(px, Lawn + 0.03f, pz) + up, Vector3.UnitY, Vector2.Zero, color * 0.9f);
                    mesh.Add(new Vector3(px, Lawn + 0.03f, pz) + right * 0.5f, Vector3.UnitY, Vector2.Zero, color * 0.9f);
                    mesh.Quad(first, first + 1, first + 2, first + 3);
                }
            }
            // Two rows leading to the main hall, and big old ones around the court.
            Oak(-12.5f, 25, 0.95f, true); Oak(-14, 36, 1.0f, false); Oak(-20, 47, 0.95f, true);
            Oak(13.5f, 25.5f, 1.0f, false); Oak(14.5f, 37, 0.95f, true); Oak(21, 47, 1.0f, false);
            Oak(-22, 15.5f, 1.12f, false); Oak(-23.5f, -1.5f, 1.05f, true); Oak(-22, -16, 1.1f, false); Oak(-27, 29, 1.0f, true); Oak(-24, -30, 1.0f, true);
            Oak(26, 18, 1.1f, true); Oak(30, 4, 1.05f, false); Oak(27, -14, 1.1f, false); Oak(31, 36, 1.0f, false);
            Oak(-11, -29, 1.0f, false); Oak(13, -28, 1.05f, true); Oak(36, -30, 1, false);
        }

        static readonly Paint Litter = new Paint { Cut = true, Glow = 0.2f };

        static void Strip(Builder b, Vector2 from, Vector2 to, float wide, float y)
        {
            Vector2 way = Vector2.Normalize(to - from), side = new Vector2(way.Y, -way.X) * wide / 2;
            float length = Vector2.Distance(from, to);
            int bits = Math.Max(1, (int)(length / 12));
            for (int i = 0; i < bits; i++)
            {
                float s = length * i / bits, t = length * (i + 1) / bits;
                Vector2 p = from + way * s, q = from + way * t;
                MeshData mesh = b.At(Pavers, new Vector3(p.X, 0, p.Y), false);
                int first = mesh.Add(new Vector3(p.X - side.X, y, p.Y - side.Y), Vector3.UnitY, new Vector2(0, s / 3));
                mesh.Add(new Vector3(p.X + side.X, y, p.Y + side.Y), Vector3.UnitY, new Vector2(wide / 3, s / 3));
                mesh.Add(new Vector3(q.X + side.X, y, q.Y + side.Y), Vector3.UnitY, new Vector2(wide / 3, t / 3));
                mesh.Add(new Vector3(q.X - side.X, y, q.Y - side.Y), Vector3.UnitY, new Vector2(0, t / 3));
                mesh.Quad(first, first + 1, first + 2, first + 3);
            }
        }

        static void Paths(Builder b)
        {
            Strip(b, new Vector2(0, 17.6f), new Vector2(0, 47.5f), 4.2f, Lawn + 0.030f);
            Strip(b, new Vector2(-60, 19.4f), new Vector2(60, 19.4f), 3.2f, Lawn + 0.026f);
            Strip(b, new Vector2(-29.5f, -60), new Vector2(-29.5f, 60), 3.2f, Lawn + 0.022f);
            Strip(b, new Vector2(34.5f, -60), new Vector2(34.5f, 60), 3.2f, Lawn + 0.018f);
            Strip(b, new Vector2(-60, -21), new Vector2(60, -21), 3.0f, Lawn + 0.014f);
            Strip(b, new Vector2(-29, 19), new Vector2(-6, 46), 2.6f, Lawn + 0.010f);
            Strip(b, new Vector2(29, 19), new Vector2(6, 46), 2.6f, Lawn + 0.010f);
            Strip(b, new Vector2(-36, 2), new Vector2(-29, 2), 5f, Lawn + 0.012f);
            // A round place in front of the main hall, with flowers in the middle.
            for (int i = 0; i < 40; i++)
            {
                float a = i * MathF.PI / 20, c = (i + 1) * MathF.PI / 20;
                var o = new Vector3(0, Lawn + 0.036f, 33);
                MeshData mesh = b.At(Pavers, o, false);
                Vector3 P(float angle, float r) => o + new Vector3(MathF.Cos(angle) * r, 0, MathF.Sin(angle) * r);
                int first = mesh.Points.Count;
                foreach (Vector3 p in new[] { P(a, 2.4f), P(c, 2.4f), P(c, 6f), P(a, 6f) }) mesh.Add(p, Vector3.UnitY, new Vector2(p.X, p.Z) / 3);
                mesh.Quad(first, first + 1, first + 2, first + 3);
            }
            Tube(b.At(Stone, new Vector3(0, 0, 33)), new[] { new Vector3(0, 0, 33), new Vector3(0, 0.55f, 33) }, _ => 2.5f, 28, 1, _ => Gray(0.92f));
            Tube(b.At(Stone, new Vector3(0, 0, 33)), new[] { new Vector3(0, 0.55f, 33), new Vector3(0, 0.551f, 33) }, t => 2.5f - 0.35f * t, 28, 1);
            for (int i = 0; i < 34; i++)
            {
                float a = i * 2.39996f, r = 2.0f * MathF.Sqrt((i + 0.5f) / 34);
                Plants.Shrub(b, i % 3 == 0 ? Plants.Bush : Plants.Hibiscus, new Vector3(MathF.Cos(a) * r, 0.42f, 33 + MathF.Sin(a) * r), 0.62f, 7);
            }

            // Lamp posts with banners, benches, and hedges along the walls.
            foreach (float z in new[] { 23f, 30f, 38f, 45f })
                foreach (int s in new[] { -1, 1 }) Lamp(b, new Vector3(s * 3.4f, Lawn, z), s);
            foreach (float x in new[] { -44f, -34f, -20f, -10f, 10f, 20f, 31f, 44f }) Lamp(b, new Vector3(x, Lawn, 21.6f), x < 0 ? -1 : 1);
            foreach (float z in new[] { -34f, -12f, -4f, 8f, 28f }) Lamp(b, new Vector3(-27.2f, Lawn, z), 1);
            foreach (float x in new[] { -15.5f, -6f, 6f, 15.5f }) Bench(b, new Vector3(x, Lawn, 22.0f), MathF.PI);
            foreach (float z in new[] { -9f, 12f }) Bench(b, new Vector3(-26.8f, Lawn, z), MathF.PI / 2);
            Hedge(b, new Vector3(-31, Lawn, 52.4f), new Vector3(-10.5f, Lawn, 52.4f));
            Hedge(b, new Vector3(10.5f, Lawn, 52.4f), new Vector3(31, Lawn, 52.4f));
            Hedge(b, new Vector3(-34.2f, Lawn, -20), new Vector3(-34.2f, Lawn, -2.8f));
            Hedge(b, new Vector3(-34.2f, Lawn, 6.8f), new Vector3(-34.2f, Lawn, 24));
        }

        static void Lamp(Builder b, Vector3 foot, int side)
        {
            MeshData mesh = b.At(Metal, foot);
            Tube(mesh, new[] { foot, foot + new Vector3(0, 0.5f, 0), foot + new Vector3(0, 0.6f, 0) }, t => 0.13f - 0.05f * t, 8, 1);
            Tube(mesh, foot + new Vector3(0, 0.5f, 0), foot + new Vector3(0, 3.9f, 0), 0.055f, 8);
            Tube(mesh, new[] { foot + new Vector3(0, 3.9f, 0), foot + new Vector3(0, 4.05f, 0) }, t => 0.06f + 0.12f * t, 8, 1);
            Ball(b.At(Globe, foot), foot + new Vector3(0, 4.28f, 0), new Vector3(0.22f, 0.27f, 0.22f), 6, 1, null, 0, 0, 0, false);
            Cone(mesh, foot + new Vector3(0, 4.68f, 0), 0.26f, 0.2f, 8, 1);
            foreach (float y in new[] { 3.75f, 2.35f }) Tube(mesh, foot + new Vector3(0, y, 0), foot + new Vector3(side * 0.78f, y, 0), 0.018f, 5);
            Card(b.At(Banner, foot), foot + new Vector3(side > 0 ? 0.10f : -0.74f, 2.35f, 0), new Vector3(0.64f, 0, 0), new Vector3(0, 1.4f, 0), null, null, -Vector3.UnitZ);
        }

        static readonly Paint Globe = new Paint { Tint = new Vector3(0.99f, 0.97f, 0.90f), Shine = 0.5f };

        /// <summary>A park bench. It faces +Z before turning.</summary>
        static void Bench(Builder b, Vector3 at, float turn)
        {
            Quaternion spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
            Vector3 To(float x, float y, float z) => at + Vector3.Transform(new Vector3(x, y, z), spin);
            for (int i = 0; i < 4; i++) Box(b.At(Timber, at), To(0, 0.45f, -0.18f + i * 0.13f), new Vector3(1.8f, 0.04f, 0.11f), 1, Gray(1.1f), turn);
            for (int i = 0; i < 3; i++) Box(b.At(Timber, at), To(0, 0.60f + i * 0.14f, -0.27f - i * 0.03f), new Vector3(1.8f, 0.11f, 0.035f), 1, Gray(1.1f), turn);
            foreach (float x in new[] { -0.75f, 0.75f })
            {
                Tube(b.At(Metal, at), To(x, 0, 0.18f), To(x, 0.45f, 0.18f), 0.025f, 5);
                Tube(b.At(Metal, at), To(x, 0, -0.2f), To(x, 0.95f, -0.33f), 0.025f, 5);
                Tube(b.At(Metal, at), To(x, 0.64f, -0.28f), To(x, 0.64f, 0.2f), 0.022f, 5);
            }
        }

        static void Hedge(Builder b, Vector3 from, Vector3 to)
        {
            float length = Vector3.Distance(from, to);
            int count = (int)(length / 0.75f);
            for (int i = 0; i < count; i++)
                Plants.Crown(b, b.At(Plants.Bush, from), Vector3.Lerp(from, to, (i + 0.5f) / count) + new Vector3(0, 0.5f, 0), new Vector3(0.6f, 0.58f, 0.6f), 8, 0.95f, Gray(1), 0.5f);
        }

        // ---------------------------------------------------------------- beside the court

        static void CourtSide(Builder b)
        {
            // Bleachers on the left, with their backs to the trees.
            const float x0 = -12.6f, rows = 4;
            for (int s = 0; s < 2; s++)
            {
                float z0 = s == 0 ? -5.6f : 5.6f;
                var at = new Vector3(x0, 0, z0);
                for (int r = 0; r < rows; r++)
                {
                    float x = x0 - r * 0.82f, y = Lawn + 0.42f + r * 0.38f;
                    Box(b.At(Silver, at), new Vector3(x, y, z0), new Vector3(0.30f, 0.05f, 8.6f), 1, null, 0, 0, true);
                    Box(b.At(Plastic, at), new Vector3(x, y + 0.035f, z0), new Vector3(0.28f, 0.03f, 8.5f), 1, r % 2 == 0 ? Navy : Gold);
                    Box(b.At(Silver, at), new Vector3(x + 0.38f, y - 0.36f + 0.02f, z0), new Vector3(0.30f, 0.04f, 8.6f), 1, Gray(0.9f), 0, 0, true);
                    for (int i = 0; i < 5; i++)
                    {
                        float z = z0 + (i - 2) * 2.05f;
                        Tube(b.At(Silver, at), new Vector3(x, Lawn, z), new Vector3(x, y, z), 0.025f, 5, 1, Gray(0.8f));
                        if (r > 0) Tube(b.At(Silver, at), new Vector3(x + 0.82f, Lawn + 0.05f, z), new Vector3(x, y - 0.05f, z), 0.018f, 4, 1, Gray(0.75f));
                    }
                }
                float back = x0 - (rows - 1) * 0.82f - 0.35f, top = Lawn + 0.42f + (rows - 1) * 0.38f;
                foreach (float y in new[] { top + 0.45f, top + 0.95f }) Tube(b.At(Silver, at), new Vector3(back, y, z0 - 4.3f), new Vector3(back, y, z0 + 4.3f), 0.025f, 6);
                for (int i = 0; i < 5; i++) Tube(b.At(Silver, at), new Vector3(back, Lawn, z0 + (i - 2) * 2.12f), new Vector3(back, top + 0.95f, z0 + (i - 2) * 2.12f), 0.025f, 6);
            }

            // A cart of balls, bags and a drinks cooler at the edge of the sand.
            var cart = new Vector3(-11.7f, Lawn, 0);
            foreach (float y in new[] { 0.35f, 0.85f })
                foreach (int s in new[] { -1, 1 })
                {
                    Tube(b.At(Metal, cart), cart + new Vector3(s * 0.28f, y, -0.5f), cart + new Vector3(s * 0.28f, y, 0.5f), 0.014f, 5);
                    Tube(b.At(Metal, cart), cart + new Vector3(-0.28f, y, s * 0.5f), cart + new Vector3(0.28f, y, s * 0.5f), 0.014f, 5);
                }
            for (int i = 0; i < 4; i++) Tube(b.At(Metal, cart), cart + new Vector3(i % 2 * 0.56f - 0.28f, 0.05f, i / 2 - 0.5f), cart + new Vector3(i % 2 * 0.56f - 0.28f, 0.88f, i / 2 - 0.5f), 0.016f, 5);
            for (int i = 0; i < 18; i++)
                Ball(b.At(Plastic, cart), cart + new Vector3((i % 2 - 0.5f) * 0.25f, 0.46f + i / 8 * 0.20f, (i / 2 % 4 - 1.5f) * 0.23f), new Vector3(0.105f), 7, 1, i % 3 == 0 ? new Vector3(0.97f) : i % 3 == 1 ? new Vector3(1f, 0.84f, 0.18f) : Navy * 1.5f, 0, 0, 0, false);
            Bag(b, new Vector3(-11.6f, Lawn, -1.9f), 0.3f, Navy);
            Bag(b, new Vector3(-11.8f, Lawn, 2.1f), -0.5f, new Vector3(0.72f, 0.16f, 0.14f));
            Bag(b, new Vector3(-11.7f, Lawn, -11.2f), 0.4f, new Vector3(0.20f, 0.34f, 0.24f));
            var cooler = new Vector3(-11.6f, Lawn, 11.4f);
            Box(b.At(Plastic, cooler), cooler + new Vector3(0, 0.25f, 0), new Vector3(0.46f, 0.48f, 0.72f), 1, new Vector3(0.85f, 0.18f, 0.12f), 0.1f);
            Box(b.At(Plastic, cooler), cooler + new Vector3(0, 0.52f, 0), new Vector3(0.50f, 0.08f, 0.76f), 1, new Vector3(0.96f), 0.1f);

            // Flags behind the far end line, and a board with the name of the court.
            foreach (int s in new[] { -1, 1 })
            {
                var foot = new Vector3(s * 9.2f, Lawn, 16.2f);
                Tube(b.At(Silver, foot), foot, foot + new Vector3(0, 6.4f, 0), 0.045f, 8);
                Ball(b.At(Plastic, foot), foot + new Vector3(0, 6.45f, 0), new Vector3(0.09f), 5, 1, Gold, 0, 0, 0, false);
                Flag(b, foot + new Vector3(0, 5.2f, 0), s < 0 ? Navy : Gold);
            }
        }

        static void Bag(Builder b, Vector3 at, float turn, Vector3 color)
        {
            Quaternion spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
            Vector3 Way(float x, float y, float z) => Vector3.Transform(new Vector3(x, y, z), spin);
            var spine = new[] { at + Way(0, 0.17f, -0.38f), at + Way(0, 0.18f, -0.34f), at + Way(0, 0.19f, 0), at + Way(0, 0.18f, 0.34f), at + Way(0, 0.17f, 0.38f) };
            Tube(b.At(Cloth, at), spine, t => t < 0.01f || t > 0.99f ? 0.02f : 0.19f, 10, 1, _ => color);
            var strap = new List<Vector3>();
            for (int i = 0; i <= 8; i++) strap.Add(at + Way(0.03f, 0.34f + 0.16f * MathF.Sin(i / 8f * MathF.PI), (i / 8f - 0.5f) * 0.36f));
            Tube(b.At(Cloth, at), strap, _ => 0.014f, 4, 1, _ => color * 0.5f);
        }

        static readonly Paint Cloth = new Paint(), Waving = new Paint { Cut = true, Glow = 0.4f, Wind = 0.35f };

        static void Flag(Builder b, Vector3 at, Vector3 color)
        {
            MeshData mesh = b.At(Waving, at);
            int first = mesh.Points.Count;
            for (int r = 0; r <= 4; r++)
            for (int c = 0; c <= 8; c++)
            {
                float t = c / 8f, bend = 0.10f * MathF.Sin(t * 7) * t;
                mesh.Add(at + new Vector3(-t * 1.7f, r / 4f * 1.05f - 0.15f * t * t, bend), Vector3.Normalize(new Vector3(-0.5f * MathF.Cos(t * 7), 0, -1)), Vector2.Zero, r == 2 ? new Vector3(0.97f) : color, t);
            }
            mesh.Sheet(first, 9, 5);
        }

        /// <summary>Woods around the edge of the campus, and low hills after them.</summary>
        static void Beyond(Scenery place, Builder b)
        {
            for (int i = 0; i < 150; i++)
            {
                float a = i / 150f * 2 * MathF.PI, r = b.Range(82, 104), size = b.Range(5.5f, 8.5f);
                var at = new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r);
                bool gold = b.Random.Next(3) == 0;
                Plants.Crown(b, b.At(gold ? Plants.GoldLeaves : Plants.OakLeaves, at, false), at + new Vector3(0, size * 0.85f, 0), new Vector3(size * 0.8f, size, size * 0.8f), 34, size * 0.75f, Gray(0.92f), 0.4f);
            }
            float Hill(float x, float z)
            {
                float r = MathF.Sqrt(x * x + z * z);
                return -4 + Step(110, 260, r) * (16 + 26 * Noise.Layered(x * 0.008f + 5, z * 0.008f, 4, 3)) + 2 * Noise.Layered(x * 0.05f, z * 0.05f, 2, 4);
            }
            Add(place, "Hills", Woods, Land(Hill, new Vector2(-420, -420), new Vector2(420, 420), 70, 70, 22, (x, z) =>
                Vector3.Lerp(new Vector3(1.0f, 0.95f, 0.85f), new Vector3(3.2f, 1.7f, 0.9f), Step(0.50f, 0.68f, Noise.Layered(x * 0.02f, z * 0.02f, 4, 40)) * 0.7f), (x, z) => x * x + z * z > 100 * 100));
        }
    }
}
