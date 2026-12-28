using System;
using Volleyball.Core;

namespace Volleyball.Places
{
    /// <summary>The quiet sound of each place, made in code: waves and gulls, a breeze and small birds, falling water and jungle calls, or a volcano rumbling and bubbling.</summary>
    public static class Ambience
    {
        public const int Rate = 22050, Seconds = 48, Ears = 2;

        const float Turn = 2 * MathF.PI;

        /// <summary>
        /// Sound that repeats without a seam, between -1 and 1, with left and right taking turns.
        /// Water and wind are kept low and dull, well under the birds. Bright noise at an even level sounds like static.
        /// </summary>
        public static float[] Of(Place place)
        {
            const int fade = Rate * 3, length = Rate * Seconds;
            var ears = new[] { new float[length + fade], new float[length + fade] };
            var random = new Random(40 + (int)place);
            for (int e = 0; e < Ears; e++)
            {
                // Each ear hears its own water, a moment apart, which makes it wide and far away.
                float late = e * 0.04f;
                switch (place)
                {
                    case Place.Beach:
                        Wash(ears[e], random, 0.075f, t => 0.35f + 0.45f * Swell(t / 12f - late) + 0.30f * Swell(t / 16f + 0.45f + late), t => 420 + 600 * Swell(t / 12f - late));
                        // Foam running back down the sand
                        Wash(ears[e], random, 0.014f, t => MathF.Pow(Swell(t / 12f - 0.16f - late), 2), t => 3000 - 1200 * Swell(t / 12f - 0.3f));
                        break;
                    case Place.Campus:
                        Wash(ears[e], random, 0.024f, t => 0.5f + 0.35f * Swell(t / 16f + late) + 0.2f * Swell(t / 12f + 0.3f), t => 600 + 400 * Swell(t / 16f + late));
                        break;
                    case Place.Volcano:
                        // A deep rumble that comes and goes, and hot air rising.
                        Wash(ears[e], random, 0.085f, t => 0.55f + 0.35f * Swell(t / 16f + late) + 0.25f * Swell(t / 12f + 0.4f), _ => 170);
                        Wash(ears[e], random, 0.014f, t => 0.6f + 0.4f * Swell(t / 12f - late), _ => 700);
                        break;
                    default:
                        Wash(ears[e], random, 0.034f, t => 0.85f + 0.10f * Swell(t / 12f + late), _ => 900);
                        break;
                }
            }
            // Birds and other animals, each from its own side.
            float Side() => (float)random.NextDouble();
            float Part() => (float)random.NextDouble();
            switch (place)
            {
                case Place.Beach:
                    for (int i = 0; i < 8; i++) Gull(ears, Side(), random, 3 + i * 6 + Part() * 2);
                    break;
                case Place.Campus:
                    for (int i = 0; i < 18; i++) Chirps(ears, Side(), random, 1 + i * 2.6f + Part(), 2600 + 1700 * Part(), 0.11f);
                    break;
                case Place.Volcano:
                    for (int i = 0; i < 30; i++) Bubble(ears, Side(), random, 1 + i * 1.55f + Part());
                    break;
                default:
                    for (int i = 0; i < 14; i++) Chirps(ears, Side(), random, 1 + i * 3.3f + Part(), 1300 + 1500 * Part(), 0.11f);
                    for (int i = 0; i < 6; i++) Whoop(ears, Side(), 5 + i * 7.5f + Part() * 2);
                    break;
            }
            // The end runs over into the start.
            var sound = new float[length * Ears];
            for (int e = 0; e < Ears; e++)
                for (int i = 0; i < length; i++)
                {
                    float k = Math.Min(1, i / (float)fade);
                    sound[i * Ears + e] = Math.Clamp(ears[e][i] * MathF.Sqrt(k) + (i < fade ? ears[e][length + i] * MathF.Sqrt(1 - k) : 0), -1, 1);
                }
            return sound;
        }

        /// <summary>From 0 to 1 and back once every turn, slowly, like a wave that arrives and draws back.</summary>
        static float Swell(float turns)
        {
            float t = turns - MathF.Floor(turns);
            return t < 0.42f ? Smooth(t / 0.42f) : Smooth((1 - t) / 0.58f);
        }

        static float Smooth(float t) => t * t * (3 - 2 * t);

        /// <summary>Soft noise. The higher part is taken off four times over, so nothing hisses, and so is the deepest rumble.</summary>
        static void Wash(float[] sound, Random random, float gain, Func<float, float> loud, Func<float, float> pitch)
        {
            float a = 0, b = 0, c = 0, d = 0, deep = 0, amount = 0, level = 0, want = 0;
            for (int i = 0; i < sound.Length; i++)
            {
                if (i % 64 == 0)
                {
                    float t = i / (float)Rate;
                    amount = 1 - MathF.Exp(-Turn * pitch(t) / Rate);
                    // Taking off more also makes it quieter, so this puts the loudness back.
                    want = gain * loud(t) / MathF.Sqrt(amount);
                    if (i == 0) level = want;
                }
                level += (want - level) * 0.002f;
                a += ((float)random.NextDouble() * 2 - 1 - a) * amount;
                b += (a - b) * amount;
                c += (b - c) * amount;
                d += (c - d) * amount;
                deep += (d - deep) * 0.03f;
                sound[i] += (d - deep) * level * 4;
            }
        }

        /// <param name="side">0 is fully left and 1 is fully right.</param>
        static void Tone(float[][] ears, float side, float start, float length, Func<float, float> pitch, Func<float, float> loud)
        {
            int from = (int)(start * Rate), count = (int)(length * Rate);
            float left = MathF.Sqrt(0.8f - 0.6f * side), right = MathF.Sqrt(0.2f + 0.6f * side), turn = 0;
            for (int i = 0; i < count && from + i < ears[0].Length; i++)
            {
                float t = i / (float)count;
                turn += pitch(t) / Rate;
                turn -= MathF.Floor(turn);
                float now = (MathF.Sin(turn * Turn) + 0.25f * MathF.Sin(turn * 2 * Turn)) * loud(t) * MathF.Sin(MathF.PI * t);
                ears[0][from + i] += now * left * 1.4f;
                ears[1][from + i] += now * right * 1.4f;
            }
        }

        static void Chirps(float[][] ears, float side, Random random, float start, float pitch, float loud)
        {
            int count = random.Next(3, 7), kind = random.Next(3);
            for (int i = 0; i < count; i++)
                Tone(ears, side, start + i * (0.13f + 0.05f * kind), 0.07f + 0.03f * kind, t => pitch * (1 + (kind == 0 ? 0.25f * t : kind == 1 ? -0.3f * t : 0.15f * MathF.Sin(t * 12))), _ => loud);
        }

        static void Gull(float[][] ears, float side, Random random, float start)
        {
            float pitch = 1050 + 250 * (float)random.NextDouble(), loud = 0.05f + 0.04f * (float)random.NextDouble();
            for (int i = 0; i < 3; i++) Tone(ears, side, start + i * 0.42f, 0.32f, t => pitch * (1.15f - 0.35f * t + 0.03f * MathF.Sin(t * 60)), _ => loud * (1 - i * 0.2f));
        }

        /// <summary>Thick lava blowing a few slow bubbles.</summary>
        static void Bubble(float[][] ears, float side, Random random, float start)
        {
            int count = random.Next(1, 4);
            for (int i = 0; i < count; i++)
            {
                float pitch = 75 + 70 * (float)random.NextDouble(), loud = 0.10f + 0.08f * (float)random.NextDouble();
                Tone(ears, side, start + i * 0.24f, 0.17f, t => pitch * (1 + 0.9f * t * t), _ => loud);
            }
        }

        static void Whoop(float[][] ears, float side, float start)
        {
            for (int i = 0; i < 4; i++) Tone(ears, side, start + i * 0.36f, 0.26f, t => 420 + 60 * i + 260 * t * t, _ => 0.08f + 0.016f * i);
        }
    }
}
