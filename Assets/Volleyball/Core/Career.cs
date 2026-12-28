using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Volleyball.Core
{
    /// <summary>One step of the career: who you face, where, and what winning gives you.</summary>
    public class CareerLevel
    {
        public int Number;
        public string Name;
        public Place Place;
        public int Points;
        public Difficulty Difficulty;
        /// <summary>How sharp the rivals are. It rises a little on every level, also between two difficulties.</summary>
        public float Skill;
        public CustomPlayer[] Rivals;
        /// <summary>The overall your player can reach after winning, or 0 if it stays the same.</summary>
        public int Limit;
        public HeadStyle? Hat;
        public ShirtPattern? Pattern;
    }

    /// <summary>
    /// The way from an unknown 75 to a 99: ten levels, each open once the one before is beaten.
    /// Some raise how good your player can get, and all of them unlock something to wear.
    /// </summary>
    public class Career
    {
        public const string PlayerId = "career";
        public const int FirstLimit = 75;

        /// <summary>Nothing until the career has started.</summary>
        public CustomPlayer Player { get; private set; }
        /// <summary>How many levels are beaten.</summary>
        public int Beaten { get; private set; }
        /// <summary>The teammate, by their id in the roster.</summary>
        public string Partner = "Leo";

        public bool Finished => Beaten >= Levels.Length;
        /// <summary>The next level to beat, or the last one when all are beaten.</summary>
        public CareerLevel Next => Levels[Math.Min(Beaten, Levels.Length - 1)];
        public bool Open(CareerLevel level) => level.Number <= Beaten + 1;
        public int Limit => Levels.Take(Beaten).Select(l => l.Limit).Append(FirstLimit).Max();

        // ---------------------------------------------------------------- what can be worn

        public static CareerLevel LevelOf(HeadStyle hat) => Levels.FirstOrDefault(l => l.Hat == hat);
        public static CareerLevel LevelOf(ShirtPattern pattern) => Levels.FirstOrDefault(l => l.Pattern == pattern);
        public bool Has(HeadStyle hat) => (LevelOf(hat)?.Number ?? 0) <= Beaten;
        public bool Has(ShirtPattern pattern) => (LevelOf(pattern)?.Number ?? 0) <= Beaten;
        public int LockedHats => Levels.Skip(Beaten).Count(l => l.Hat != null);
        public int LockedPatterns => Levels.Skip(Beaten).Count(l => l.Pattern != null);

        // ---------------------------------------------------------------- playing it

        /// <summary>Starts from the first level with a player, who keeps their looks and body but only as many points as a beginner.</summary>
        public void Begin(CustomPlayer player)
        {
            Beaten = 0;
            Player = CustomPlayer.Load(player.Save());
            Player.Id = PlayerId;
            Player.Limit = FirstLimit;
            Player.FitPoints();
        }

        public void Reset()
        {
            Player = null;
            Beaten = 0;
        }

        /// <summary>Call after winning a level. Returns false if it was beaten before, so there's nothing new.</summary>
        public bool Win(CareerLevel level)
        {
            if (level.Number != Beaten + 1) return false;
            Beaten++;
            Player.Limit = Limit;
            return true;
        }

        public MatchSetup Setup(CareerLevel level) => new MatchSetup
        {
            Mode = GameMode.Solo, Place = level.Place, Points = level.Points, Difficulty = level.Difficulty, Level = level,
            Cards = new[] { Player.ToCard(), (Roster.Find(Partner) ?? Roster.Players[3]), level.Rivals[0].ToCard(), level.Rivals[1].ToCard() }
        };

        // ---------------------------------------------------------------- saving

        public string Save() => $"Beaten={Beaten}\nPartner={Partner}" + (Player == null ? "" : "\n" + Player.Save());

        /// <summary>Reads a save into this career. A broken one leaves it unstarted.</summary>
        public void Load(string text)
        {
            Reset();
            CustomPlayer player = CustomPlayer.Load(text);
            if (player == null) return;
            foreach (string line in text.Split('\n'))
            {
                if (line.StartsWith("Beaten=") && int.TryParse(line.Substring(7), NumberStyles.Integer, CultureInfo.InvariantCulture, out int beaten))
                    Beaten = Math.Clamp(beaten, 0, Levels.Length);
                else if (line.StartsWith("Partner=")) Partner = line.Substring(8).Trim();
            }
            Player = player;
            Player.Id = PlayerId;
            Player.Limit = Limit;
            Player.FitPoints();
        }

        // ---------------------------------------------------------------- the levels

        public static readonly CareerLevel[] Levels = Number(
            Level("First serve", Place.Beach, 5, Difficulty.Easy, -0.60f,
                Rival("Sandy", "Shaw", 3, 66, p => { p.Woman = true; p.Skin = 1; p.Hair = HairStyle.Ponytail; p.HairColor = 6; p.Head = HeadStyle.PartyHat; p.Accent = 9; p.Pattern = ShirtPattern.Plain; p.Number = 1; p.Face = 8; }),
                Rival("Bo", "Walsh", 4, 66, p => { p.Skin = 2; p.Hair = HairStyle.Swept; p.HairColor = 4; p.Accent = 4; p.Pattern = ShirtPattern.ChestBand; p.Number = 2; p.Face = 9; p.Shirt = ShirtStyle.TShirt; }),
                hat: HeadStyle.PartyHat),
            Level("Beach locals", Place.Beach, 7, Difficulty.Easy, -0.35f,
                Rival("Koa", "Vega", 1, 71, p => { p.Skin = 6; p.Hair = HairStyle.Curly; p.HairColor = 0; p.Accent = 7; p.Pattern = ShirtPattern.Tiger; p.Number = 8; p.Face = 3; }),
                Rival("Rio", "Santos", 2, 71, p => { p.Skin = 5; p.Hair = HairStyle.Buzz; p.HairColor = 0; p.Beard = BeardStyle.Stubble; p.Accent = 7; p.Pattern = ShirtPattern.SidePanels; p.Glasses = true; p.Number = 18; p.Face = 7; }),
                pattern: ShirtPattern.Tiger),
            Level("Rookies", Place.Campus, 7, Difficulty.Easy, -0.10f,
                Rival("Max", "Bell", 0, 75, p => { p.Skin = 1; p.Hair = HairStyle.Short; p.HairColor = 5; p.Head = HeadStyle.Propeller; p.Accent = 2; p.Number = 5; p.Face = 6; p.Shirt = ShirtStyle.TShirt; }),
                Rival("Ivy", "Park", 3, 75, p => { p.Woman = true; p.Skin = 2; p.Hair = HairStyle.Bun; p.HairColor = 0; p.Accent = 2; p.Pattern = ShirtPattern.Sash; p.Number = 6; p.Face = 3; p.Shirt = ShirtStyle.TShirt; }),
                limit: 85, hat: HeadStyle.Propeller),
            Level("Campus final", Place.Campus, 7, Difficulty.Medium, 0.15f,
                Rival("Dre", "Hayes", 2, 79, p => { p.Skin = 8; p.Hair = HairStyle.Afro; p.HairColor = 0; p.Head = HeadStyle.Headband; p.Accent = 0; p.Pattern = ShirtPattern.Checks; p.Number = 32; p.Face = 2; }),
                Rival("Theo", "Grant", 1, 79, p => { p.Skin = 3; p.Hair = HairStyle.Swept; p.HairColor = 2; p.Accent = 0; p.Pattern = ShirtPattern.Halves; p.Number = 14; p.Face = 4; }),
                pattern: ShirtPattern.Checks),
            Level("Jungle trail", Place.Jungle, 7, Difficulty.Medium, 0.30f,
                Rival("Gus", "Moss", 0, 82, p => { p.Skin = 1; p.Hair = HairStyle.Bald; p.Beard = BeardStyle.Beard; p.HairColor = 4; p.Head = HeadStyle.ChefHat; p.Accent = 5; p.Pattern = ShirtPattern.Stripes; p.Number = 50; p.Face = 5; }),
                Rival("Luz", "Rivera", 4, 82, p => { p.Woman = true; p.Skin = 5; p.Hair = HairStyle.Ponytail; p.HairColor = 1; p.Accent = 6; p.Number = 11; p.Face = 9; }),
                hat: HeadStyle.ChefHat),
            Level("The temple", Place.Jungle, 11, Difficulty.Medium, 0.42f,
                Rival("Zuri", "Okafor", 2, 85, p => { p.Woman = true; p.Skin = 9; p.Hair = HairStyle.Buzz; p.HairColor = 6; p.Accent = 2; p.Pattern = ShirtPattern.Leopard; p.Number = 9; p.Face = 0; }),
                Rival("Tane", "Cruz", 0, 85, p => { p.Skin = 6; p.Hair = HairStyle.Bun; p.HairColor = 0; p.Beard = BeardStyle.Beard; p.Accent = 2; p.Pattern = ShirtPattern.Leopard; p.Number = 21; p.Face = 1; }),
                limit: 95, pattern: ShirtPattern.Leopard),
            Level("Shark bay", Place.Beach, 11, Difficulty.Hard, 0.52f,
                Rival("Finn", "Reid", 1, 89, p => { p.Skin = 0; p.Hair = HairStyle.Short; p.HairColor = 7; p.Head = HeadStyle.Shark; p.Accent = 4; p.Pattern = ShirtPattern.Fade; p.Number = 88; p.Face = 6; }),
                Rival("Marina", "Diaz", 3, 89, p => { p.Woman = true; p.Skin = 4; p.Hair = HairStyle.Ponytail; p.HairColor = 10; p.Accent = 4; p.Pattern = ShirtPattern.Fade; p.Glasses = true; p.Number = 77; p.Face = 2; }),
                hat: HeadStyle.Shark),
            Level("The storm", Place.Campus, 11, Difficulty.Hard, 0.60f,
                Rival("Jett", "Stone", 2, 92, p => { p.Skin = 3; p.Hair = HairStyle.Mohawk; p.HairColor = 9; p.Accent = 2; p.Pattern = ShirtPattern.Lightning; p.Number = 99; p.Face = 7; }),
                Rival("Raye", "Kim", 4, 92, p => { p.Woman = true; p.Skin = 1; p.Hair = HairStyle.Bun; p.HairColor = 11; p.Accent = 2; p.Pattern = ShirtPattern.Lightning; p.Number = 13; p.Face = 3; }),
                pattern: ShirtPattern.Lightning),
            Level("The crater", Place.Volcano, 11, Difficulty.Hard, 0.70f,
                Rival("Bjorn", "Nash", 0, 95, p => { p.Skin = 0; p.Hair = HairStyle.Ponytail; p.HairColor = 4; p.Beard = BeardStyle.Beard; p.Head = HeadStyle.Viking; p.Accent = 1; p.Pattern = ShirtPattern.SidePanels; p.Number = 66; p.Face = 7; }),
                Rival("Freya", "West", 2, 95, p => { p.Woman = true; p.Skin = 1; p.Hair = HairStyle.Ponytail; p.HairColor = 7; p.Head = HeadStyle.Viking; p.Accent = 1; p.Pattern = ShirtPattern.SidePanels; p.Number = 33; p.Face = 6; }),
                limit: 99, hat: HeadStyle.Viking),
            Level("The volcano", Place.Volcano, 15, Difficulty.Impossible, 0.85f,
                Rival("Ash", "Torres", 2, 99, p => { p.Skin = 7; p.Hair = HairStyle.Buzz; p.HairColor = 0; p.Beard = BeardStyle.Stubble; p.Head = HeadStyle.Crown; p.Accent = 2; p.ShortsColor = 2; p.Pattern = ShirtPattern.Lava; p.Number = 0; p.Face = 1; }),
                Rival("Ember", "Young", 1, 99, p => { p.Woman = true; p.Skin = 3; p.Hair = HairStyle.Ponytail; p.HairColor = 4; p.Accent = 2; p.ShortsColor = 2; p.Pattern = ShirtPattern.Lava; p.Number = 98; p.Face = 5; }),
                hat: HeadStyle.Crown, pattern: ShirtPattern.Lava));

        static CareerLevel[] Number(params CareerLevel[] levels)
        {
            for (int i = 0; i < levels.Length; i++) levels[i].Number = i + 1;
            return levels;
        }

        static CareerLevel Level(string name, Place place, int points, Difficulty difficulty, float skill, CustomPlayer first, CustomPlayer second,
            int limit = 0, HeadStyle? hat = null, ShirtPattern? pattern = null) => new CareerLevel
        {
            Name = name, Place = place, Points = points, Difficulty = difficulty, Skill = skill, Rivals = new[] { first, second }, Limit = limit, Hat = hat, Pattern = pattern
        };

        static CustomPlayer Rival(string first, string last, int kind, int overall, Action<CustomPlayer> look)
        {
            var player = new CustomPlayer { Id = "rival-" + first.ToLowerInvariant(), FirstName = first, LastName = last, Limit = overall };
            player.Become(kind);
            look(player);
            return player;
        }

        // ---------------------------------------------------------------- words

        public static string Words(HeadStyle hat)
        {
            switch (hat)
            {
                case HeadStyle.BackwardsCap: return "Cap backwards";
                case HeadStyle.PartyHat: return "Party hat";
                case HeadStyle.Propeller: return "Propeller hat";
                case HeadStyle.ChefHat: return "Chef hat";
                case HeadStyle.Shark: return "Shark hat";
                case HeadStyle.Viking: return "Viking helmet";
                default: return hat.ToString();
            }
        }

        public static string Words(ShirtPattern pattern)
        {
            switch (pattern)
            {
                case ShirtPattern.SidePanels: return "Side panels";
                case ShirtPattern.ChestBand: return "Chest band";
                case ShirtPattern.Tiger: return "Tiger stripes";
                default: return pattern.ToString();
            }
        }

        /// <summary>What a level gives, one line for each.</summary>
        public static IEnumerable<string> Rewards(CareerLevel level)
        {
            if (level.Limit > 0) yield return $"Your player can reach {level.Limit}";
            if (level.Hat != null) yield return Words(level.Hat.Value);
            if (level.Pattern != null) yield return Words(level.Pattern.Value) + " jersey";
        }
    }
}
