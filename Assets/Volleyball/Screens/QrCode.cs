using System;
using System.Text;

namespace Volleyball.Screens
{
    /// <summary>
    /// Makes the square code a phone camera can open. Holds up to 78 letters, which is plenty for a local address.
    /// Follows ISO/IEC 18004: byte mode, error correction level L, versions 1 to 4.
    /// </summary>
    public class QrCode
    {
        // For versions 1 to 4 at level L there is one block of data.
        static readonly int[] DataBytes = { 19, 34, 55, 80 }, CheckBytes = { 7, 10, 15, 20 };

        public readonly int Size;
        readonly bool[,] dark, fixedPart;

        public bool this[int x, int y] => dark[x, y];

        public QrCode(string text)
        {
            byte[] letters = Encoding.UTF8.GetBytes(text);
            int version = Array.FindIndex(DataBytes, n => letters.Length + 2 <= n) + 1;
            if (version == 0) throw new ArgumentException("That's too long for a code.", nameof(text));
            Size = 17 + version * 4;
            dark = new bool[Size, Size];
            fixedPart = new bool[Size, Size];

            DrawFixedParts(version);
            DrawData(WithChecks(Pack(letters, DataBytes[version - 1]), CheckBytes[version - 1]));

            // Try every mask, and keep the one that is easiest to scan.
            int best = 0, bestPenalty = int.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                Mask(mask);
                DrawFormat(mask);
                int penalty = Penalty();
                if (penalty < bestPenalty) (best, bestPenalty) = (mask, penalty);
                Mask(mask);     // a second time undoes it
            }
            Mask(best);
            DrawFormat(best);
        }

        static byte[] Pack(byte[] letters, int size)
        {
            var bits = new bool[size * 8];
            int at = 0;
            void Add(int value, int count)
            {
                for (int i = count - 1; i >= 0 && at < bits.Length; i--) bits[at++] = (value >> i & 1) != 0;
            }
            Add(4, 4);
            Add(letters.Length, 8);
            foreach (byte b in letters) Add(b, 8);
            Add(0, 4);
            at = (at + 7) / 8 * 8;
            for (int pad = 0xEC; at < bits.Length; pad ^= 0xEC ^ 0x11) Add(pad, 8);
            var bytes = new byte[size];
            for (int i = 0; i < bits.Length; i++)
                if (bits[i]) bytes[i / 8] |= (byte)(128 >> i % 8);
            return bytes;
        }

        /// <summary>Adds Reed-Solomon check bytes, so a smudged code still reads.</summary>
        static byte[] WithChecks(byte[] data, int count)
        {
            var divisor = new byte[count];
            divisor[count - 1] = 1;
            int root = 1;
            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < count; j++)
                {
                    divisor[j] = Multiply(divisor[j], root);
                    if (j + 1 < count) divisor[j] ^= divisor[j + 1];
                }
                root = Multiply(root, 2);
            }
            var rest = new byte[count];
            foreach (byte b in data)
            {
                int factor = b ^ rest[0];
                Array.Copy(rest, 1, rest, 0, count - 1);
                rest[count - 1] = 0;
                for (int i = 0; i < count; i++) rest[i] ^= Multiply(divisor[i], factor);
            }
            var all = new byte[data.Length + count];
            data.CopyTo(all, 0);
            rest.CopyTo(all, data.Length);
            return all;
        }

        static byte Multiply(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = z << 1 ^ (z >> 7) * 0x11D;
                z ^= (y >> i & 1) * x;
            }
            return (byte)z;
        }

        void Fix(int x, int y, bool isDark)
        {
            if (x < 0 || y < 0 || x >= Size || y >= Size) return;
            dark[x, y] = isDark;
            fixedPart[x, y] = true;
        }

        void DrawFixedParts(int version)
        {
            for (int i = 0; i < Size; i++)
            {
                Fix(6, i, i % 2 == 0);
                Fix(i, 6, i % 2 == 0);
            }
            foreach ((int cx, int cy) in new[] { (3, 3), (Size - 4, 3), (3, Size - 4) })
                for (int dy = -4; dy <= 4; dy++)
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        int ring = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        Fix(cx + dx, cy + dy, ring != 2 && ring != 4);
                    }
            if (version > 1)
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                        Fix(Size - 7 + dx, Size - 7 + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            DrawFormat(0);
        }

        void DrawFormat(int mask)
        {
            int data = 1 << 3 | mask, rest = data;      // 1 means level L
            for (int i = 0; i < 10; i++) rest = rest << 1 ^ (rest >> 9) * 0x537;
            int bits = (data << 10 | rest) ^ 0x5412;
            bool Bit(int i) => (bits >> i & 1) != 0;
            for (int i = 0; i <= 5; i++) Fix(8, i, Bit(i));
            Fix(8, 7, Bit(6));
            Fix(8, 8, Bit(7));
            Fix(7, 8, Bit(8));
            for (int i = 9; i < 15; i++) Fix(14 - i, 8, Bit(i));
            for (int i = 0; i < 8; i++) Fix(Size - 1 - i, 8, Bit(i));
            for (int i = 8; i < 15; i++) Fix(8, Size - 15 + i, Bit(i));
            Fix(8, Size - 8, true);
        }

        /// <summary>Fills two columns at a time, zigzagging up and down from the right.</summary>
        void DrawData(byte[] bytes)
        {
            int i = 0;
            for (int right = Size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int step = 0; step < Size; step++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool up = (right + 1 & 2) == 0;
                        int y = up ? Size - 1 - step : step;
                        if (fixedPart[x, y] || i >= bytes.Length * 8) continue;
                        dark[x, y] = (bytes[i >> 3] >> 7 - (i & 7) & 1) != 0;
                        i++;
                    }
            }
        }

        void Mask(int mask)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    bool flip;
                    switch (mask)
                    {
                        case 0: flip = (x + y) % 2 == 0; break;
                        case 1: flip = y % 2 == 0; break;
                        case 2: flip = x % 3 == 0; break;
                        case 3: flip = (x + y) % 3 == 0; break;
                        case 4: flip = (x / 3 + y / 2) % 2 == 0; break;
                        case 5: flip = x * y % 2 + x * y % 3 == 0; break;
                        case 6: flip = (x * y % 2 + x * y % 3) % 2 == 0; break;
                        default: flip = ((x + y) % 2 + x * y % 3) % 2 == 0; break;
                    }
                    if (flip && !fixedPart[x, y]) dark[x, y] = !dark[x, y];
                }
        }

        /// <summary>Counts long runs, solid squares and an uneven balance, which make a code harder to scan.</summary>
        int Penalty()
        {
            int total = 0, count = 0;
            for (int a = 0; a < Size; a++)
            {
                int runX = 0, runY = 0;
                for (int b = 0; b < Size; b++)
                {
                    if (dark[b, a]) count++;
                    runX = b > 0 && dark[b, a] == dark[b - 1, a] ? runX + 1 : 1;
                    runY = b > 0 && dark[a, b] == dark[a, b - 1] ? runY + 1 : 1;
                    total += (runX == 5 ? 3 : runX > 5 ? 1 : 0) + (runY == 5 ? 3 : runY > 5 ? 1 : 0);
                    if (a > 0 && b > 0 && dark[a, b] == dark[a - 1, b] && dark[a, b] == dark[a, b - 1] && dark[a, b] == dark[a - 1, b - 1])
                        total += 3;
                }
            }
            return total + Math.Abs(count * 20 - Size * Size * 10) / (Size * Size) * 10;
        }
    }
}
