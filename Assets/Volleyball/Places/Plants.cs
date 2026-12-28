using System;
using System.Collections.Generic;
using System.Numerics;
using static Volleyball.Places.Shapes;

namespace Volleyball.Places
{
    /// <summary>Grows trees and smaller plants. Leaves are pictures on bent sheets.</summary>
    static class Plants
    {
        public static Paint Leaf(string picture, float wind = 0.05f, float glow = 0.5f, Vector3? tint = null, float shine = 0.25f) =>
            new Paint { Picture = picture, Cut = true, Wind = wind, Glow = glow, Shine = shine, Tint = tint ?? Vector3.One };

        public static readonly Paint
            PalmBark = new Paint { Picture = "palm_bark", Bumps = 1 },
            OakBark = new Paint { Picture = "oak_bark", Bumps = 1 },
            JungleBark = new Paint { Picture = "jungle_bark", Bumps = 1, Tint = new Vector3(1.6f, 1.5f, 1.4f) },
            Coconut = new Paint { Tint = new Vector3(0.34f, 0.36f, 0.14f), Shine = 0.3f },
            PalmLeaf = Leaf("palm_leaf", 0.10f, 0.55f, null, 0.42f),
            Fern = Leaf("fern", 0.03f, 0.5f),
            Banana = Leaf("banana", 0.06f, 0.75f, null, 0.4f),
            Monstera = Leaf("monstera", 0.03f, 0.45f, null, 0.5f),
            Bush = Leaf("bush", 0.03f, 0.45f, null, 0.35f),
            Hibiscus = Leaf("hibiscus", 0.03f, 0.45f, null, 0.35f),
            OakLeaves = Leaf("oak_leaves", 0.05f, 0.6f, null, 0.06f),
            GoldLeaves = Leaf("oak_leaves", 0.05f, 0.7f, new Vector3(2.7f, 1.12f, 0.45f), 0.06f),
            JungleLeaves = Leaf("jungle_leaves", 0.05f, 0.5f, null, 0.4f),
            Tuft = Leaf("tuft", 0.05f, 0.5f),
            DuneGrass = Leaf("dune_grass", 0.07f, 0.5f),
            Vine = Leaf("vine", 0.06f, 0.5f);

        /// <summary>A long leaf that rises and then bends down under its own weight, folded along the middle.</summary>
        public static void Frond(MeshData mesh, Vector3 start, float around, float up, float length, float width, float droop, Vector3 tint, float sway = 1, float fold = 0.30f, int rows = 8, float twist = 0)
        {
            var outward = new Vector3(MathF.Cos(around), 0, MathF.Sin(around));
            var level = new Vector3(-outward.Z, 0, outward.X);
            int first = mesh.Points.Count;
            Vector3 position = start;
            float angle = up;
            for (int r = 0; r <= rows; r++)
            {
                float t = r / (float)rows;
                Vector3 along = outward * MathF.Cos(angle) + Vector3.UnitY * MathF.Sin(angle);
                Vector3 normal = Vector3.UnitY * MathF.Cos(angle) - outward * MathF.Sin(angle);
                Vector3 sideways = Vector3.Transform(level, Quaternion.CreateFromAxisAngle(along, twist * t));
                normal = Vector3.Normalize(Vector3.Transform(normal, Quaternion.CreateFromAxisAngle(along, twist * t)));
                float light = 0.62f + 0.38f * Step(0, 0.35f, t);
                for (int s = -1; s <= 1; s++)
                {
                    Vector3 point = position + sideways * (s * width / 2) - normal * (Math.Abs(s) * width / 2 * fold);
                    mesh.Add(point, Vector3.Normalize(normal + sideways * (s * fold) + Vector3.UnitY * 0.25f), new Vector2(s * 0.5f + 0.5f, 0.005f + 0.99f * t), tint * light, sway * t * t);
                }
                position += along * (length / rows);
                angle -= droop / rows * (0.45f + 1.3f * t);
            }
            mesh.Sheet(first, 3, rows + 1);
        }

        public static void Palm(Builder b, Vector3 foot, float height, float lean, float toward, bool full = true)
        {
            var spine = new List<Vector3>();
            float curl = b.Range(-0.5f, 0.5f);
            const int rings = 14;
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings, reach = lean * MathF.Pow(t, 1.6f), a = toward + curl * t;
                spine.Add(foot + new Vector3(MathF.Cos(a) * reach, height * t - 0.3f * (1 - t), MathF.Sin(a) * reach));
            }
            float thick = b.Range(0.9f, 1.15f);
            Tube(b.At(PalmBark, foot), spine, t => thick * (0.135f + 0.045f * (1 - t) + 0.13f * MathF.Exp(-t * 16)), 9, 1.9f, t => Gray(0.62f + 0.38f * Step(0, 0.08f, t) - 0.35f * Step(0.93f, 1, t)));

            Vector3 top = spine[rings];
            MeshData leaves = b.At(PalmLeaf, foot);
            int fronds = full ? 30 : 20;
            for (int f = 0; f < fronds; f++)
            {
                // Young leaves stand up in the middle, and old ones hang down and turn yellow.
                float age = f / (float)(fronds - 1), around = f * 2.39996f + b.Range(-0.25f, 0.25f);
                Vector3 tint = Vector3.Lerp(new Vector3(1.10f, 1.12f, 0.95f), new Vector3(1.0f, 0.90f, 0.72f), age * age) * b.Range(0.86f, 1.1f);
                if (age > 0.93f) tint = new Vector3(1.55f, 1.0f, 0.62f) * 0.85f;
                Frond(leaves, top + new Vector3(0, 0.05f, 0), around, 1.30f - 1.55f * age + b.Range(-0.12f, 0.12f), b.Range(3.3f, 4.3f) * (0.8f + 0.2f * MathF.Sin(age * 3.1f)), b.Range(1.15f, 1.4f), b.Range(1.2f, 1.75f), tint, 1, b.Range(0.25f, 0.6f), 8, b.Range(-0.5f, 0.5f));
            }
            if (!full) return;
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.1f + curl;
                Ball(b.At(Coconut, foot), top + new Vector3(MathF.Cos(a) * 0.24f, -0.16f - 0.07f * (i % 2), MathF.Sin(a) * 0.24f), new Vector3(0.12f, 0.145f, 0.12f), 5, 1, Gray(0.8f + 0.1f * (i % 3)));
            }
        }

        /// <summary>A round mass of leaf pictures. Their light comes from which side of the mass they're on, so it looks solid.</summary>
        public static void Crown(Builder b, MeshData mesh, Vector3 middle, Vector3 size, int count, float card, Vector3 tint, float below = 0.45f)
        {
            for (int i = 0; i < count; i++)
            {
                // Spread evenly over a ball, mostly near its surface.
                float y = 1 - 2 * (i + 0.5f) / count, a = i * 2.39996f + b.Range(-0.4f, 0.4f), flat = MathF.Sqrt(1 - y * y);
                var d = new Vector3(flat * MathF.Cos(a), y, flat * MathF.Sin(a));
                float depth = MathF.Pow((float)b.Random.NextDouble(), 0.5f) * 0.55f + 0.45f;
                Vector3 at = middle + d * size * depth;
                Vector3 look = Vector3.Normalize(d + new Vector3(b.Range(-0.7f, 0.7f), b.Range(-0.4f, 0.8f), b.Range(-0.7f, 0.7f)));
                Vector3 right = Vector3.Normalize(Vector3.Cross(Math.Abs(look.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY, look)), up = Vector3.Cross(look, right);
                float spin = b.Range(0, 6.28f), half = card * b.Range(0.75f, 1.2f) / 2;
                Vector3 r = (right * MathF.Cos(spin) + up * MathF.Sin(spin)) * half, u = (up * MathF.Cos(spin) - right * MathF.Sin(spin)) * half;
                Vector3 normal = Vector3.Normalize(d + Vector3.UnitY * 0.35f);
                float light = Mix(below, 1, Step(-0.9f, 0.7f, d.Y * depth)) * Mix(0.55f, 1.05f, Step(0.45f, 1, depth)) * b.Range(0.88f, 1.1f);
                int first = mesh.Add(at - r - u, normal, new Vector2(0, 0), tint * light, 0.8f);
                mesh.Add(at + r - u, normal, new Vector2(1, 0), tint * light, 1);
                mesh.Add(at + r + u, normal, new Vector2(1, 1), tint * light, 0.8f);
                mesh.Add(at - r + u, normal, new Vector2(0, 1), tint * light, 1);
                mesh.Quad(first, first + 1, first + 2, first + 3);
            }
        }

        /// <summary>A spreading tree. Branches fork, and each last fork carries a ball of leaves.</summary>
        public static void Tree(Builder b, Vector3 foot, float height, float spread, Paint bark, Paint leaves, float card = 1.5f, int cards = 26, float trunk = 0.3f, float bare = 0.3f, Vector3? tint = null)
        {
            MeshData wood = b.At(bark, foot), green = b.At(leaves, foot);
            Vector3 color = tint ?? Vector3.One;
            void Branch(Vector3 from, Vector3 way, float length, float thick, int level)
            {
                var spine = new List<Vector3> { from };
                Vector3 at = from, going = way;
                const int bits = 4;
                for (int i = 0; i < bits; i++)
                {
                    going = Vector3.Normalize(going + new Vector3(b.Range(-0.16f, 0.16f), 0.05f, b.Range(-0.16f, 0.16f)));
                    at += going * (length / bits);
                    spine.Add(at);
                }
                float low = level == 0 ? 0.55f : 0.8f;
                Tube(wood, spine, t => thick * (1 - 0.42f * t) * (level == 0 ? 1 + 0.9f * MathF.Exp(-t * 9) : 1), level == 0 ? 10 : 6, 1.6f, t => Gray(Mix(low, 0.78f, Step(0, 0.2f, t))));
                if (level == 2)
                {
                    float ball = spread * b.Range(0.30f, 0.40f);
                    float high = Step(height * 0.35f, height, at.Y - foot.Y);
                    Crown(b, green, at + going * ball * 0.4f, new Vector3(ball, ball * 0.78f, ball), cards, card, color * Mix(0.74f, 1.06f, high) * b.Range(0.92f, 1.06f));
                    return;
                }
                int forks = level == 0 ? 5 : 3;
                float turn = b.Range(0, 6.28f);
                for (int i = 0; i < forks; i++)
                {
                    float a = turn + i * 2 * MathF.PI / forks + b.Range(-0.35f, 0.35f);
                    bool middle = i == 0 && level == 0;
                    float open = middle ? 0.12f : level == 0 ? b.Range(0.75f, 1.05f) : b.Range(0.45f, 0.85f);
                    Vector3 out2 = Vector3.Normalize(going * MathF.Cos(open) + new Vector3(MathF.Cos(a), 0.12f, MathF.Sin(a)) * MathF.Sin(open));
                    Vector3 start = level == 0 && !middle ? Vector3.Lerp(spine[3], at, b.Range(0.1f, 1)) : at;
                    Branch(start, out2, length * (level == 0 ? spread / height * b.Range(0.95f, 1.25f) / Math.Max(bare, 0.25f) * 0.33f : b.Range(0.55f, 0.75f)), thick * (level == 0 ? 0.5f : 0.55f), level + 1);
                }
            }
            Branch(foot - new Vector3(0, 0.2f, 0), Vector3.UnitY, height * bare * 1.35f, trunk, 0);
        }

        /// <summary>Leaves growing out of one spot in the ground: ferns, banana plants and the like.</summary>
        public static void Rosette(Builder b, Paint leaf, Vector3 foot, int count, float length, float width, float up, float droop, float stem = 0, Vector3? tint = null, bool shadow = true, float fold = 0.25f)
        {
            MeshData mesh = b.At(leaf, foot, shadow);
            float turn = b.Range(0, 6.28f);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Math.Max(1, count - 1), a = turn + i * 2.39996f;
                float size = b.Range(0.8f, 1.15f);
                Vector3 start = foot + new Vector3(MathF.Cos(a) * 0.05f, stem * b.Range(0.85f, 1), MathF.Sin(a) * 0.05f);
                Frond(mesh, start, a, up * (1.15f - 0.45f * t) + b.Range(-0.12f, 0.12f), length * size, width * size, droop * b.Range(0.8f, 1.2f), (tint ?? Vector3.One) * b.Range(0.85f, 1.1f), 0.8f, fold, 6);
            }
        }

        /// <summary>Big single leaves on stalks, like monstera and taro.</summary>
        public static void BigLeaves(Builder b, Paint leaf, Vector3 foot, int count, float size, float high, Vector3? tint = null)
        {
            MeshData mesh = b.At(leaf, foot);
            float turn = b.Range(0, 6.28f);
            for (int i = 0; i < count; i++)
            {
                float a = turn + i * 2.39996f, s = size * b.Range(0.7f, 1.15f), h = high * b.Range(0.5f, 1.1f), reach = b.Range(0.15f, 0.5f) * high;
                var outward = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                Frond(mesh, foot + outward * reach + new Vector3(0, h, 0) - outward * s * 0.15f, a, 0.15f, s, s, 1.0f, (tint ?? Vector3.One) * b.Range(0.8f, 1.1f), 0.8f, 0.18f, 4);
                Tube(b.At(JungleStem, foot, false), foot, foot + outward * (reach + s * 0.05f) + new Vector3(0, h, 0), 0.014f, 4);
            }
        }

        static readonly Paint JungleStem = new Paint { Tint = new Vector3(0.24f, 0.36f, 0.13f), Shine = 0.3f };

        public static void Shrub(Builder b, Paint leaves, Vector3 foot, float size, int cards = 16, Vector3? tint = null) =>
            Crown(b, b.At(leaves, foot), foot + new Vector3(0, size * 0.45f, 0), new Vector3(size * 0.72f, size * 0.55f, size * 0.72f), cards, size * 0.95f, tint ?? Vector3.One, 0.40f);

        /// <summary>Crossed pictures of grass, growing straight up.</summary>
        public static void Grass(Builder b, Paint leaf, Vector3 foot, float size, Vector3? tint = null)
        {
            MeshData mesh = b.At(leaf, foot, false);
            float turn = b.Range(0, 3.14f);
            for (int i = 0; i < 3; i++)
            {
                float a = turn + i * MathF.PI / 3;
                var right = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * size;
                Vector3 color = (tint ?? Vector3.One) * b.Range(0.9f, 1.08f), up = new Vector3(b.Range(-0.15f, 0.15f), 1, b.Range(-0.15f, 0.15f)) * size * 0.85f;
                int first = mesh.Add(foot - right / 2, Vector3.UnitY, new Vector2(0, 0), color * 0.6f);
                mesh.Add(foot + right / 2, Vector3.UnitY, new Vector2(1, 0), color * 0.6f);
                mesh.Add(foot + right / 2 + up, Vector3.UnitY, new Vector2(1, 1), color, 1);
                mesh.Add(foot - right / 2 + up, Vector3.UnitY, new Vector2(0, 1), color, 1);
                mesh.Quad(first, first + 1, first + 2, first + 3);
            }
        }
    }
}
