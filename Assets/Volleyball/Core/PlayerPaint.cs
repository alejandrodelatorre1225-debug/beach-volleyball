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
            // Everything but a headband and a party hat covers the head like a cap.
            bool cap = p.Head == HeadStyle.Cap || p.Head == HeadStyle.BackwardsCap || p.Head > HeadStyle.PartyHat;
            HairStyle hair = p.Hair;
            // Big hair is flattened to a shorter style under a cap.
            if ((cap || p.Head == HeadStyle.PartyHat) && hair == HairStyle.Afro) hair = HairStyle.Curly;
            if ((cap || p.Head == HeadStyle.PartyHat) && hair == HairStyle.Mohawk) hair = HairStyle.Buzz;
            if (p.Head == HeadStyle.PartyHat && hair == HairStyle.Swept) hair = HairStyle.Short;
            if (hair > HairStyle.Buzz) files.Add($"{sex}-{(cap ? "under" : "hair")}-{hair.ToString().ToLowerInvariant()}");
            if (p.Head >= HeadStyle.PartyHat) files.Add($"{sex}-hat-{Hat(p.Head)}");
            else if (cap) files.Add($"{sex}-cap-{(p.Head == HeadStyle.Cap ? "front" : "back")}");
            if (p.Head == HeadStyle.Headband)
                files.Add($"{sex}-band-{(hair <= HairStyle.Buzz ? "buzz" : hair >= HairStyle.Ponytail ? "tied" : hair.ToString().ToLowerInvariant())}");
            if (p.Glasses) files.Add($"{sex}-glasses");
            return files;
        }

        static string Hat(HeadStyle head) =>
            head == HeadStyle.PartyHat ? "party" : head == HeadStyle.ChefHat ? "chef" : head.ToString().ToLowerInvariant();

        /// <summary>True for a part that comes with its own colours.</summary>
        public static bool HasColours(string file) => file.Contains("-hat-");

        /// <summary>Colours a silly hat. Only the parts marked for it take the accent colour.</summary>
        public static void Hat(CustomPlayer p, byte[] from, byte[] to)
        {
            Vector3 accent = Palette.Cloth[p.Accent].color;
            // The stripes in between are white, so a white accent would hide them.
            if (Math.Min(accent.X, Math.Min(accent.Y, accent.Z)) > 0.7f) accent = new Vector3(0.90f, 0.20f, 0.34f);
            for (int i = 0; i < from.Length; i += 4)
            {
                var c = new Vector3(from[i], from[i + 1], from[i + 2]) / 255f;
                if (from[i + 3] > 220) Put(to, i, accent * c, 0.13f);
                else Put(to, i, c, from[i + 3] / 255f / 0.7f);
            }
        }

        static string Shirt(ShirtStyle style) => style == ShirtStyle.Tank ? "tank" : style == ShirtStyle.TShirt ? "tee" : "long";

        // Where the shapes are in the model files. The order is SHAPES in Tools/Players/build_parts.py.
        static readonly int[] FaceShapes = { 2, 3, 4, 7, 13, 14 }, HeadShapes = { 6, 9, 5, 10, 11, 12 };

        /// <summary>How much of each shape in the model to mix in.</summary>
        public static float[] Shape(CustomPlayer p)
        {
            float[] face = Palette.Faces[p.Face];
            var amounts = new float[15];
            amounts[0] = Math.Max(0, -p.Build) / 5f;
            // Strong is all muscle. Bulky adds weight on top of it.
            float bulk = Math.Max(0, p.Build - CustomPlayer.Strongest) / (float)(CustomPlayer.MostBuild - CustomPlayer.Strongest);
            amounts[1] = Math.Clamp(p.Build / (float)CustomPlayer.Strongest, 0, 1) * (1 - bulk);
            amounts[8] = bulk;
            for (int i = 0; i < face.Length; i++) amounts[FaceShapes[i]] = face[i];
            if (p.HeadShape != HeadShape.Classic) amounts[HeadShapes[(int)p.HeadShape - 1]] = 0.95f;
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
            bool busy = p.Pattern == ShirtPattern.Sash || p.Pattern == ShirtPattern.Stripes || p.Pattern >= ShirtPattern.Tiger;
            bool pale = (p.Pattern == ShirtPattern.Sash || p.Pattern == ShirtPattern.Stripes || p.Pattern == ShirtPattern.Checks) && accent.X * 0.3f + accent.Y * 0.6f + accent.Z * 0.1f > 0.6f;
            Vector3 edge = pale ? Vector3.One : dark;
            Vector3 number = pale ? dark : busy ? Vector3.One : Vector3.Distance(accent, team) < 0.45f || accent.Y + accent.X + accent.Z < 0.5f && team.Length() < 0.4f ? Vector3.One : accent;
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
                    // Everywhere but on the shirt, the colour only depends on the stored one, and about half the time that's the same as next door.
                    if (x > 0 && x != half && (x < half || y < shirtFrom)
                        && from[i] == from[i - 4] && from[i + 1] == from[i - 3] && from[i + 2] == from[i - 2] && from[i + 3] == from[i - 1])
                    {
                        (to[i], to[i + 1], to[i + 2], to[i + 3]) = (to[i - 4], to[i - 3], to[i - 2], to[i - 1]);
                        continue;
                    }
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
                            : x >= sleevesFrom && p.Pattern >= ShirtPattern.Tiger ? Wild(p.Pattern, new Vector3((x - sleevesFrom) / (float)half * 1.4f + 3, g * 0.55f, y / (float)height), team, accent, dark)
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
            if (p.Pattern >= ShirtPattern.Tiger) c = Wild(p.Pattern, new Vector3(x * AcrossToUp, up, z * 0.16f), team, accent, dark);
            float size = facing > 0 ? FrontSize : BackSize;
            float ink = Ink(digits, p.Number, x * facing * AcrossToUp / size, (up - NumberUp) / size);
            if (ink <= 0) return c;
            // A thin edge keeps the number readable over any pattern.
            return ink < 0.5f ? Vector3.Lerp(c, edge, ink * 2) : Vector3.Lerp(edge, number, ink * 2 - 1);
        }

        // ---------------------------------------------------------------- the patterns a career unlocks

        /// <param name="q">A place on the shirt. One is as far as from the hem to the shoulders.</param>
        static Vector3 Wild(ShirtPattern pattern, Vector3 q, Vector3 team, Vector3 accent, Vector3 dark)
        {
            var black = new Vector3(0.035f, 0.032f, 0.04f);
            switch (pattern)
            {
                case ShirtPattern.Tiger:
                {
                    // Bands around the body that bend, split and end in points, thickest at the sides.
                    float bend = Noise(q * 4.2f, 1) * 0.20f + Noise(q * 11, 2) * 0.05f, middle = Math.Abs(q.X);
                    float band = (q.Y + bend + middle * 0.25f) * 8.5f;
                    float away = Math.Abs(band - MathF.Floor(band) - 0.5f) * 2;
                    float thick = -0.42f + 1.25f * Noise(new Vector3(q.X * 7, MathF.Floor(band) * 3.7f, q.Z * 5), 3) + 0.85f * Soft(0.0f, 0.24f, middle);
                    float stripe = Soft(thick * 0.62f + 0.05f, thick * 0.62f - 0.05f, away), edge = Soft(thick * 0.62f + 0.24f, thick * 0.62f + 0.10f, away);
                    return Vector3.Lerp(Vector3.Lerp(team, accent, 0.75f * edge), black, stripe);
                }
                case ShirtPattern.Checks:
                {
                    const float size = 0.085f;
                    float a = Wave((q.X + q.Z * 0.6f) / size), b = Wave(q.Y / size);
                    return Vector3.Lerp(team, accent, Soft(-0.06f, 0.06f, a * b));
                }
                case ShirtPattern.Leopard:
                {
                    // Rings that are broken in places, with a warm middle.
                    (float near, float next, float seed) = Spots((q + Vector3.One * (Noise(q * 14, 5) * 0.022f)) * 9.5f);
                    float size = 0.30f + 0.10f * seed, ring = Math.Abs(near - size), broken = Noise(q * 26 + Vector3.One * (seed * 9), 6);
                    float ink = Soft(0.135f, 0.085f, ring) * Soft(0.30f, 0.42f, broken + 0.12f * seed) * Soft(0.03f, 0.10f, next - near);
                    Vector3 c = Vector3.Lerp(team, Vector3.Lerp(team, accent, 0.8f), Soft(size, size - 0.10f, near));
                    return Vector3.Lerp(c, black, ink);
                }
                case ShirtPattern.Lightning:
                {
                    Vector3 c = Vector3.Lerp(dark, team, Soft(-0.1f, 0.75f, q.Y + 0.25f * (Noise(q * 5, 7) - 0.5f)));
                    float glow = 0, core = 0;
                    for (int i = 0; i < 3; i++)
                    {
                        // A line that jumps left and right on its way down, thinner toward the end.
                        float step = q.Y * 7 + i * 0.37f, at = MathF.Floor(step), t = step - at;
                        float Jump(float k) => (Hash((int)k + 40, i, 3) - 0.5f) * 0.17f;
                        float line = (i - 1) * 0.23f + Jump(at) + (Jump(at + 1) - Jump(at)) * t + (q.Y - 0.5f) * 0.18f;
                        float far = Math.Abs(q.X - line), wide = 0.006f + 0.016f * q.Y;
                        glow = Math.Max(glow, Soft(wide * 4.5f, wide, far));
                        core = Math.Max(core, Soft(wide, wide * 0.5f, far));
                    }
                    return Vector3.Lerp(Vector3.Lerp(c, accent, 0.85f * glow), Vector3.One * 0.97f, core);
                }
                default:
                {
                    // Dark crust with bright cracks, hotter toward the hem.
                    (float near, float next, float seed) = Spots((q + Vector3.One * (Noise(q * 9, 8) * 0.05f)) * 6.5f);
                    float heat = 1.15f - 0.75f * q.Y, gap = next - near;
                    float hot = Math.Clamp((Soft(0.20f, 0.0f, gap) * 0.9f + Soft(0.55f, 0, gap) * 0.25f) * (heat + 0.35f * Noise(q * 7, 9)), 0, 1);
                    Vector3 crust = Vector3.Lerp(dark, black, 0.4f) * (0.8f + 0.5f * seed);
                    return Vector3.Clamp(crust * (1 - hot) + new Vector3(Soft(0.05f, 0.5f, hot), Soft(0.25f, 1.0f, hot) * 0.8f, Soft(0.8f, 1.1f, hot) * 0.4f), Vector3.Zero, Vector3.One);
                }
            }
        }

        static float Wave(float x) => MathF.Sin(x * MathF.PI);

        static float Hash(int x, int y, int z)
        {
            uint h = (uint)(x * 374761393 + y * 668265263) ^ (uint)(z * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0xffffff) / 16777215f;
        }

        /// <summary>Smooth noise from 0 to 1.</summary>
        static float Noise(Vector3 q, int seed)
        {
            q += new Vector3(seed * 17.3f, seed * 9.1f, seed * 5.7f);
            int x = (int)MathF.Floor(q.X), y = (int)MathF.Floor(q.Y), z = (int)MathF.Floor(q.Z);
            float a = q.X - x, b = q.Y - y, c = q.Z - z;
            (a, b, c) = (a * a * (3 - 2 * a), b * b * (3 - 2 * b), c * c * (3 - 2 * c));
            float Row(int j, int k) => Hash(x, y + j, z + k) * (1 - a) + Hash(x + 1, y + j, z + k) * a;
            return (Row(0, 0) * (1 - b) + Row(1, 0) * b) * (1 - c) + (Row(0, 1) * (1 - b) + Row(1, 1) * b) * c;
        }

        /// <summary>How far the nearest and second nearest of some scattered points are, and a number that belongs to the nearest.</summary>
        static (float near, float next, float seed) Spots(Vector3 q)
        {
            int x = (int)MathF.Floor(q.X), y = (int)MathF.Floor(q.Y), z = (int)MathF.Floor(q.Z);
            float near = 9, next = 9, seed = 0;
            for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            for (int k = -1; k <= 1; k++)
            {
                int a = x + i, b = y + j, c = z + k;
                float far = Vector3.DistanceSquared(q, new Vector3(a + Hash(a, b, c), b + Hash(a, b, c + 500), c + Hash(a, b, c + 900)));
                if (far < near) (near, next, seed) = (far, near, Hash(a, b, c + 1300));
                else if (far < next) next = far;
            }
            return (MathF.Sqrt(near), MathF.Sqrt(next), seed);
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
