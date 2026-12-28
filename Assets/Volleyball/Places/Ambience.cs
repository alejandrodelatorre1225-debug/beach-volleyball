using System;
using Volleyball.Core;

namespace Volleyball.Places
{
    /// <summary>The quiet sound of each place, made in code: waves and gulls, a breeze and small birds, or falling water and jungle calls.</summary>
    public static class Ambience
    {
        public const int Rate = 22050, Seconds = 24;

        /// <summary>Sound that repeats without a seam, between -1 and 1.</summary>
        public static float[] Of(Place place)
        {
            const int fade = Rate * 2, length = Rate * Seconds;
            var long1 = new float[length + fade];
            var random = new Random(40 + (int)place);
            switch (place)
            {
                case Place.Beach:
                    Hiss(long1, random, 0.020f, 0.9f, t => 0.10f + 0.42f * Swell(t / 8f) + 0.30f * Swell(t / 6f + 0.4f));
                    Hiss(long1, random, 0.22f, 0.16f, t => 0.04f + 0.55f * MathF.Pow(Swell(t / 8f - 0.10f), 2));
                    for (int i = 0; i < 4; i++) Gull(long1, random, 3 + i * 6 + (float)random.NextDouble() * 2);
                    break;
                case Place.Campus:
                    Hiss(long1, random, 0.05f, 0.35f, t => 0.12f + 0.16f * Swell(t / 12f) + 0.10f * Swell(t / 5f + 0.3f));
                    for (int i = 0; i < 9; i++) Chirps(long1, random, 1 + i * 2.7f + (float)random.NextDouble(), 2600 + 1700 * (float)random.NextDouble(), 0.045f);
                    break;
                default:
                    Hiss(long1, random, 0.16f, 0.24f, t => 0.42f + 0.05f * Swell(t / 6f));
                    Hiss(long1, random, 0.02f, 0.4f, t => 0.30f);
                    for (int i = 0; i < long1.Length; i++)
                    {
                        // Insects, coming and going.
                        float t = i / (float)Rate, buzz = MathF.Max(0, MathF.Sin(t * 2 * MathF.PI * 17)) * (0.3f + 0.7f * Swell(t / 6f + 0.2f));
                        long1[i] += MathF.Sin(t * 2 * MathF.PI * 4600) * buzz * 0.010f;
                    }
                    for (int i = 0; i < 7; i++) Chirps(long1, random, 1 + i * 3.4f + (float)random.NextDouble(), 1300 + 1500 * (float)random.NextDouble(), 0.06f);
                    for (int i = 0; i < 3; i++) Whoop(long1, 5 + i * 7.5f + (float)random.NextDouble() * 2);
                    break;
            }
            // The end runs over into the start.
            var sound = new float[length];
            float loudest = 0.01f;
            for (int i = 0; i < length; i++)
            {
                float k = Math.Min(1, i / (float)fade);
                sound[i] = long1[i] * MathF.Sqrt(k) + (i < fade ? long1[length + i] * MathF.Sqrt(1 - k) : 0);
                loudest = Math.Max(loudest, Math.Abs(sound[i]));
            }
            for (int i = 0; i < length; i++) sound[i] *= 0.9f / loudest;
            return sound;
        }

        /// <summary>From 0 to 1 and back, rising faster than it falls, like a wave arriving.</summary>
        static float Swell(float turns)
        {
            float t = turns - MathF.Floor(turns);
            return t < 0.3f ? Smooth(t / 0.3f) : Smooth((1 - t) / 0.7f);
        }

        static float Smooth(float t) => t * t * (3 - 2 * t);

        /// <summary>Noise with its high part taken off. A small amount lets only deep rumble through.</summary>
        static void Hiss(float[] sound, Random random, float amount, float gain, Func<float, float> loud)
        {
            float low = 0, lower = 0;
            float level = gain / MathF.Sqrt(amount);
            for (int i = 0; i < sound.Length; i++)
            {
                low += ((float)random.NextDouble() * 2 - 1 - low) * amount;
                lower += (low - lower) * amount * 0.12f;
                sound[i] += (low - lower) * level * loud(i / (float)Rate);
            }
        }

        static void Tone(float[] sound, float start, float length, Func<float, float> pitch, Func<float, float> loud)
        {
            int from = (int)(start * Rate), count = (int)(length * Rate);
            float turn = 0;
            for (int i = 0; i < count && from + i < sound.Length; i++)
            {
                float t = i / (float)count;
                turn += pitch(t) / Rate;
                turn -= MathF.Floor(turn);
                sound[from + i] += (MathF.Sin(turn * 2 * MathF.PI) + 0.25f * MathF.Sin(turn * 4 * MathF.PI)) * loud(t) * MathF.Sin(MathF.PI * t);
            }
        }

        static void Chirps(float[] sound, Random random, float start, float pitch, float loud)
        {
            int count = random.Next(3, 7), kind = random.Next(3);
            for (int i = 0; i < count; i++)
                Tone(sound, start + i * (0.13f + 0.05f * kind), 0.07f + 0.03f * kind, t => pitch * (1 + (kind == 0 ? 0.25f * t : kind == 1 ? -0.3f * t : 0.15f * MathF.Sin(t * 12))), _ => loud);
        }

        static void Gull(float[] sound, Random random, float start)
        {
            float pitch = 1050 + 250 * (float)random.NextDouble(), loud = 0.05f + 0.04f * (float)random.NextDouble();
            for (int i = 0; i < 3; i++) Tone(sound, start + i * 0.42f, 0.32f, t => pitch * (1.15f - 0.35f * t + 0.03f * MathF.Sin(t * 60)), _ => loud * (1 - i * 0.2f));
        }

        static void Whoop(float[] sound, float start)
        {
            for (int i = 0; i < 4; i++) Tone(sound, start + i * 0.36f, 0.26f, t => 420 + 60 * i + 260 * t * t, _ => 0.035f + 0.008f * i);
        }
    }
}
