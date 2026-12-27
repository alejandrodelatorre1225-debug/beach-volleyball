using System;
using System.Numerics;

namespace Volleyball.Beach
{
    /// <summary>The water surface. Rows are close together at the shore, where the waves are easy to see.</summary>
    public class Sea
    {
        const int Columns = 56, Rows = 40;
        const float HalfWidth = 420f, Length = 460f, Level = -0.55f;

        public const float RippleWidth = 30f;

        /// <summary>How far past the waterline a row of the sea's picture is, from 0 at the shore to 1 at the horizon.</summary>
        public static float DistanceAt(float picture) => Length * MathF.Pow(picture, 3 / 1.4f);

        public readonly MeshData Surface = new MeshData();
        public readonly MeshData Foam = new MeshData();
        public readonly Vector3[] Points = new Vector3[(Columns + 1) * (Rows + 1)];
        public readonly Vector3[] Normals = new Vector3[(Columns + 1) * (Rows + 1)];
        public readonly Vector3[] FoamPoints;

        const int FoamLines = 3, FoamColumns = 72;

        public Sea()
        {
            for (int r = 0; r <= Rows; r++)
            for (int c = 0; c <= Columns; c++)
            {
                float t = r / (float)Rows, s = c / (float)Columns * 2 - 1;
                float x = HalfWidth * (0.25f * s + 0.75f * s * s * s), z = Terrain.ShoreZ - 4 + Length * t * t * t;
                Surface.Add(new Vector3(x, Level, z), Vector3.UnitY, new Vector2(x / RippleWidth, MathF.Pow(t, 1.4f)));
            }
            for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
            {
                int i = r * (Columns + 1) + c;
                Surface.Quad(i, i + Columns + 1, i + Columns + 2, i + 1);
            }

            for (int line = 0; line < FoamLines; line++)
            {
                int first = Foam.Points.Count;
                for (int c = 0; c <= FoamColumns; c++)
                {
                    float x = (c / (float)FoamColumns * 2 - 1) * 65f;
                    Foam.Add(new Vector3(x, 0, 0), Vector3.UnitY, new Vector2(x, 0));
                    Foam.Add(new Vector3(x, 0, 1), Vector3.UnitY, new Vector2(x, 1));
                }
                for (int c = 0; c < FoamColumns; c++)
                {
                    int i = first + c * 2;
                    Foam.Quad(i, i + 1, i + 3, i + 2);
                }
            }
            FoamPoints = new Vector3[Foam.Points.Count];
            Move(0);
        }

        /// <summary>Wave height, plus how steeply it rises along x and z.</summary>
        static float Wave(float x, float z, float time, out float dx, out float dz)
        {
            float shore = Math.Clamp((z - Terrain.ShoreZ + 3) / 22f, 0.12f, 1f);
            // Two bends of different lengths keep the swell from lining up in long, even bands.
            float bend = x * 0.09f, slow = x * 0.031f + 1;
            float a = z * 0.42f + time * 1.1f + MathF.Sin(bend) * 1.3f + MathF.Sin(slow) * 2.4f;
            float b = x * 0.33f + z * 0.55f + time * 1.7f;
            float c = x * 0.9f - z * 0.7f + time * 2.3f;
            float ca = 0.13f * MathF.Cos(a), cb = 0.09f * MathF.Cos(b), cc = 0.05f * MathF.Cos(c);
            dx = shore * (ca * (MathF.Cos(bend) * 0.117f + MathF.Cos(slow) * 0.074f) + cb * 0.33f + cc * 0.9f);
            dz = shore * (ca * 0.42f + cb * 0.55f - cc * 0.7f);
            return shore * (0.13f * MathF.Sin(a) + 0.09f * MathF.Sin(b) + 0.05f * MathF.Sin(c));
        }

        /// <summary>Moves the waves and foam. Call once per frame.</summary>
        public void Move(float time)
        {
            for (int i = 0; i < Points.Length; i++)
            {
                Vector3 p = Surface.Points[i];
                // Far waves are smaller than the gaps between points, so they fade out.
                float fade = 1 - Terrain.Step(60, 220, p.Z);
                float h = Wave(p.X, p.Z, time, out float dx, out float dz);
                Points[i] = new Vector3(p.X, Level + h * fade, p.Z);
                Normals[i] = Vector3.Normalize(new Vector3(-dx * fade, 1, -dz * fade));
            }

            for (int line = 0; line < FoamLines; line++)
            {
                float cycle = time * 0.09f + line / (float)FoamLines;
                float t = cycle - MathF.Floor(cycle);
                int seed = 100 + line + 7 * (int)MathF.Floor(cycle);
                // A wave rolls in, thins out, and slides back a little.
                float reach = 11f * MathF.Pow(1 - t, 1.4f) - 2.2f * MathF.Sin(t * MathF.PI);
                float width = 1.5f * MathF.Sin(MathF.PI * MathF.Pow(t, 0.6f));
                int first = line * (FoamColumns + 1) * 2;
                for (int c = 0; c <= FoamColumns; c++)
                {
                    float x = Foam.Points[first + c * 2].X;
                    float wobble = (Noise.Layered(x * 0.12f, seed, 3, seed) - 0.5f) * 5f;
                    float thick = width * Terrain.Step(0.28f, 0.62f, Noise.Layered(x * 0.35f, time * 0.25f, 3, seed + 3));
                    float z = Terrain.ShoreZ - 2.5f + reach + wobble;
                    FoamPoints[first + c * 2] = FoamPoint(x, z - thick * 0.5f, time);
                    FoamPoints[first + c * 2 + 1] = FoamPoint(x, z + thick * 0.5f, time);
                }
            }
        }

        static Vector3 FoamPoint(float x, float z, float time) =>
            new Vector3(x, Math.Max(Level + Wave(x, z, time, out _, out _), Terrain.Height(x, z)) + 0.05f, z);
    }
}
