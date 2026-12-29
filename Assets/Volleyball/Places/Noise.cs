using System;

namespace Volleyball.Places
{
    /// <summary>Smooth random patterns used for sand, dunes and clouds. The same input always gives the same output.</summary>
    public static class Noise
    {
        /// <summary>Smooth noise from 0 to 1. If period is above 0, the pattern repeats every that many units.</summary>
        public static float Smooth(float x, float y, int seed, int period = 0)
        {
            int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
            fy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            Slope[] kept = slopes ?? Slopes();
            float a = Dot(kept, x0, y0, x, y, seed, period), b = Dot(kept, x0 + 1, y0, x, y, seed, period);
            float c = Dot(kept, x0, y0 + 1, x, y, seed, period), d = Dot(kept, x0 + 1, y0 + 1, x, y, seed, period);
            float top = a + (b - a) * fx, bottom = c + (d - c) * fx;
            return Math.Clamp(0.5f + (top + (bottom - top) * fy) * 0.75f, 0, 1);
        }

        /// <summary>Several layers of noise added together, from broad shapes to fine detail.</summary>
        public static float Layered(float x, float y, int layers, int seed, int period = 0)
        {
            float sum = 0, size = 1, total = 0;
            for (int i = 0; i < layers; i++)
            {
                sum += Smooth(x, y, seed + i * 57, period) * size;
                total += size;
                size *= 0.5f;
                x *= 2;
                y *= 2;
                period *= 2;
            }
            return sum / total;
        }

        /// <summary>Which way the pattern slopes at one corner of the grid.</summary>
        struct Slope
        {
            public uint Hash;
            public float X, Y;
        }

        // Neighbouring spots share their corners, and working out a slope is the slow part, so each thread keeps the latest ones.
        const int Kept = 4096;
        [ThreadStatic] static Slope[] slopes;

        static Slope[] Slopes()
        {
            var made = new Slope[Kept];
            made[0].X = 1;      // the slope for hash 0, which is what an empty place looks like
            return slopes = made;
        }

        static float Dot(Slope[] kept, int ix, int iy, float x, float y, int seed, int period)
        {
            int wx = period > 0 ? ((ix % period) + period) % period : ix;
            int wy = period > 0 ? ((iy % period) + period) % period : iy;
            uint h = (uint)(wx * 374761393 + wy * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            ref Slope slope = ref kept[h & (Kept - 1)];
            if (slope.Hash != h)
            {
                float angle = h * (2 * MathF.PI / 4294967296f);
                (slope.Hash, slope.X, slope.Y) = (h, MathF.Cos(angle), MathF.Sin(angle));
            }
            return slope.X * (x - ix) + slope.Y * (y - iy);
        }
    }
}
