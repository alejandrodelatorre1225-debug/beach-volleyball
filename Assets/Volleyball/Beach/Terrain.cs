using System;
using System.Numerics;

namespace Volleyball.Beach
{
    /// <summary>The shape of the beach: flat around the court, dunes at the sides, and a slope into the sea.</summary>
    public static class Terrain
    {
        public const float ShoreZ = 30f;
        const float Left = -70f, Right = 70f, Near = -30f, Far = 44f;

        public static float Height(float x, float z)
        {
            // Nothing rises inside the court or the space players run in.
            float outside = Math.Max(Math.Abs(x) - 9.5f, Math.Abs(z) - 13.5f);
            float rise = Step(0, 14, outside);
            float dunes = Noise.Layered(x * 0.07f + 40, z * 0.07f + 40, 3, 11);
            float height = rise * (dunes - 0.35f) * 1.6f;
            height += Step(14, 45, Math.Abs(x)) * dunes * 3.2f * (1 - Step(10, 26, z));
            // Slope down to the water.
            float beach = Step(15, 40, z);
            return height * (1 - beach) - beach * 1.5f;
        }

        public static MeshData Build()
        {
            const int columns = 100, rows = 60;
            var mesh = new MeshData();
            for (int r = 0; r <= rows; r++)
            for (int c = 0; c <= columns; c++)
            {
                float x = Left + (Right - Left) * c / columns, z = Near + (Far - Near) * r / rows;
                const float e = 0.3f;
                var normal = new Vector3(Height(x - e, z) - Height(x + e, z), 2 * e, Height(x, z - e) - Height(x, z + e));
                mesh.Add(new Vector3(x, Height(x, z), z), Vector3.Normalize(normal), new Vector2(x, z) / 7f);
            }
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                int i = r * (columns + 1) + c;
                mesh.Quad(i, i + columns + 1, i + columns + 2, i + 1);
            }
            return mesh;
        }

        internal static float Step(float from, float to, float value)
        {
            float t = Math.Clamp((value - from) / (to - from), 0, 1);
            return t * t * (3 - 2 * t);
        }
    }
}
