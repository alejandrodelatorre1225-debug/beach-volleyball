using System;
using System.Numerics;

namespace Volleyball.Beach
{
    /// <summary>Grows palm trees from a seed, so every tree is a little different.</summary>
    public static class Palm
    {
        /// <summary>Makes the trunk and the leaves as separate shapes, because they use different materials.</summary>
        public static (MeshData trunk, MeshData leaves) Grow(int seed)
        {
            var random = new Random(seed);
            float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);

            float height = Range(6.5f, 9.5f), lean = Range(0.8f, 2.4f);
            var trunk = new MeshData();
            var leaves = new MeshData();

            Vector3 Spine(float t) => new Vector3(lean * t * t, height * t, lean * 0.25f * MathF.Sin(t * 3));

            const int rings = 26, sides = 8;
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                Vector3 center = Spine(t);
                // Old leaf scars make a palm trunk bumpy, and it flares at the base.
                float radius = 0.13f + 0.05f * (1 - t) + 0.14f * MathF.Exp(-t * 14) + (r % 2 == 0 ? 0.012f : -0.008f);
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * 2 * MathF.PI / sides;
                    var outward = new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle));
                    trunk.Add(center + outward * radius, outward, new Vector2(s / (float)sides, t * 14));
                }
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int i = r * (sides + 1) + s;
                trunk.Quad(i, i + sides + 1, i + sides + 2, i + 1);
            }

            Vector3 top = Spine(1);
            const int fronds = 19;
            for (int f = 0; f < fronds; f++)
            {
                // Young leaves stand up in the middle, and old ones hang down.
                float age = f / (float)(fronds - 1);
                float around = f * 2.39996f + Range(-0.2f, 0.2f);
                float up = 1.15f - age * 1.45f + Range(-0.1f, 0.1f);
                Frond(leaves, top, around, up, Range(2.7f, 3.5f), Range(1.3f, 1.9f), age);
            }
            return (trunk, leaves);
        }

        static void Frond(MeshData mesh, Vector3 start, float around, float up, float length, float droop, float age)
        {
            var outward = new Vector3(MathF.Cos(around), 0, MathF.Sin(around));
            var sideways = new Vector3(-outward.Z, 0, outward.X);
            const int steps = 20;
            Vector3 position = start;
            float angle = up;
            for (int i = 0; i < steps; i++)
            {
                float t = i / (float)steps;
                Vector3 along = outward * MathF.Cos(angle) + Vector3.UnitY * MathF.Sin(angle);
                Vector3 next = position + along * (length / steps);
                Vector3 normal = Vector3.Normalize(Vector3.UnitY * MathF.Cos(angle) - outward * MathF.Sin(angle));
                // The stem.
                Leaf(mesh, position, next, sideways * (0.03f * (1 - t) + 0.005f), normal, 0.35f + 0.3f * age);
                if (t > 0.1f)
                {
                    float leaflet = 0.85f * MathF.Sin(MathF.PI * MathF.Pow(t, 0.7f)) + 0.12f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 direction = Vector3.Normalize(sideways * side + along * 0.65f - normal * (0.35f + 0.5f * t));
                        Vector3 width = along * (length / steps * 0.36f);
                        Vector3 facing = Vector3.Normalize(normal + sideways * side * 0.35f);
                        Leaf(mesh, position, position + direction * leaflet, width, facing, age);
                    }
                }
                position = next;
                angle -= droop / steps * (0.5f + 1.2f * t);
            }
        }

        /// <summary>A thin blade that narrows to a point. The color comes from its position across the leaf texture.</summary>
        static void Leaf(MeshData mesh, Vector3 from, Vector3 to, Vector3 halfWidth, Vector3 normal, float age)
        {
            int a = mesh.Add(from - halfWidth, normal, new Vector2(age, 0));
            int b = mesh.Add(from + halfWidth, normal, new Vector2(age, 0));
            int c = mesh.Add(to + halfWidth * 0.15f, normal, new Vector2(age, 1));
            int d = mesh.Add(to - halfWidth * 0.15f, normal, new Vector2(age, 1));
            mesh.Quad(a, b, c, d);
        }
    }
}
