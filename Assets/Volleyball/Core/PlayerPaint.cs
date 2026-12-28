using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace Volleyball.Core
{
    /// <summary>Turns a built player's choices into model files, body shape and colours. The files come from Tools/Players/build_parts.py.</summary>
    public static class PlayerPaint
    {
        /// <summary>The body first, then hair, hat and glasses.</summary>
        public static List<string> Files(CustomPlayer p)
        {
            string sex = p.Woman ? "female" : "male";
            var files = new List<string> { $"{sex}-{Shirt(p.Shirt)}-{(p.Shorts == ShortsStyle.Short ? "short" : "long")}" };
            bool cap = p.Head == HeadStyle.Cap || p.Head == HeadStyle.BackwardsCap;
            HairStyle hair = p.Hair;
            // Big hair is flattened to a shorter style under a cap.
            if (cap && hair == HairStyle.Afro) hair = HairStyle.Curly;
            if (cap && hair == HairStyle.Mohawk) hair = HairStyle.Buzz;
            if (hair > HairStyle.Buzz) files.Add($"{sex}-{(cap ? "under" : "hair")}-{hair.ToString().ToLowerInvariant()}");
            if (cap) files.Add($"{sex}-cap-{(p.Head == HeadStyle.Cap ? "front" : "back")}");
            if (p.Head == HeadStyle.Headband)
                files.Add($"{sex}-band-{(hair <= HairStyle.Buzz ? "buzz" : hair >= HairStyle.Ponytail ? "tied" : hair.ToString().ToLowerInvariant())}");
            if (p.Glasses) files.Add($"{sex}-glasses");
            return files;
        }

        static string Shirt(ShirtStyle style) => style == ShirtStyle.Tank ? "tank" : style == ShirtStyle.TShirt ? "tee" : "long";

        /// <summary>How much of each shape in the model to mix in.</summary>
        public static float[] Shape(CustomPlayer p)
        {
            float[] face = Palette.Faces[p.Face];
            var amounts = new float[2 + face.Length];
            amounts[0] = Math.Max(0, -p.Build) / 5f;
            amounts[1] = Math.Max(0, p.Build) / 5f;
            face.CopyTo(amounts, 2);
            return amounts;
        }

        // Where the number sits on the shirt. Across is in half widths of the shirt map and up is a fraction of its height.
        const float NumberUp = 0.56f, FrontSize = 0.20f, BackSize = 0.29f;
        const float AcrossToUp = 0.125f / 0.36f;    // metres across over metres up, from build_parts.py

        /// <summary>Colours a body texture. Pixels are red, green, blue and alpha bytes, starting from the bottom left.</summary>
        /// <param name="digits">The ten digits one after another, each 48 by 64, from the top.</param>
        public static void Body(CustomPlayer p, Vector3 team, byte[] digits, byte[] from, byte[] to, int width, int height)
        {
            Vector3 skin = Palette.Skin[p.Skin], hair = Palette.Hair[p.HairColor].color, eyes = Palette.Eyes[p.Eyes].color;
            Vector3 accent = Palette.Cloth[p.Accent].color, dark = team * 0.12f + new Vector3(0.05f, 0.05f, 0.07f);
            // An accent close to the team's colour would hide the number. Over a pale pattern, the number is dark with a white edge.
            bool pale = (p.Pattern == ShirtPattern.Sash || p.Pattern == ShirtPattern.Stripes) && accent.X * 0.3f + accent.Y * 0.6f + accent.Z * 0.1f > 0.6f;
            Vector3 edge = pale ? Vector3.One : dark;
            Vector3 number = pale ? dark : p.Pattern == ShirtPattern.Sash || p.Pattern == ShirtPattern.Stripes ? Vector3.One : Vector3.Distance(accent, team) < 0.45f || accent.Y + accent.X + accent.Z < 0.5f && team.Length() < 0.4f ? Vector3.One : accent;
            Vector3 red = skin * (skin.X > 0.5f ? new Vector3(0.95f, 0.66f, 0.63f) : new Vector3(0.92f, 0.68f, 0.68f));
            Vector3 shorts = ShortsColor(p, team, accent, dark);
            Vector3 stripe = Vector3.Distance(shorts, accent) < 0.2f ? (shorts.Length() > 0.9f ? dark : Vector3.One * 0.9f) : accent;
            float beard = p.Woman || p.Beard == BeardStyle.None ? 0 : p.Beard == BeardStyle.Stubble ? 0.38f : 0.92f;
            float scalp = p.Hair == HairStyle.Bald ? 0.10f : p.Hair == HairStyle.Buzz ? 0.80f : p.Hair == HairStyle.Mohawk ? 0.45f : 0.9f;
            int half = width / 2, shirtFrom = (int)(height * 0.77375f), shortsFrom = (int)(height * 0.625f);
            // The strip with an eye, the teeth and the lashes. Everything else below the outfit is skin.
            int stripFrom = (int)(height * 0.3975f), stripTo = height / 2;
            int sleevesFrom = (int)(width * 0.8765f);

            Parallel.For(0, height, y =>
            {
                for (int x = 0; x < width; x++)
                {
                    int i = (y * width + x) * 4;
                    float r = from[i] / 255f, g = from[i + 1] / 255f, b = from[i + 2] / 255f, a = from[i + 3] / 255f;
                    Vector3 c;
                    float shine;
                    if (x < half || y < stripFrom)
                    {
                        // Lips are damp. Hair and stubble are dull.
                        shine = a > 0.05f ? 0.26f : 0.40f + 0.2f * Soft(0.6f, 0.9f, g);
                        c = Vector3.Lerp(skin, red, g);
                        if (g > 0.75f)
                        {
                            // The inside of the mouth. It doesn't mirror the sky, so it has no shine at all.
                            c = Vector3.Lerp(c, new Vector3(0.62f, 0.24f, 0.23f), (g - 0.75f) * 4);
                            shine = 0;
                        }
                        if (a > 0.5f) c = Vector3.Lerp(c, hair * 0.9f, (a - 0.5f) * 2 * scalp);
                        else if (a > 0) c = Vector3.Lerp(c, hair * 0.85f, a * 2 * beard);
                        c = Vector3.Lerp(c, hair * 0.75f, b) * (r / 0.8f);
                    }
                    else if (y >= shirtFrom)
                    {
                        c = a > 0.9f ? accent
                            : x >= sleevesFrom ? p.Pattern == ShirtPattern.Fade ? Vector3.Lerp(dark, team, Math.Clamp((g - 0.1f) * 1.6f, 0, 1)) : team
                            : ShirtColor(p, r * 2 - 1, g, a / 0.85f * 3.2f - 1, team, accent, dark, number, edge, digits);
                        c *= b;
                        shine = 0.16f;
                    }
                    else if (y >= shortsFrom)
                    {
                        c = Vector3.Lerp(shorts, stripe, Math.Max(r, g)) * b;
                        shine = 0.20f;
                    }
                    else if (y >= stripTo) (c, shine) = (Vector3.Zero, 0);
                    else if (b < 0.99f)
                    {
                        // Teeth, tongue and lashes already have their colours.
                        c = new Vector3(r, g, b);
                        shine = 0.6f;
                    }
                    else
                    {
                        // Halfway bright is the iris as picked. The white is a little pink at the edges.
                        Vector3 white = Vector3.Lerp(new Vector3(0.95f, 0.93f, 0.90f), new Vector3(0.80f, 0.56f, 0.50f), a) * (r / 0.91f);
                        c = Vector3.Lerp(white, eyes * (r * 2), g);
                        shine = 0.92f;
                    }
                    Put(to, i, c, shine);
                }
            });
        }

        /// <summary>Colours hair, a hat or glasses.</summary>
        public static void Part(CustomPlayer p, byte[] from, byte[] to)
        {
            Vector3 hair = Palette.Hair[p.HairColor].color, accent = Palette.Cloth[p.Accent].color;
            for (int i = 0; i < from.Length; i += 4)
            {
                float bright = from[i] / 255f, g = from[i + 1] / 255f, b = from[i + 2] / 255f;
                Put(to, i, (hair * b + accent * g) * (bright / 0.65f) + Vector3.One * (Math.Max(0, 1 - g - b) * bright),
                    0.42f * b + 0.13f * g + 0.88f * Math.Max(0, 1 - g - b));
            }
        }

        /// <param name="shine">0 for dull and 1 for glossy.</param>
        static void Put(byte[] to, int i, Vector3 c, float shine)
        {
            to[i] = (byte)(Math.Clamp(c.X, 0, 1) * 255 + 0.5f);
            to[i + 1] = (byte)(Math.Clamp(c.Y, 0, 1) * 255 + 0.5f);
            to[i + 2] = (byte)(Math.Clamp(c.Z, 0, 1) * 255 + 0.5f);
            to[i + 3] = (byte)(shine * 255 + 0.5f);
        }

        static Vector3 ShortsColor(CustomPlayer p, Vector3 team, Vector3 accent, Vector3 dark)
        {
            switch (p.ShortsColor)
            {
                case 1: return team;
                case 2: return new Vector3(0.09f, 0.09f, 0.10f);
                case 3: return new Vector3(0.93f, 0.93f, 0.91f);
                case 4: return new Vector3(0.42f, 0.45f, 0.48f);
                case 5: return new Vector3(0.80f, 0.70f, 0.52f);
                case 6: return accent;
                default: return dark;
            }
        }

        static float Soft(float low, float high, float x)
        {
            float t = Math.Clamp((x - low) / (high - low), 0, 1);
            return t * t * (3 - 2 * t);
        }

        /// <param name="x">Across the chest, -1 to 1.</param>
        /// <param name="up">0 at the hem and 1 at the shoulders.</param>
        /// <param name="z">Above 0.25 is the front.</param>
        static Vector3 ShirtColor(CustomPlayer p, float x, float up, float z, Vector3 team, Vector3 accent, Vector3 dark, Vector3 number, Vector3 edge, byte[] digits)
        {
            Vector3 c = team;
            float facing = z > 0.25f ? 1 : -1;
            switch (p.Pattern)
            {
                case ShirtPattern.SidePanels:
                    c = Vector3.Lerp(team, dark, 0.8f * Soft(0.34f, 0.26f, Math.Abs(z - 0.35f)) * Soft(0.72f, 0.64f, up));
                    break;
                case ShirtPattern.Stripes:
                    float wave = up * 7 % 1;
                    c = Vector3.Lerp(team, Vector3.Lerp(team, accent, 0.85f), Soft(0.62f, 0.66f, wave) * Soft(0.98f, 0.94f, wave));
                    break;
                case ShirtPattern.Sash:
                    float line = Math.Abs(x * facing * 0.75f + (up - 0.55f) * 1.7f);
                    c = Vector3.Lerp(team, accent, Soft(0.24f, 0.21f, line));
                    break;
                case ShirtPattern.ChestBand:
                    c = Vector3.Lerp(team, accent, Soft(0.735f, 0.745f, up) * Soft(0.825f, 0.815f, up));
                    break;
                case ShirtPattern.Fade:
                    c = Vector3.Lerp(dark, team, Soft(0.05f, 0.62f, up));
                    break;
                case ShirtPattern.Halves:
                    c = Vector3.Lerp(team, dark, Soft(-0.02f, 0.02f, x));
                    break;
            }
            float size = facing > 0 ? FrontSize : BackSize;
            float ink = Ink(digits, p.Number, x * facing * AcrossToUp / size, (up - NumberUp) / size);
            if (ink <= 0) return c;
            // A thin edge keeps the number readable over any pattern.
            return ink < 0.5f ? Vector3.Lerp(c, edge, ink * 2) : Vector3.Lerp(edge, number, ink * 2 - 1);
        }

        /// <summary>How much of the number is at a spot. Both directions go from -0.5 to 0.5.</summary>
        static float Ink(byte[] digits, int number, float x, float up)
        {
            if (Math.Abs(up) >= 0.5f || Math.Abs(x) >= 0.8f) return 0;
            const float cell = 0.68f;
            int digit;
            float across;
            if (number < 10)
            {
                digit = number;
                across = x / cell + 0.5f;
            }
            else
            {
                digit = x < 0 ? number / 10 : number % 10;
                across = x / cell + (x < 0 ? 1 : 0);
            }
            if (across <= 0 || across >= 1) return 0;
            const int wide = 48, high = 64;
            float px = across * wide - 0.5f, py = (0.5f - up) * high - 0.5f;
            int x0 = Math.Clamp((int)px, 0, wide - 2), y0 = Math.Clamp((int)py, 0, high - 2);
            float fx = Math.Clamp(px - x0, 0, 1), fy = Math.Clamp(py - y0, 0, 1);
            int at = (digit * high + y0) * wide + x0;
            float top = digits[at] * (1 - fx) + digits[at + 1] * fx, low = digits[at + wide] * (1 - fx) + digits[at + wide + 1] * fx;
            return (top * (1 - fy) + low * fy) / 255f;
        }
    }
}
