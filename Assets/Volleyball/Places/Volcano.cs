using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using static Volleyball.Places.Shapes;

namespace Volleyball.Places
{
    /// <summary>
    /// The inside of a volcano. The court lies on an island of black sand in a lake of lava, with the crater's walls all around
    /// and the evening sky far above. Lava runs down the walls that the two cameras look at.
    /// </summary>
    static class Volcano
    {
        const float LavaLevel = -1.5f, Middle = 3, Rim = 40;

        static readonly Paint
            Sand = new Paint { Picture = "sand", Bumps = 1, Prints = true, Shine = 0.10f, Tint = new Vector3(0.082f, 0.090f, 0.118f) },
            Ground = new Paint { Picture = "rock", Bumps = 1.2f, Shine = 0.06f, Tint = new Vector3(0.36f, 0.33f, 0.34f) },
            Wall = new Paint { Picture = "rock", Bumps = 1.3f, Tint = new Vector3(0.40f, 0.36f, 0.37f) },
            Column = new Paint { Picture = "rock", Bumps = 0.8f, Shine = 0.05f, Tint = new Vector3(0.42f, 0.39f, 0.40f) },
            Lake = new Paint { Picture = "lava", Flow = 0.006f, Hot = 1.25f },
            Falls = new Paint { Picture = "lava_fall", Flow = 0.05f, Hot = 1.3f },
            Cracks = new Paint { Picture = "lava_fall", Flow = 0.01f, Hot = 1.2f },
            Haze = new Paint { Picture = "shaft", Flow = 0.0001f, Solid = 0.30f, Tint = new Vector3(1.5f, 0.42f, 0.10f) },
            Light = new Paint { Picture = "shaft", Flow = 0.0001f, Solid = 0.12f, Tint = new Vector3(1.0f, 0.72f, 0.55f) };

        /// <summary>Where the lava comes down: the direction from the middle, how wide, and from how high.</summary>
        static readonly (float angle, float wide, float top)[] falls =
        {
            (1.42f, 6.0f, 31), (1.98f, 2.6f, 22), (0.82f, 3.0f, 26), (3.02f, 5.6f, 30), (3.62f, 2.6f, 24), (2.52f, 2.4f, 19), (5.3f, 4, 26)
        };

        public static Scenery Build()
        {
            var place = new Scenery
            {
                Sky = "sky_volcano", Embers = true,
                Sun = Vector3.Normalize(new Vector3(0.22f, 0.86f, -0.40f)), SunColor = new Vector3(1f, 0.88f, 0.78f), SunPower = 1.7f,
                Above = new Vector3(0.56f, 0.54f, 0.62f), Around = new Vector3(0.58f, 0.47f, 0.45f), Below = new Vector3(0.66f, 0.34f, 0.18f),
                Fog = new Vector3(0.34f, 0.17f, 0.13f), High = new Vector3(0.2f, 0.1f, 0.1f), FogFrom = 26, FogTo = 150, Wind = 0.5f, Saturation = 14, Contrast = 10,
                Dust = new Vector3(0.45f, 0.41f, 0.40f),
                Lines = new Vector3(0.98f, 0.62f, 0.12f), Tape = new Vector3(0.95f, 0.34f, 0.10f), Posts = new Vector3(0.24f, 0.21f, 0.21f)
            };
            var b = new Builder(66);
            Island(place, b);
            Crater(place, b);
            foreach ((float angle, float wide, float top) in falls) Fall(b, angle, wide, top);
            Stones(b);
            Columns(b);
            Arena(b);
            Beams(b);
            b.Finish(place);
            return place;
        }

        static void Add(Scenery place, string name, Paint paint, MeshData shape) => place.Pieces.Add(new Piece { Name = name, Paint = paint, Shape = shape });

        // ---------------------------------------------------------------- the island

        /// <summary>How far outside the island a spot is, along a ragged shore.</summary>
        static float Outside(float x, float z)
        {
            float round = MathF.Pow(MathF.Pow(Math.Abs(x) / 14.5f, 3.2f) + MathF.Pow(Math.Abs(z) / 18.5f, 3.2f), 1 / 3.2f);
            float far = (round - 1) * 15;
            // The ragged part only matters close to the shore, and it takes a while.
            return far < -4.5f || far > 6 ? far : far + (Noise.Layered(x * 0.22f + 5, z * 0.22f, 4, 41) - 0.5f) * 5;
        }

        static float Height(float x, float z)
        {
            float outside = Outside(x, z), clear = Step(0, 2.5f, Math.Max(Math.Abs(x) - 9f, Math.Abs(z) - 12.6f));
            float lumps = clear > 0 && outside < 2.2f ? (Noise.Layered(x * 0.5f, z * 0.5f, 4, 12) - 0.42f) * 0.8f * clear : 0;
            return Mix(lumps, LavaLevel - 1.4f, Step(-0.5f, 2.2f, outside));
        }

        static Vector3 On(float x, float z) => new Vector3(x, Height(x, z), z);

        /// <summary>Above 0 where the sand has given way to bare rock.</summary>
        static float Bare(float x, float z) => Math.Max(Math.Abs(x) - 10.4f, Math.Abs(z) - 14.0f) + (Noise.Layered(x * 0.4f, z * 0.4f, 3, 31) - 0.5f) * 3f;

        /// <summary>Lava lights up what's close to it.</summary>
        static Vector3 Warm(float light, float near) => Vector3.Lerp(Gray(light), new Vector3(3.9f, 1.15f, 0.34f), near);

        static void Island(Scenery place, Builder b)
        {
            Vector3 SandTint(float x, float z) => Gray((0.93f + 0.14f * Noise.Layered(x * 0.12f, z * 0.12f, 3, 7)) * (1 - 0.3f * Step(-1.5f, 0.3f, Bare(x, z))));
            Add(place, "Sand", Sand, Land(Height, new Vector2(-15, -19), new Vector2(15, 19), 60, 76, 3, SandTint));
            Vector3 RockTint(float x, float z) => Warm(0.75f + 0.5f * Noise.Layered(x * 0.2f, z * 0.2f, 3, 9), 0.85f * Step(-0.8f, 1.6f, Outside(x, z)));
            Add(place, "Black rock", Ground, Trim(Land(Height, new Vector2(-22, -26), new Vector2(22, 26), 130, 150, 3.0f, RockTint, null, 0.025f), p => Math.Min(Bare(p.X, p.Z), 5 - Outside(p.X, p.Z))));

            // Glowing cracks run through the bare rock.
            float Crack(Vector3 p)
            {
                float shore = Math.Min((Bare(p.X, p.Z) - 0.5f) * 0.03f, (1.6f - Outside(p.X, p.Z)) * 0.03f);
                if (shore < -0.1f) return shore;
                return Math.Min(0.016f - Math.Abs(Noise.Layered(p.X * 0.16f + 3, p.Z * 0.16f + 8, 3, 91) - 0.5f), shore);
            }
            Add(place, "Cracks", Cracks, Trim(Land(Height, new Vector2(-22, -26), new Vector2(22, 26), 200, 230, 2.4f, null, null, 0.05f), Crack));

            var lake = new MeshData();
            const int cells = 24;
            for (int r = 0; r <= cells; r++)
            for (int c = 0; c <= cells; c++)
            {
                float x = Mix(-50, 50, c / (float)cells), z = Mix(-50, 50, r / (float)cells) + Middle;
                lake.Add(new Vector3(x, LavaLevel, z), Vector3.UnitY, new Vector2(x, z) / 11);
            }
            lake.Sheet(0, cells + 1, cells + 1);
            Add(place, "Lava", Lake, lake);
        }

        // ---------------------------------------------------------------- the crater

        static float Turn(float a, float b) => MathF.Abs(MathF.IEEERemainder(a - b, 2 * MathF.PI));

        /// <summary>How far the wall is from the middle, in some direction and at some height.</summary>
        static float Radius(float angle, float y)
        {
            float c = MathF.Cos(angle) * Rim, s = MathF.Sin(angle) * Rim;
            float broad = Noise.Layered(c * 0.045f + y * 0.02f, s * 0.045f + y * 0.05f, 3, 5), ledges = Noise.Layered(c * 0.11f + y * 0.03f, s * 0.11f + y * 0.24f, 4, 17);
            // Tall flutes, where the rock has split into columns.
            float split = Step(0.45f, 0.6f, Noise.Layered(c * 0.05f + 20, s * 0.05f + y * 0.03f, 2, 29));
            float flute = MathF.Abs(MathF.Sin(angle * 78 + Noise.Layered(c * 0.2f, s * 0.2f, 2, 8) * 5)) * 0.9f * split;
            float radius = Rim + 1 + (broad - 0.5f) * 13 - (ledges - 0.5f) * 8 + y * 0.13f + flute;
            foreach ((float a, float wide, float top) in falls)
            {
                float across = Turn(angle, a) * Rim / (wide * 0.62f);
                radius += 1.7f * MathF.Exp(-across * across * across * across) * Step(top + 3, top - 1, y);
            }
            return radius + Step(40, 52, y) * 22;
        }

        static Vector3 OnWall(float angle, float y, float inward = 0)
        {
            float r = Radius(angle, y) - inward;
            return new Vector3(MathF.Cos(angle) * r, y, MathF.Sin(angle) * r + Middle);
        }

        /// <summary>How much light from the lava reaches a spot on the wall.</summary>
        static float Lit(float angle, float y)
        {
            float light = 0.72f * MathF.Exp(-(y - LavaLevel) / 4.5f);
            foreach ((float a, float wide, float top) in falls)
            {
                float across = Turn(angle, a) * Rim / (wide * 0.5f + 3.4f);
                light += 0.55f * MathF.Exp(-across * across) * Step(top + 6, top - 4, y);
            }
            return Math.Min(light, 0.95f);
        }

        static void Crater(Scenery place, Builder b)
        {
            const int around = 420, tall = 74, parts = 6;
            // Working out where the rock is takes the most time, so every point is worked out once and its neighbours give its slope.
            var points = new Vector3[tall + 1, around];
            Parallel.For(0, tall + 1, r =>
            {
                for (int c = 0; c < around; c++) points[r, c] = OnWall(c * 2 * MathF.PI / around, -3 + 55 * MathF.Pow(r / (float)tall, 1.15f));
            });
            for (int part = 0; part < parts; part++)
            {
                var wall = new MeshData();
                int columns = around / parts;
                for (int r = 0; r <= tall; r++)
                for (int c = 0; c <= columns; c++)
                {
                    int at = (part * columns + c) % around;
                    float angle = (part * columns + c) * 2 * MathF.PI / around;
                    Vector3 point = points[r, at];
                    Vector3 side = points[r, (at + 1) % around] - points[r, (at + around - 1) % around], up = points[Math.Min(r + 1, tall), at] - points[Math.Max(r - 1, 0), at];
                    Vector3 normal = Vector3.Normalize(Vector3.Cross(side, up));
                    if (normal.X * point.X + normal.Z * (point.Z - Middle) > 0) normal = -normal;
                    // Hollows get less light than ledges.
                    float radius = new Vector2(point.X, point.Z - Middle).Length(), deep = Step(Rim - 3, Rim + 7, radius - point.Y * 0.13f);
                    wall.Add(point, normal, new Vector2(angle * Rim, point.Y) / 6.5f, Warm(1.15f - 0.6f * deep, Lit(angle, point.Y)));
                }
                wall.Sheet(0, columns + 1, tall + 1);
                Add(place, "Crater", Wall, wall);
            }
            // Broken ledges and boulders that lean out of it.
            for (int i = 0; i < 95; i++)
            {
                float angle = b.Range(0, 2 * MathF.PI), y = MathF.Pow((float)b.Random.NextDouble(), 1.4f) * 30 - 1.5f, size = b.Range(1.6f, 4.2f);
                bool channel = false;
                foreach ((float a, float wide, float top) in falls) channel |= y < top + 2 && Turn(angle, a) * Rim < wide * 0.5f + size * 0.9f;
                if (channel) continue;
                Vector3 at = OnWall(angle, y, -0.35f * size);
                Ball(b.At(Wall, at, false), at, new Vector3(size * b.Range(1, 1.5f), size * b.Range(0.6f, 1.0f), size), 9, 4.5f, Warm(b.Range(0.8f, 1.1f), Lit(angle, y) * 0.8f), 0.42f, i + 30, -angle);
            }
        }

        static void Fall(Builder b, float angle, float wide, float top)
        {
            Vector3 middle = OnWall(angle, 0);
            var mesh = b.At(Falls, middle, false);
            const int columns = 8, rows = 34;
            int first = mesh.Points.Count;
            var inward = new Vector3(-MathF.Cos(angle), 0, -MathF.Sin(angle));
            for (int r = 0; r <= rows; r++)
            for (int c = 0; c <= columns; c++)
            {
                float t = r / (float)rows, y = Mix(top, LavaLevel - 0.2f, t), s = c / (float)columns * 2 - 1;
                float ragged = 0.72f + 0.55f * Noise.Layered(angle * 9 + (s > 0 ? 7 : 0), y * 0.23f, 3, 51);
                float half = wide / 2 * ragged * Mix(0.55f, 1.15f, MathF.Pow(t, 0.7f)) * MathF.Sqrt(Math.Min(1, t * 9 + 0.2f));
                float at = angle - s * half / Rim;
                // It spreads and leans out near the bottom, and bulges in the middle.
                Vector3 p = OnWall(at, y, 0.25f + 0.55f * (1 - s * s) + 1.6f * MathF.Pow(t, 7));
                mesh.Add(p, Vector3.Normalize(inward + new Vector3(0, 0.3f, 0)), new Vector2(0.04f + 0.92f * (s + 1) / 2, y / 14 + angle), Gray(1.05f - 0.2f * s * s));
            }
            mesh.Sheet(first, columns + 1, rows + 1);
            // It comes out from under a ledge.
            for (int i = -1; i <= 1; i++)
            {
                float over = angle + i * wide * 0.26f / Rim;
                Vector3 lip = OnWall(over, top + 0.5f, 0.2f);
                Ball(b.At(Wall, lip, false), lip, new Vector3(wide * 0.3f, 0.9f + 0.12f * wide, 1.7f), 9, 4.5f, Warm(0.7f, 0.25f), 0.42f, i + 200 + (int)(angle * 9), -angle);
            }
            // The air glows where it lands.
            Vector3 side = new Vector3(MathF.Sin(angle), 0, -MathF.Cos(angle)), foot = OnWall(angle, 0, 3.5f);
            for (int i = 0; i < 3; i++)
            {
                float half = wide * (1.3f + 0.35f * i);
                Card(b.At(Haze, middle, false), foot - side * half + inward * i + new Vector3(0, LavaLevel - 2.5f, 0), side * half * 2, new Vector3(0, 9 + 3 * i, 0), Gray(1), null, inward);
            }
        }

        // ---------------------------------------------------------------- rocks

        static void Stones(Builder b)
        {
            // Along the shore, low where the cameras look past.
            for (int i = 0; i < 260; i++)
            {
                float x = b.Range(-19, 19), z = b.Range(-23, 23), outside = Outside(x, z);
                if (outside < -1.6f || outside > 1.8f || Bare(x, z) < 1) continue;
                bool view = x > 4 || z < -8;
                float size = b.Range(0.25f, view ? 0.55f : 1.15f);
                Vector3 at = On(x, z);
                Ball(b.At(Ground, at), at + new Vector3(0, size * 0.12f, 0), new Vector3(size * b.Range(0.9f, 1.4f), size * b.Range(0.5f, view ? 0.7f : 0.95f), size), 7, 2.6f, Warm(b.Range(0.8f, 1.15f), 0.35f * Step(-1, 1.5f, outside)), 0.42f, i, b.Range(0, 6));
            }
            // Black teeth standing in the lake.
            for (int i = 0; i < 46; i++)
            {
                float angle = b.Range(0, 2 * MathF.PI), r = b.Range(24, 36), x = MathF.Cos(angle) * r, z = MathF.Sin(angle) * r + Middle;
                if (Outside(x, z) < 3.5f) continue;
                bool view = x > 6 && Math.Abs(z) < 14 || z < -10 && Math.Abs(x) < 14;
                float high = view ? b.Range(0.8f, 1.8f) : b.Range(1.5f, 7.5f), wide = 0.5f + high * b.Range(0.13f, 0.22f), lean = b.Range(-0.12f, 0.12f) * high, turn = b.Range(0, 6);
                var foot = new Vector3(x, LavaLevel - 0.4f, z);
                var spine = new List<Vector3>();
                for (int k = 0; k <= 12; k++) spine.Add(foot + new Vector3(lean * k / 12f, high * k / 12f, lean * 0.6f * k / 12f));
                Tube(b.At(Ground, foot), spine, t => wide * MathF.Pow(1.02f - t, 0.62f), 13, 2.8f, t => Warm(0.9f, 0.9f * MathF.Exp(-t * high / 1.3f)), null,
                    (t, a) => 0.35f + 1.3f * Noise.Layered(MathF.Cos(a) * 1.5f + turn, MathF.Sin(a) * 1.5f + t * high * 0.9f, 4, i) - 0.16f * (MathF.Floor(t * 5 + MathF.Sin(a + turn)) * 0.2f));
            }
        }

        /// <summary>Basalt that cooled into six-sided pillars, like steps.</summary>
        static void Columns(Builder b)
        {
            foreach ((float cx, float cz, float reach, float most) in new[] { (-15.5f, 14.5f, 4.2f, 6.5f), (-17.5f, -11.5f, 3.6f, 5.0f), (12.8f, 19.0f, 3.2f, 3.6f), (-16.8f, 2.5f, 2.2f, 2.2f), (-3.5f, 21.5f, 2.6f, 2.6f), (24f, 21f, 4f, 7f), (-24f, 24f, 5f, 9f) })
            {
                const float size = 0.52f;
                for (int row = -9; row <= 9; row++)
                for (int column = -9; column <= 9; column++)
                {
                    float x = (column + (row & 1) * 0.5f) * size * 1.76f, z = row * size * 1.53f, far = MathF.Sqrt(x * x + z * z) / reach;
                    if (far > 1) continue;
                    float high = most * (1 - far * far) * b.Range(0.65f, 1.05f) + 0.2f;
                    var foot = new Vector3(cx + x, Math.Min(Height(cx + x, cz + z), 0) - 0.3f, cz + z);
                    if (Math.Max(Math.Abs(foot.X) - 10.4f, Math.Abs(foot.Z) - 14.2f) < 0) continue;
                    Vector3 top = foot + new Vector3(0, high + 0.3f, 0);
                    float light = b.Range(0.8f, 1.2f), near = 0.55f * Step(-1, 2, Outside(foot.X, foot.Z));
                    MeshData mesh = b.At(Column, foot);
                    for (int s = 0; s < 6; s++)
                    {
                        float a = s * MathF.PI / 3 + MathF.PI / 6, e = a + MathF.PI / 3, m = (a + e) / 2;
                        Vector3 p = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * size * 0.98f, q = new Vector3(MathF.Cos(e), 0, MathF.Sin(e)) * size * 0.98f, outward = new Vector3(MathF.Cos(m), 0, MathF.Sin(m));
                        int first = mesh.Add(foot + p, outward, new Vector2(s * 0.2f + column, 0), Warm(light * 0.7f, near));
                        mesh.Add(foot + q, outward, new Vector2(s * 0.2f + 0.2f + column, 0), Warm(light * 0.7f, near));
                        mesh.Add(top + q, outward, new Vector2(s * 0.2f + 0.2f + column, high / 3), Gray(light));
                        mesh.Add(top + p, outward, new Vector2(s * 0.2f + column, high / 3), Gray(light));
                        mesh.Quad(first, first + 1, first + 2, first + 3);
                        int flat = mesh.Add(top, Vector3.UnitY, new Vector2(top.X, top.Z) / 3, Gray(light * 1.25f));
                        mesh.Add(top + p, Vector3.UnitY, new Vector2(top.X + p.X, top.Z + p.Z) / 3, Gray(light * 1.25f));
                        mesh.Add(top + q, Vector3.UnitY, new Vector2(top.X + q.X, top.Z + q.Z) / 3, Gray(light * 1.25f));
                        mesh.Triangle(flat, flat + 1, flat + 2);
                    }
                }
            }
        }

        /// <summary>Fires at the corners show that people come here to play.</summary>
        static void Arena(Builder b)
        {
            foreach ((float x, float z) in new[] { (-11.4f, -8.5f), (-11.4f, 8.5f), (-7.5f, 15.2f), (7.5f, 15.2f) })
                Jungle.Torch(b, On(x, z) - new Vector3(0, 0.1f, 0), Column);
        }

        /// <summary>The last daylight falls in through the opening.</summary>
        static void Beams(Builder b)
        {
            var down = -Vector3.Normalize(new Vector3(0.22f, 0.86f, -0.40f));
            for (int i = 0; i < 5; i++)
            {
                float x = -20 + i * 7.5f, z = 20 + 5 * MathF.Sin(i * 2.1f), wide = 6 + i % 3 * 2;
                Card(b.At(Light, new Vector3(0, 0, 24), false), new Vector3(x, 0, z) + down * 3, new Vector3(wide, 0, 0), -down * 46, Gray(1), null, -Vector3.UnitZ);
            }
        }
    }
}
