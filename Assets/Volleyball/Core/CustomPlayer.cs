using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Volleyball.Core
{
    public enum Rating { Speed, Jump, Power, Accuracy, Passing, Setting, Defense, Blocking }
    public enum ShirtStyle { Tank, TShirt, LongSleeve }
    public enum ShortsStyle { Short, Long }
    public enum HairStyle { Bald, Buzz, Short, Swept, Curly, Afro, Mohawk, Ponytail, Bun }
    public enum HeadShape { Classic, Oval, Round, Square, Long, Heart, Diamond }
    public enum BeardStyle { None, Stubble, Beard }
    public enum HeadStyle { Nothing, Headband, Cap, BackwardsCap, PartyHat, Propeller, ChefHat, Shark, Viking, Crown }
    public enum ShirtPattern { Plain, SidePanels, Stripes, Sash, ChestBand, Fade, Halves, Tiger, Checks, Leopard, Lightning, Lava }

    /// <summary>
    /// A player that someone built: their body, looks, outfit, and how they spent their skill points.
    /// Height and build decide how high each rating can go.
    /// </summary>
    public class CustomPlayer
    {
        public const int Lowest = 40, Pool = 520;
        public const int ShortestCm = 170, TallestCm = 211;
        public const int RatingCount = 8;
        /// <summary>The build with the most muscle, and the heaviest one.</summary>
        public const int Strongest = 3, MostBuild = 5;

        public string Id = "custom-" + Guid.NewGuid().ToString("N").Substring(0, 8);
        public string FirstName = "New", LastName = "Player";
        public bool Woman;
        public int HeightCm = 190;
        /// <summary>The kind of player they started from, a place in Types.</summary>
        public int Kind = 4;
        /// <summary>From -5 (slim) through 0 (athletic) and 3 (strong) to 5 (bulky).</summary>
        public int Build;
        public int Face, Skin = 3, Eyes, HairColor = 1;
        public HeadShape HeadShape;
        public HairStyle Hair = HairStyle.Short;
        public BeardStyle Beard;
        public ShirtStyle Shirt;
        public ShortsStyle Shorts;
        public ShirtPattern Pattern = ShirtPattern.SidePanels;
        public int Accent, ShortsColor, Number = 10;
        public HeadStyle Head;
        public bool Glasses;
        /// <summary>The highest overall they can reach. It's below 99 only in a career, where winning raises it.</summary>
        public int Limit = 99;
        readonly int[] ratings = Enumerable.Repeat(Lowest, RatingCount).ToArray();

        // ---------------------------------------------------------------- skill points

        public int this[Rating rating] => ratings[(int)rating];

        /// <summary>What it costs to go from a rating to the next one up. Being great costs more than being decent.</summary>
        public static int StepCost(int from) => from < 70 ? 1 : from < 80 ? 2 : from < 90 ? 3 : 4;

        public static int Cost(int rating)
        {
            int total = 0;
            for (int r = Lowest; r < Math.Min(rating, 99); r++) total += StepCost(r);
            return total;
        }

        public int Spent => ratings.Sum(Cost);
        /// <summary>All the points they have, spent or not.</summary>
        public int Points => PointsFor(Limit);
        public int PointsLeft => Points - Spent;

        /// <summary>The most points that don't take a player past an overall.</summary>
        public static int PointsFor(int overall)
        {
            int points = Pool;
            while (points > 0 && OverallOf(points) > overall) points--;
            return points;
        }

        /// <summary>Brings every rating down evenly until the points are enough.</summary>
        public void FitPoints()
        {
            int[] before = (int[])ratings.Clone();
            for (int share = 99; PointsLeft < 0; share--)
                for (int i = 0; i < RatingCount; i++) ratings[i] = Lowest + (before[i] - Lowest) * share / 100;
        }

        /// <summary>The highest this body can take a rating.</summary>
        public int Cap(Rating rating)
        {
            float tall = (HeightCm - ShortestCm) / (float)(TallestCm - ShortestCm);
            float strong = Math.Max(0, Build) / 5f, slim = Math.Max(0, -Build) / 5f;
            float cap;
            switch (rating)
            {
                case Rating.Speed: cap = 99 - 20 * tall - 8 * strong + 5 * slim; break;
                case Rating.Jump: cap = 99 - 14 * tall - 4 * strong + 3 * slim; break;
                case Rating.Power: cap = 80 + 17 * tall + 8 * strong - 8 * slim; break;
                case Rating.Accuracy: cap = 99 - 6 * tall - 3 * strong; break;
                case Rating.Passing: cap = 99 - 11 * tall - 2 * strong; break;
                case Rating.Setting: cap = 99 - 8 * tall - 3 * strong; break;
                case Rating.Defense: cap = 99 - 17 * tall - 5 * strong + 4 * slim; break;
                default: cap = 58 + 39 * tall + 6 * strong - 6 * slim; break;
            }
            return Math.Clamp((int)MathF.Round(cap), Lowest, 99);
        }

        /// <summary>Changes a rating as far as the body and the points left allow. Returns false if nothing changed.</summary>
        public bool Change(Rating rating, int by)
        {
            int before = this[rating], now = before;
            for (int i = 0; i < Math.Abs(by); i++)
            {
                if (by < 0 && now > Lowest) now--;
                else if (by > 0 && now < Cap(rating) && StepCost(now) <= PointsLeft)
                {
                    now++;
                }
                else break;
                ratings[(int)rating] = now;
            }
            return now != before;
        }

        /// <summary>Call after changing height or build. Points above the new limits come back.</summary>
        public void FitBody()
        {
            HeightCm = Math.Clamp(HeightCm, ShortestCm, TallestCm);
            Build = Math.Clamp(Build, -5, MostBuild);
            foreach (Rating r in Enum.GetValues(typeof(Rating)))
                ratings[(int)r] = Math.Clamp(ratings[(int)r], Lowest, Cap(r));
        }

        /// <summary>60 with nothing spent, 99 with the whole pool spent. A 99 still can't be great at everything.</summary>
        public int Overall => OverallOf(Spent);

        public static int OverallOf(int spent) => 60 + (int)MathF.Round(39 * MathF.Pow(Math.Clamp(spent / (float)Pool, 0, 1), 1.5f));

        // ---------------------------------------------------------------- ready-made builds

        public static readonly (string name, int height, int build, Rating[] order)[] Types =
        {
            ("Blocker", 208, 3, new[] { Rating.Blocking, Rating.Power, Rating.Jump, Rating.Setting, Rating.Passing }),
            ("Defender", 180, -2, new[] { Rating.Defense, Rating.Speed, Rating.Passing, Rating.Accuracy, Rating.Setting }),
            ("Power hitter", 200, 5, new[] { Rating.Power, Rating.Jump, Rating.Accuracy, Rating.Blocking, Rating.Passing }),
            ("Playmaker", 184, 0, new[] { Rating.Setting, Rating.Passing, Rating.Accuracy, Rating.Speed, Rating.Defense }),
            ("All-rounder", 192, 0, new Rating[0]),
        };

        /// <summary>Spends every point the way a kind of player would.</summary>
        public void Become(int type)
        {
            var (_, height, build, order) = Types[type];
            Kind = type;
            HeightCm = height;
            Build = build;
            for (int i = 0; i < RatingCount; i++) ratings[i] = Lowest;
            foreach (Rating r in Enum.GetValues(typeof(Rating))) Change(r, 65 - Lowest);
            foreach (Rating r in order) Change(r, 92 - this[r]);
            SpendRest();
        }

        /// <summary>Spends what's left a little at a time, on the lowest rating that has room.</summary>
        public void SpendRest()
        {
            while (true)
            {
                Rating? next = null;
                foreach (Rating r in Enum.GetValues(typeof(Rating)))
                    if (this[r] < Cap(r) && StepCost(this[r]) <= PointsLeft && (next == null || this[r] < this[next.Value])) next = r;
                if (next == null) return;
                Change(next.Value, 1);
            }
        }

        /// <summary>What they're best at in a word or two. Ties go to the kind of player they started from.</summary>
        public string TypeName
        {
            get
            {
                var values = ratings.OrderByDescending(r => r).ToArray();
                if (values[0] - values[RatingCount - 1] < 14) return "All-rounder";
                int best = -1;
                float most = 0;
                for (int i = 0; i < Types.Length - 1; i++)
                {
                    Rating[] order = Types[i].order;
                    float score = (this[order[0]] * 3 + this[order[1]] * 2 + this[order[2]]) / 6f + (i == Kind ? 2 : 0);
                    if (score <= most) continue;
                    most = score;
                    best = i;
                }
                return best == 0 && HeightCm >= 198 ? "Big blocker" : Types[best].name;
            }
        }

        public string FullName => (FirstName + " " + LastName).Trim();

        public PlayerCard ToCard()
        {
            var order = ((Rating[])Enum.GetValues(typeof(Rating))).OrderByDescending(r => this[r]).Take(2).Select(r => Words(r).ToLowerInvariant());
            string best = string.Join(" and ", order);
            return new PlayerCard
            {
                Id = Id, ShortName = FirstName, FullName = FullName, Role = TypeName, Custom = this,
                BestAt = "Best at " + best,
                Stats = new PlayerStats
                {
                    Name = Id, HeightMeters = HeightCm / 100f, Build = Build / 5f, Woman = Woman, Speed = this[Rating.Speed], Jump = this[Rating.Jump], Power = this[Rating.Power],
                    Accuracy = this[Rating.Accuracy], Passing = this[Rating.Passing], Setting = this[Rating.Setting],
                    Defense = this[Rating.Defense], Blocking = this[Rating.Blocking]
                }
            };
        }

        public string BuildName =>
            Build == 0 ? "Athletic" : Build < 0 ? "Slim " + -Build : Build <= Strongest ? "Strong " + Build : "Bulky " + (Build - Strongest);

        public static string Words(Rating rating) =>
            rating == Rating.Power ? "Hit power" : rating == Rating.Accuracy ? "Hit accuracy" : rating.ToString();

        // ---------------------------------------------------------------- saving

        static string Clean(string text) => new string((text ?? "").Where(c => !char.IsControl(c) && c != '=').ToArray());

        /// <summary>One "name = value" on each line, so a save from an older version still loads.</summary>
        public string Save()
        {
            var lines = new List<string>
            {
                "Id=" + Id, "FirstName=" + Clean(FirstName), "LastName=" + Clean(LastName), "Woman=" + (Woman ? 1 : 0),
                "Kind=" + Kind, "HeightCm=" + HeightCm, "Build=" + Build, "Face=" + Face, "HeadShape=" + (int)HeadShape, "Skin=" + Skin, "Eyes=" + Eyes, "HairColor=" + HairColor,
                "Hair=" + (int)Hair, "Beard=" + (int)Beard, "Shirt=" + (int)Shirt, "Shorts=" + (int)Shorts, "Pattern=" + (int)Pattern,
                "Accent=" + Accent, "ShortsColor=" + ShortsColor, "Number=" + Number, "Head=" + (int)Head, "Glasses=" + (Glasses ? 1 : 0),
                "Limit=" + Limit, "Ratings=" + string.Join(",", ratings)
            };
            return string.Join("\n", lines);
        }

        /// <summary>Puts the player back to how they were when they were saved as this text.</summary>
        public void Restore(string text)
        {
            CustomPlayer was = Load(text);
            foreach (var field in typeof(CustomPlayer).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
                field.SetValue(this, field.GetValue(was));
            was.ratings.CopyTo(ratings, 0);
        }

        /// <summary>Everything that changes how the player looks, to tell when to draw them again.</summary>
        public string Looks => string.Join(",", Woman, HeightCm, Build, Face, HeadShape, Skin, Eyes, HairColor, Hair, Beard, Shirt, Shorts, Pattern, Accent, ShortsColor, Number, Head, Glasses);

        /// <summary>Only what changes the colours on the player.</summary>
        public string Colors => string.Join(",", Woman, Skin, Eyes, HairColor, Hair, Beard, Pattern, Accent, ShortsColor, Number);

        /// <summary>Reads a save. Anything missing or out of range becomes something allowed.</summary>
        public static CustomPlayer Load(string text)
        {
            var values = new Dictionary<string, string>();
            foreach (string line in (text ?? "").Split('\n'))
            {
                int at = line.IndexOf('=');
                if (at > 0) values[line.Substring(0, at).Trim()] = line.Substring(at + 1).Trim();
            }
            if (!values.TryGetValue("Id", out string id) || id.Length == 0 || id.Any(c => !char.IsLetterOrDigit(c) && c != '-')) return null;
            string Word(string name, string otherwise) => values.TryGetValue(name, out string v) && v.Length > 0 ? v : otherwise;
            int Whole(string name, int otherwise, int low, int high) =>
                values.TryGetValue(name, out string v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? Math.Clamp(n, low, high) : otherwise;
            T Kind<T>(string name) where T : Enum => (T)Enum.ToObject(typeof(T), Whole(name, 0, 0, Enum.GetValues(typeof(T)).Length - 1));

            int face = Whole("Face", 0, 0, 99);
            var player = new CustomPlayer
            {
                Id = id, FirstName = Word("FirstName", Word("LastName", "") == "" ? "New" : ""), LastName = Word("LastName", ""), Woman = Whole("Woman", 0, 0, 1) == 1,
                Kind = Whole("Kind", 4, 0, Types.Length - 1),
                HeightCm = Whole("HeightCm", 190, ShortestCm, TallestCm), Build = Whole("Build", 0, -5, 5),
                Face = Math.Min(face, Palette.Faces.Length - 1), Skin = Whole("Skin", 3, 0, Palette.Skin.Length - 1),
                // Players from before head and face were chosen separately keep the head their face came with.
                HeadShape = values.ContainsKey("HeadShape") ? Kind<HeadShape>("HeadShape") : Palette.OldHeads[Math.Min(face, Palette.OldHeads.Length - 1)],
                Eyes = Whole("Eyes", 0, 0, Palette.Eyes.Length - 1), HairColor = Whole("HairColor", 1, 0, Palette.Hair.Length - 1),
                Hair = Kind<HairStyle>("Hair"), Beard = Kind<BeardStyle>("Beard"), Shirt = Kind<ShirtStyle>("Shirt"), Shorts = Kind<ShortsStyle>("Shorts"),
                Pattern = Kind<ShirtPattern>("Pattern"), Accent = Whole("Accent", 0, 0, Palette.Cloth.Length - 1),
                ShortsColor = Whole("ShortsColor", 0, 0, Palette.Shorts.Length - 1), Number = Whole("Number", 10, 0, 99),
                Head = Kind<HeadStyle>("Head"), Glasses = Whole("Glasses", 0, 0, 1) == 1, Limit = Whole("Limit", 99, 60, 99)
            };
            string[] saved = Word("Ratings", "").Split(',');
            // Bought one by one, so an edited file can't hold more points than the pool.
            for (int i = 0; i < RatingCount && i < saved.Length; i++)
                if (int.TryParse(saved[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int r)) player.Change((Rating)i, Math.Clamp(r, Lowest, 99) - Lowest);
            return player;
        }
    }
}
