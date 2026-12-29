using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using static Volleyball.Places.Shapes;

namespace Volleyball.Places
{
    /// <summary>
    /// A clearing deep in a jungle. The camera behind the court looks at a waterfall and its pool. The camera at the side looks at the
    /// steps of an old temple that the trees have grown over.
    /// </summary>
    static class Jungle
    {
        const float PoolLevel = -0.42f;

        static readonly Paint
            Sand = new Paint { Picture = "sand", Bumps = 1, Prints = true, Shine = 0.05f, Tint = new Vector3(0.84f, 0.83f, 0.80f) },
            Soil = new Paint { Picture = "jungle_floor", Bumps = 1, Tint = new Vector3(1.15f, 1.15f, 1.05f) },
            Rock = new Paint { Picture = "mossy_rock", Bumps = 1, Tint = new Vector3(1.35f, 1.32f, 1.28f) },
            Carved = new Paint { Picture = "carved", Bumps = 1.2f, Tint = new Vector3(1.75f, 1.65f, 1.5f) },
            Blocks = new Paint { Picture = "pavers", Bumps = 1.2f, Tint = new Vector3(0.92f, 0.95f, 0.76f) },
            Canopy = new Paint { Picture = "treetops", Bumps = 1 },
            Falls = new Paint { Picture = "waterfall", Flow = 0.55f, Tint = new Vector3(1.1f) },
            Light = new Paint { Picture = "shaft", Flow = 0.0001f, Solid = 0.22f, Tint = new Vector3(0.95f, 0.90f, 0.62f) },
            Spray = new Paint { Picture = "shaft", Flow = 0.0001f, Solid = 0.30f, Tint = new Vector3(0.75f, 0.80f, 0.80f) },
            Flame = new Paint { Cut = true, Wind = 0.35f, Glow = 0, Hot = 1.2f },
            Orchid = new Paint { Cut = true, Glow = 0.4f, Wind = 0.03f };

        public static Scenery Build()
        {
            var place = new Scenery
            {
                Sky = "sky_jungle",
                Sun = Vector3.Normalize(new Vector3(0.30f, 0.80f, -0.36f)), SunColor = new Vector3(1f, 0.95f, 0.78f), SunPower = 1.85f,
                Above = new Vector3(0.62f, 0.70f, 0.72f), Around = new Vector3(0.56f, 0.63f, 0.54f), Below = new Vector3(0.38f, 0.38f, 0.26f),
                Fog = new Vector3(0.66f, 0.80f, 0.72f), High = new Vector3(0.12f, 0.30f, 0.24f), Mirror = new Vector3(0.30f, 0.50f, 0.42f), FogFrom = 24, FogTo = 170, Wind = 0.45f, Saturation = 22, Contrast = 8, Dust = new Vector3(0.82f, 0.73f, 0.56f),
                Lines = new Vector3(0.78f, 0.17f, 0.08f), Tape = new Vector3(0.96f, 0.78f, 0.16f), Posts = new Vector3(0.42f, 0.29f, 0.17f)
            };
            var b = new Builder(21);
            Ground(place);
            Cliff(b);
            Temple(b);
            Giants(b);
            Floor(b);
            Wall(place, b);
            Beams(b);
            place.Water = Pool();
            b.Finish(place);
            return place;
        }

        static void Add(Scenery place, string name, Paint paint, MeshData shape) => place.Pieces.Add(new Piece { Name = name, Paint = paint, Shape = shape });

        /// <summary>Above 0 in the pool and in the stream that runs out of it to the right.</summary>
        static float InPool(float x, float z)
        {
            float bend = (Noise.Layered(x * 0.13f, z * 0.13f, 3, 5) - 0.5f) * 5;
            float pool = 1 - MathF.Sqrt(MathF.Pow((x + 1) / 13.5f, 2) + MathF.Pow((z - 27.5f) / 8f, 2));
            float stream = 3.2f - Math.Abs(z - 24.5f - 3 * MathF.Sin(x * 0.12f)) + (x < 6 ? -(6 - x) : 0);
            return Math.Max(pool * 8, stream) + bend * 0.45f;
        }

        static float Height(float x, float z)
        {
            float outside = Math.Max(Math.Abs(x) - 10f, Math.Abs(z) - 13.5f);
            float rise = Step(0, 8, outside), bumps = Noise.Layered(x * 0.11f + 9, z * 0.11f, 3, 19);
            float land = rise * (bumps - 0.3f) * 1.3f + Step(12, 45, outside) * 5.5f;
            return Mix(land, PoolLevel - 1.1f, Step(-2.2f, 3, InPool(x, z)));
        }

        /// <summary>The sand ends in a ragged edge where the jungle creeps in.</summary>
        static float Overgrown(float x, float z) => Math.Max(Math.Abs(x) - 10.2f, Math.Abs(z) - 13.6f) + (Noise.Layered(x * 0.35f, z * 0.35f, 3, 31) - 0.5f) * 3.2f;

        static Vector3 On(float x, float z) => new Vector3(x, Height(x, z), z);

        static void Ground(Scenery place)
        {
            Vector3 SandTint(float x, float z) => Vector3.Lerp(Gray(0.96f + 0.08f * Noise.Layered(x * 0.1f, z * 0.1f, 3, 7)), new Vector3(0.62f, 0.56f, 0.46f), Step(-1.8f, 0.4f, Overgrown(x, z)));
            Add(place, "Sand", Sand, Land(Height, new Vector2(-15, -19), new Vector2(15, 19), 60, 76, 3, SandTint));
            Vector3 SoilTint(float x, float z) => Gray((0.72f + 0.5f * Noise.Layered(x * 0.12f, z * 0.12f, 3, 9)) * (1 - 0.45f * Step(-1.5f, 1.5f, InPool(x, z))));
            Add(place, "Jungle floor", Soil, Trim(Land(Height, new Vector2(-34, -30), new Vector2(34, 44), 150, 162, 3.2f, SoilTint, null, 0.02f), p => Overgrown(p.X, p.Z)));
            foreach ((float x1, float z1, float x2, float z2) in new[] { (-80f, -60f, -34f, 70f), (34f, -60f, 80f, 70f), (-34f, -60f, 34f, -30f), (-34f, 44f, 34f, 70f) })
                Add(place, "Jungle floor", Soil, Land(Height, new Vector2(x1, z1), new Vector2(x2, z2), (int)((x2 - x1) / 2.6f), (int)((z2 - z1) / 2.6f), 3.2f, SoilTint));
        }

        // ---------------------------------------------------------------- the waterfall

        const float FallX = -1.5f, FallZ = 35.2f, FallTop = 13.2f;

        static void Cliff(Builder b)
        {
            // The rock face itself, with broken ledges standing out of it.
            float Face(float x, float y)
            {
                float ledges = Noise.Layered(x * 0.16f, y * 0.34f + 7, 4, 77), channel = MathF.Exp(-MathF.Pow((x - FallX) / 2.9f, 2));
                float level = y / 13.5f;
                return 37.6f + level * 2.4f + 0.012f * x * x * (x > 0 ? 0.5f : -0.35f) - (ledges - 0.5f) * 6.5f + channel * 0.6f;
            }
            MeshData wall = b.At(Rock, new Vector3(0, 0, 38));
            const int across = 90, tall = 32;
            int start = wall.Points.Count;
            for (int r = 0; r <= tall; r++)
            for (int c = 0; c <= across; c++)
            {
                float x = Mix(-32, 32, c / (float)across), y = Mix(-1.5f, 14.5f, r / (float)tall), back = Math.Max(0, y - 13.2f) * 4;
                const float e = 0.25f;
                var normal = new Vector3(Face(x + e, y) - Face(x - e, y), Face(x, y + e) - Face(x, y - e), -2 * e);
                float deep = Step(-1.6f, 1.2f, Face(x, y) - (37.6f + y / 13.5f * 2.4f));
                wall.Add(new Vector3(x, Math.Min(y, 13.2f + (y - 13.2f) * 0.3f), Face(x, y) + back), Vector3.Normalize(normal), new Vector2(x, y * 1.1f) / 3.4f, Gray(1.0f - 0.5f * deep));
            }
            wall.Sheet(start, across + 1, tall + 1);
            for (int i = 0; i < 60; i++)
            {
                float x = b.Range(-27, 25), level = (float)b.Random.NextDouble(), y = level * 13.5f - 0.5f;
                float gap = Math.Abs(x - FallX), size = b.Range(1.2f, 3.2f) * (1 - 0.25f * level);
                // Leave a channel for the water.
                float z = 38.3f + level * 2.6f + 0.012f * x * x * (x > 0 ? 0.5f : -0.35f) + b.Range(-0.9f, 0.9f) + (gap < 3.4f ? 1.9f : 0);
                var at = new Vector3(x, y, z);
                Ball(b.At(Rock, at), at, new Vector3(size * b.Range(1.0f, 1.5f), size * b.Range(0.75f, 1.15f), size), 9, 2.8f, Gray(b.Range(0.7f, 1.0f) * (gap < 4 ? 0.72f : 1)), 0.42f, i + 60, b.Range(0, 6));
            }
            // The lip the water comes over, and stones that split it on the way down.
            foreach ((float x, float y, float z, float s) in new[] { (FallX - 3.1f, FallTop - 0.8f, FallZ + 1.0f, 1.7f), (FallX + 3.1f, FallTop - 0.6f, FallZ + 1.0f, 1.8f), (FallX - 1.3f, 5.2f, FallZ + 0.5f, 1.15f), (FallX + 1.7f, 3.0f, FallZ + 0.2f, 1.2f), (FallX - 2.6f, 1.2f, FallZ - 0.4f, 1.3f), (FallX + 2.9f, 0.6f, FallZ - 0.8f, 1.2f) })
                Ball(b.At(Rock, new Vector3(x, y, z)), new Vector3(x, y, z), new Vector3(s * 1.15f, s * 0.8f, s), 9, 2.8f, Gray(0.62f), 0.4f, (int)(x * 10 + y), x);

            void Sheet(float middle, float wide, float top, float bottom, float z, float reach, float shift)
            {
                MeshData mesh = b.At(Falls, new Vector3(0, 0, FallZ), false);
                const int rows = 16, columns = 6;
                int first = mesh.Points.Count;
                for (int r = 0; r <= rows; r++)
                for (int c = 0; c <= columns; c++)
                {
                    float t = r / (float)rows, s = c / (float)columns * 2 - 1;
                    float y = Mix(top, bottom, t * t * 0.45f + t * 0.55f), w = wide * (0.86f + 0.24f * t);
                    float push = reach * MathF.Pow(t, 0.5f) + 0.35f * (1 - s * s);
                    mesh.Add(new Vector3(middle + s * w / 2, y, z - push), Vector3.Normalize(new Vector3(s * 0.4f, 0.6f, -1)), new Vector2(shift + (s + 1) / 2, y / 5.5f + shift), Gray(1));
                }
                mesh.Sheet(first, columns + 1, rows + 1);
            }
            Sheet(FallX, 4.6f, FallTop, PoolLevel, FallZ + 0.3f, 1.3f, 0);
            Sheet(FallX - 0.5f, 3.2f, FallTop + 0.05f, PoolLevel, FallZ + 0.1f, 1.7f, 0.37f);
            Sheet(FallX + 1.0f, 2.2f, FallTop - 0.1f, PoolLevel, FallZ + 0.05f, 1.9f, 0.71f);
            // Spray where it lands.
            MeshData mist = b.At(Spray, new Vector3(0, 0, FallZ), false);
            for (int i = 0; i < 5; i++) Card(mist, new Vector3(FallX - 5.5f + i * 0.9f, PoolLevel - 1.2f, FallZ - 2.2f - i * 0.5f), new Vector3(7.5f, 0, 0), new Vector3(0, 4.4f, 0), Gray(1.1f), null, -Vector3.UnitZ);

            // Boulders around the water.
            for (int i = 0; i < 90; i++)
            {
                float x = b.Range(-19, 32), z = b.Range(16.5f, 34), pool = InPool(x, z);
                if (pool < -2.4f || pool > 1.2f || Math.Abs(x) < 11 && z < 17) continue;
                float size = b.Range(0.3f, 1.25f) * (z < 20 ? 0.7f : 1);
                Ball(b.At(Rock, On(x, z)), On(x, z) + new Vector3(0, size * 0.15f, 0), new Vector3(size * b.Range(0.9f, 1.4f), size * b.Range(0.5f, 0.85f), size), 7, 2.4f, Gray(b.Range(0.75f, 1.05f)), 0.4f, i, b.Range(0, 6));
            }
            // Ferns and hanging plants on the ledges.
            for (int i = 0; i < 60; i++)
            {
                float x = b.Range(-24, 22), level = (float)b.Random.NextDouble();
                if (Math.Abs(x - FallX) < 3.6f) continue;
                var at = new Vector3(x, 1 + level * 13, 35.4f + level * 2.4f);
                if (i % 3 == 0) Plants.Shrub(b, Plants.JungleLeaves, at, b.Range(1.4f, 2.6f), 14);
                else Plants.Rosette(b, Plants.Fern, at, 9, b.Range(1.1f, 1.7f), 0.5f, 0.6f, 1.7f);
            }
        }

        static Water Pool()
        {
            const float width = 64;
            var water = new Water { From = new Vector2(-24, 4), Width = width, Picture = new Vector4[Water.Size * Water.Size], Surface = new MeshData(), Waves = 0.25f, Shore = 0.30f };
            Parallel.For(0, Water.Size, row =>
            {
                for (int column = 0; column < Water.Size; column++)
                {
                    float x = water.From.X + (column + 0.5f) / Water.Size * width, z = water.From.Y + (row + 0.5f) / Water.Size * width;
                    float depth = Math.Max(0, PoolLevel - Height(x, z));
                    Vector3 color = Vector3.Lerp(new Vector3(0.36f, 0.58f, 0.44f), new Vector3(0.08f, 0.44f, 0.42f), Step(0, 0.9f, depth));
                    // White water under the falls.
                    float dx = (x - FallX) / 4.2f, dz = (z - FallZ + 2.6f) / 2.8f, churn = MathF.Exp(-(dx * dx + dz * dz)) * (0.5f + 1.0f * Noise.Layered(x * 0.9f, z * 0.9f, 3, 3));
                    color = Vector3.Lerp(color, new Vector3(0.88f, 0.96f, 0.95f), Math.Min(1, churn * 1.3f));
                    water.Picture[row * Water.Size + column] = new Vector4(color, Step(0, 0.5f, depth) * 0.90f);
                }
            });
            const int columns = 44, rows = 28;
            for (int r = 0; r <= rows; r++)
            for (int c = 0; c <= columns; c++)
                water.Surface.Add(new Vector3(Mix(-17, 38, c / (float)columns), PoolLevel, Mix(15.5f, 37.5f, r / (float)rows)), Vector3.UnitY, Vector2.Zero);
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                int i = r * (columns + 1) + c;
                Vector3 middle = (water.Surface.Points[i] + water.Surface.Points[i + columns + 2]) / 2;
                if (InPool(middle.X, middle.Z) > -4) water.Surface.Quad(i, i + columns + 1, i + columns + 2, i + 1);
            }
            return water;
        }

        // ---------------------------------------------------------------- the temple

        static void Temple(Builder b)
        {
            var at = new Vector3(-31, 0.2f, -0.5f);
            const int steps = 6;
            const float rise = 1.55f;
            for (int i = 0; i < steps; i++)
            {
                float half = 11.6f - i * 1.65f, y = i * rise;
                Box(b.At(i % 2 == 0 ? Blocks : Carved, at), at + new Vector3(0, y + rise * 0.5f - 0.15f, 0), new Vector3(half * 2, rise + 0.3f, half * 2), 3.4f, Gray(i % 2 == 0 ? 1.12f : 1.0f));
                Box(b.At(Blocks, at), at + new Vector3(0, y + rise - 0.05f, 0), new Vector3(half * 2 + 0.35f, 0.28f, half * 2 + 0.35f), 2.2f, Gray(1.2f));
            }
            // The steep stair up the front, between two low walls.
            float front = 11.6f, back = 11.6f - (steps - 1) * 1.65f;
            const int stairs = 27;
            for (int i = 0; i < stairs; i++)
            {
                float t = i / (float)(stairs - 1), x = Mix(front + 1.5f, back - 0.2f, t), y = (i + 1) * steps * rise / stairs;
                Box(b.At(Blocks, at), at + new Vector3(x / 2 + 0.01f, y / 2, 0), new Vector3(x, y, 4.4f), 2.2f, Gray(1.05f + 0.12f * (i % 2)));
            }
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 9; i++)
                {
                    float t = i / 8f, x = Mix(front + 1.7f, back, t), y = (i + 1) * steps * rise / 9 + 0.3f;
                    Box(b.At(Blocks, at), at + new Vector3(x / 2, y / 2, s * 2.65f), new Vector3(x, y, 0.95f), 2.2f, Gray(1.08f));
                }
                // Stone faces guard the bottom, with fires beside them.
                Guardian(b, at + new Vector3(front + 2.7f, 0, s * 3.6f));
                Torch(b, at + new Vector3(front + 3.4f, 0, s * 6.2f));
            }
            // The shrine on top, with a dark doorway.
            Vector3 top = at + new Vector3(0, steps * rise, 0);
            Box(b.At(Carved, at), top + new Vector3(0, 1.5f, 0), new Vector3(4.6f, 3.0f, 5.2f), 2.2f, Gray(1.05f));
            Box(b.At(Rock, at), top + new Vector3(0, 3.15f, 0), new Vector3(5.4f, 0.45f, 6.0f), 2.2f, Gray(1.15f), 0, 0, true);
            Box(b.At(Carved, at), top + new Vector3(0, 4.2f, 0), new Vector3(3.0f, 1.8f, 4.4f), 2.2f);
            Box(b.At(Rock, at), top + new Vector3(0, 5.2f, 0), new Vector3(3.4f, 0.35f, 4.8f), 2.2f, Gray(1.15f));
            Card(b.At(Dark, at, false), top + new Vector3(2.33f, 0.05f, -0.75f), new Vector3(0, 0, 1.5f), new Vector3(0, 2.2f, 0), null, null, Vector3.UnitX);

            // Plants have found every ledge.
            for (int i = 0; i < 75; i++)
            {
                int level = b.Random.Next(steps);
                float half = 11.6f - level * 1.65f - 0.5f, z = b.Range(-half, half), y = (level + 1) * rise;
                if (Math.Abs(z) < 3.6f) continue;
                Vector3 p = at + new Vector3(half, y, z);
                int kind = b.Random.Next(6);
                if (kind == 0) Plants.Rosette(b, Plants.Fern, p, 8, b.Range(0.8f, 1.3f), 0.42f, 0.8f, 1.6f);
                else if (kind == 1) Plants.Shrub(b, Plants.JungleLeaves, p, b.Range(0.8f, 1.7f), 10);
                else if (kind < 4) Vines(b, p + new Vector3(0.45f, 0.1f, 0), new Vector3(0, 0, 1), b.Range(1.2f, 3.0f));
                else Plants.Grass(b, Plants.Tuft, p, b.Range(0.5f, 0.9f));
            }
            // Blocks that have fallen off.
            for (int i = 0; i < 16; i++)
            {
                float z = b.Range(-15, 15), x = b.Range(-17.5f, -13.5f), s = b.Range(0.45f, 1.0f);
                if (Math.Abs(z) < 7.5f) continue;
                Box(b.At(i % 2 == 0 ? Carved : Rock, On(x, z)), On(x, z) + new Vector3(0, s * 0.3f, 0), new Vector3(s * 1.4f, s, s), 2.2f, null, b.Range(0, 3), b.Range(-0.3f, 0.3f));
            }
        }

        static readonly Paint Dark = new Paint { Tint = new Vector3(0.03f, 0.035f, 0.03f) };

        /// <summary>A carved standing stone, wider at the top.</summary>
        static void Guardian(Builder b, Vector3 at)
        {
            Box(b.At(Rock, at), at + new Vector3(0, 0.3f, 0), new Vector3(1.5f, 0.9f, 1.5f), 2.6f, Gray(1.1f));
            Box(b.At(Carved, at), at + new Vector3(0, 1.75f, 0), new Vector3(1.0f, 2.2f, 1.05f), 2.0f, Gray(1.1f));
            Box(b.At(Carved, at), at + new Vector3(0, 3.0f, 0), new Vector3(1.25f, 0.5f, 1.3f), 1.6f, Gray(1.15f), 0, 0, true);
            Box(b.At(Rock, at), at + new Vector3(0, 3.35f, 0), new Vector3(1.55f, 0.24f, 1.6f), 2.6f, Gray(1.2f), 0, 0, true);
            Box(b.At(Rock, at), at + new Vector3(0, 3.6f, 0), new Vector3(0.9f, 0.3f, 0.95f), 2.6f, Gray(1.1f));
        }

        internal static void Torch(Builder b, Vector3 at, Paint stone = null)
        {
            Tube(b.At(stone ?? Rock, at), new[] { at, at + new Vector3(0, 1.3f, 0), at + new Vector3(0, 1.45f, 0), at + new Vector3(0, 1.75f, 0) }, t => t < 0.5f ? 0.28f : t < 0.8f ? 0.24f : 0.52f, 10, 1.6f, _ => Gray(1.15f));
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f, r = 0.24f * MathF.Sqrt(i / 9f), high = b.Range(0.45f, 0.95f) * (1.15f - r * 2), w = b.Range(0.12f, 0.2f);
                Vector3 foot = at + new Vector3(MathF.Cos(a) * r, 1.72f, MathF.Sin(a) * r), side = new Vector3(MathF.Sin(a), 0, -MathF.Cos(a)) * w;
                MeshData mesh = b.At(Flame, at, false);
                int first = mesh.Add(foot - side * 0.7f, Vector3.UnitY, Vector2.Zero, new Vector3(1.35f, 0.95f, 0.30f));
                mesh.Add(foot + side * 0.7f, Vector3.UnitY, Vector2.Zero, new Vector3(1.35f, 0.95f, 0.30f));
                mesh.Add(foot + side + new Vector3(0, high * 0.4f, 0), Vector3.UnitY, Vector2.Zero, new Vector3(1.35f, 0.62f, 0.08f), 0.4f);
                mesh.Add(foot - side + new Vector3(0, high * 0.4f, 0), Vector3.UnitY, Vector2.Zero, new Vector3(1.35f, 0.62f, 0.08f), 0.4f);
                mesh.Add(foot + new Vector3(0, high, 0), Vector3.UnitY, Vector2.Zero, new Vector3(1.2f, 0.25f, 0.02f), 1);
                mesh.Quad(first, first + 1, first + 2, first + 3);
                mesh.Triangle(first + 3, first + 2, first + 4);
            }
        }

        // ---------------------------------------------------------------- plants

        /// <summary>A curtain of leaves hanging straight down.</summary>
        static void Vines(Builder b, Vector3 top, Vector3 along, float length)
        {
            MeshData mesh = b.At(Plants.Vine, top);
            float wide = length * 0.25f, light = b.Range(0.8f, 1.15f);
            Vector3 right = along * wide, face = Vector3.Normalize(Vector3.Cross(along, Vector3.UnitY)) + new Vector3(0, 0.3f, 0);
            int first = mesh.Points.Count;
            for (int r = 0; r <= 5; r++)
            for (int c = 0; c <= 1; c++)
            {
                float t = r / 5f;
                mesh.Add(top - new Vector3(0, length * t, 0) + right * (c - 0.5f), Vector3.Normalize(face), new Vector2(c, 1 - t), Gray(light), t * 1.6f);
            }
            mesh.Sheet(first, 2, 6);
        }

        /// <summary>A forest giant: roots like walls at the foot, a trunk wrapped in vines, and leaves far overhead.</summary>
        static void Giant(Builder b, float x, float z, float size, float high)
        {
            Vector3 foot = On(x, z) - new Vector3(0, 0.3f, 0);
            float turn = b.Range(0, 6);
            var spine = new List<Vector3>();
            for (int i = 0; i <= 14; i++)
            {
                float t = i / 14f;
                spine.Add(foot + new Vector3(MathF.Sin(t * 2 + turn) * 0.5f * t, high * MathF.Pow(t, 1.35f), MathF.Cos(t * 2 + turn) * 0.5f * t));
            }
            const int roots = 6;
            Tube(b.At(Plants.JungleBark, foot), spine, t => size * (0.52f - 0.14f * t), 36, 3.4f, t => Gray(0.75f + 0.25f * Step(0, 0.1f, t)),
                null, (t, a) => 1 + 2.6f * MathF.Exp(-t * 13) * MathF.Pow(0.5f + 0.5f * MathF.Cos(a * roots + turn), 3) + 0.05f * MathF.Sin(a * 5 + t * 20));
            Vector3 top = spine[14];
            for (int i = 0; i < 6; i++)
            {
                float a = turn + i * MathF.PI / 3, reach = b.Range(4.2f, 6.2f);
                Vector3 end = top + new Vector3(MathF.Cos(a) * reach, b.Range(1.0f, 3.4f), MathF.Sin(a) * reach);
                Tube(b.At(Plants.JungleBark, foot), new[] { top - new Vector3(0, 0.6f, 0), Vector3.Lerp(top, end, 0.5f) + new Vector3(0, 0.8f, 0), end }, t => size * 0.24f * (1 - 0.6f * t), 7, 3);
                Plants.Crown(b, b.At(Plants.JungleLeaves, foot), end + new Vector3(0, 0.6f, 0), new Vector3(3.4f, 2.0f, 3.4f), 52, 2.3f, Gray(b.Range(0.9f, 1.1f)), 0.42f);
                if (i % 2 == 0) for (int k = 0; k < 3; k++) Vines(b, end + new Vector3(b.Range(-2, 2), -0.8f, b.Range(-2, 2)), new Vector3(MathF.Cos(a * 3 + k), 0, MathF.Sin(a * 3 + k)), b.Range(3.5f, 7.5f));
            }
            Plants.Crown(b, b.At(Plants.JungleLeaves, foot), top + new Vector3(0, 2.6f, 0), new Vector3(4.2f, 2.4f, 4.2f), 60, 2.4f, Gray(1.05f), 0.42f);
            // Creepers and leaves growing on the bark.
            for (int i = 0; i < 9; i++)
            {
                float a = b.Range(0, 6.28f), y = b.Range(1.6f, high * 0.75f), t = MathF.Pow(y / high, 1 / 1.35f);
                Vector3 p = Vector3.Lerp(foot, top, 0) + new Vector3(MathF.Sin(t * 2 + turn) * 0.5f * t, y, MathF.Cos(t * 2 + turn) * 0.5f * t) + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * size * 0.55f;
                if (i % 3 == 0) Vines(b, p + new Vector3(0, 1.4f, 0), new Vector3(-MathF.Sin(a), 0, MathF.Cos(a)), b.Range(2.4f, 4.5f));
                else Plants.Rosette(b, i % 3 == 1 ? Plants.Fern : Plants.Banana, p, 7, b.Range(0.7f, 1.2f), 0.34f, 0.8f, 1.6f, 0, null, false);
            }
        }

        static void Giants(Builder b)
        {
            foreach ((float x, float z, float s, float h) in new[]
            {
                (-15.8f, 14.2f, 1.7f, 15f), (-15.4f, -12.4f, 1.55f, 16f), (17.2f, 18.6f, 1.6f, 16f), (-23.5f, 20f, 1.8f, 18f), (-21f, -21f, 1.7f, 17f), (24f, 27f, 1.5f, 17f),
                (25.5f, -4f, 1.7f, 17f), (25f, 12f, 1.5f, 16f), (24f, -19f, 1.7f, 17f), (8f, -26f, 1.7f, 16f), (-8f, -27f, 1.6f, 17f)
            }) Giant(b, x, z, s, h);
            // Two branches reach over the court from behind the cameras and throw broken shade on the sand.
            foreach ((float x, float y, float z) in new[] { (7.5f, 15.5f, -9.5f), (11.5f, 15.0f, -3.5f), (1.5f, 16.5f, -14f) })
                Plants.Crown(b, b.At(Plants.JungleLeaves, new Vector3(x, 0, z)), new Vector3(x, y, z), new Vector3(3.2f, 1.2f, 3.2f), 34, 2.0f, Gray(1), 0.45f);
        }

        /// <summary>What grows near the ground, thicker the further it is from the court.</summary>
        static void Floor(Builder b)
        {
            bool Free(float x, float z, float room)
            {
                if (InPool(x, z) > -1.2f || Overgrown(x, z) < room) return false;
                // Keep the way to the temple open, and both cameras' views.
                if (x < -12 && x > -19 && Math.Abs(z) < 7.6f || x < -19 && x > -44 && Math.Abs(z + 0.5f) < 12.5f) return false;
                return x < 5 || Math.Abs(z) > 13 + (21 - x) * 0.4f || x > 22;
            }
            for (int i = 0; i < 1500; i++)
            {
                float x = b.Range(-34, 34), z = b.Range(-32, 34);
                float room = Overgrown(x, z);
                if (!Free(x, z, 0.5f)) continue;
                // Behind the court, tall plants would stand in front of the camera.
                bool low = z < -11 && z > -21 && Math.Abs(x) < 13 || room < 2.2f || z > 13 && z < 21 && Math.Abs(x) < 12;
                double kind = b.Random.NextDouble();
                Vector3 at = On(x, z);
                if (low)
                {
                    if (kind < 0.42) Plants.Grass(b, Plants.Tuft, at, b.Range(0.35f, 0.7f));
                    else if (kind < 0.62) Plants.Rosette(b, Plants.Fern, at, 8, b.Range(0.5f, 0.85f), 0.30f, 0.75f, 1.5f);
                    else if (kind < 0.70) Flowers(b, at);
                    continue;
                }
                if (kind < 0.24) Plants.Rosette(b, Plants.Fern, at, 11, b.Range(1.1f, 1.8f), 0.55f, 0.95f, 1.5f);
                else if (kind < 0.36) Plants.Rosette(b, Plants.Banana, at, 9, b.Range(2.0f, 3.0f), 0.70f, 1.15f, 1.3f, b.Range(0.8f, 2.2f));
                else if (kind < 0.54) Plants.BigLeaves(b, Plants.Monstera, at, 8, b.Range(0.7f, 1.1f), b.Range(0.7f, 1.3f));
                else if (kind < 0.80) Plants.Shrub(b, Plants.JungleLeaves, at, b.Range(1.2f, 3.0f), 16);
                else if (kind < 0.86) Flowers(b, at);
                else if (kind < 0.90) Plants.Palm(b, at, b.Range(3.5f, 7), b.Range(0.3f, 1.5f), b.Range(0, 6), false);
                else Plants.Grass(b, Plants.Tuft, at, b.Range(0.6f, 1.1f));
            }
        }

        /// <summary>Bright flowers on thin stems.</summary>
        static void Flowers(Builder b, Vector3 at)
        {
            Vector3[] colors = { new Vector3(0.95f, 0.30f, 0.18f), new Vector3(0.92f, 0.34f, 0.62f), new Vector3(0.98f, 0.78f, 0.22f), new Vector3(0.70f, 0.42f, 0.90f) };
            Vector3 color = colors[b.Random.Next(colors.Length)];
            Plants.Grass(b, Plants.Tuft, at, 0.5f);
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = at + new Vector3(b.Range(-0.3f, 0.3f), b.Range(0.3f, 0.6f), b.Range(-0.3f, 0.3f));
                MeshData mesh = b.At(Orchid, at, false);
                for (int k = 0; k < 5; k++)
                {
                    float a = k * 1.2566f + i, s = 0.085f;
                    var outward = new Vector3(MathF.Cos(a), 0.45f, MathF.Sin(a));
                    var side = new Vector3(-MathF.Sin(a), 0, MathF.Cos(a));
                    int first = mesh.Add(p, Vector3.UnitY, Vector2.Zero, color * 0.6f, 0.5f);
                    mesh.Add(p + outward * s * 0.7f + side * s * 0.45f, Vector3.UnitY, Vector2.Zero, color, 0.5f);
                    mesh.Add(p + outward * s * 1.3f, Vector3.UnitY, Vector2.Zero, color, 0.5f);
                    mesh.Add(p + outward * s * 0.7f - side * s * 0.45f, Vector3.UnitY, Vector2.Zero, color, 0.5f);
                    mesh.Quad(first, first + 1, first + 2, first + 3);
                }
            }
        }

        /// <summary>Everything further back: walls of leaves fading into the mist, then hills covered in trees.</summary>
        static void Wall(Scenery place, Builder b)
        {
            for (int ring = 0; ring < 3; ring++)
            for (int i = 0; i < 54; i++)
            {
                float a = (i + b.Range(-0.3f, 0.3f)) / 54f * 2 * MathF.PI, r = 38 + ring * 9 + b.Range(-2, 2), x = MathF.Cos(a) * r * 1.05f, z = MathF.Sin(a) * r + 2;
                if (z > 30 && Math.Abs(x) < 24 && ring == 0) continue;
                float size = b.Range(4.2f, 6.4f), high = 4 + ring * 6.5f + b.Range(-1.5f, 2.5f);
                Plants.Crown(b, b.At(Plants.JungleLeaves, new Vector3(x, 0, z), false), new Vector3(x, high, z), new Vector3(size, size * 1.1f, size), 34, size * 0.75f, Gray(b.Range(0.8f, 1.05f)), 0.38f);
                if (ring == 1 && i % 2 == 0) Tube(b.At(Plants.JungleBark, new Vector3(x, 0, z), false), new Vector3(x * 0.93f, 0, z * 0.93f), new Vector3(x * 0.93f, high + 2, z * 0.93f), 0.5f, 8, 3.4f, Gray(0.8f));
            }
            // Close the gap where the stream leaves.
            for (int i = 0; i < 12; i++)
            {
                var at = new Vector3(b.Range(33, 41), b.Range(1, 9), b.Range(15, 34));
                Plants.Crown(b, b.At(Plants.JungleLeaves, at, false), at, new Vector3(4, 4.4f, 4), 34, 3.2f, Gray(b.Range(0.8f, 1)), 0.38f);
            }
            // The forest on top of the cliff.
            for (int i = 0; i < 44; i++)
            {
                float x = b.Range(-28, 26), z = b.Range(40, 48), size = b.Range(2.6f, 4.6f);
                if (Math.Abs(x - FallX) < 3.5f && z < 44) continue;
                Plants.Crown(b, b.At(Plants.JungleLeaves, new Vector3(x, 0, z), false), new Vector3(x, 13.5f + b.Range(0, 5), z), new Vector3(size, size * 0.9f, size), 34, size * 0.7f, Gray(b.Range(0.85f, 1.1f)), 0.4f);
            }
            float Hill(float x, float z)
            {
                float r = MathF.Sqrt(x * x + z * z);
                return Step(58, 150, r) * (30 + 46 * Noise.Layered(x * 0.013f + 3, z * 0.013f, 4, 23)) + 4;
            }
            Add(place, "Hills", Canopy, Land(Hill, new Vector2(-260, -260), new Vector2(260, 260), 60, 60, 16, null, (x, z) => x * x + z * z > 56 * 56));
        }

        /// <summary>Sunlight coming down through the leaves in beams.</summary>
        static void Beams(Builder b)
        {
            var sun = Vector3.Normalize(new Vector3(0.30f, 0.80f, -0.36f));
            foreach ((float x, float z, float w) in new[] { (-14f, 9f, 3.2f), (-17f, -8.5f, 3.8f), (-12.5f, 18.5f, 3.0f), (-20f, 4f, 4.2f), (9.5f, 20.5f, 3.4f), (3.5f, 26f, 4.4f), (-7.5f, 25f, 3.6f), (15f, 23f, 3.8f) })
                foreach (float turn in new[] { 0.35f, 1.9f })
                {
                    Vector3 right = new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn)) * w, foot = new Vector3(x, -0.6f, z) - right / 2;
                    Card(b.At(Light, new Vector3(x, 0, z), false), foot, right, sun * 17f, Gray(1), null, Vector3.UnitY);
                }
        }
    }
}
