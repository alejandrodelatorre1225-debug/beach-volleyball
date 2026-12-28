using System.Collections.Generic;
using System.Linq;

namespace Volleyball.Core
{
    /// <summary>Everything about a player that you can pick: who they are, what they're good at, and which model they use.</summary>
    public class PlayerCard
    {
        /// <summary>Also the name of the model files in Resources/Players.</summary>
        public string Id, FullName, Role, BestAt;
        public string ShortName;
        public PlayerStats Stats;
        /// <summary>Set for a player that someone built.</summary>
        public CustomPlayer Custom;

        /// <summary>Counted the same way for everyone: by what the ratings would cost in the player builder.</summary>
        public int Overall => CustomPlayer.OverallOf(CustomPlayer.Cost(Stats.Speed) + CustomPlayer.Cost(Stats.Jump) + CustomPlayer.Cost(Stats.Power)
            + CustomPlayer.Cost(Stats.Accuracy) + CustomPlayer.Cost(Stats.Passing) + CustomPlayer.Cost(Stats.Setting)
            + CustomPlayer.Cost(Stats.Defense) + CustomPlayer.Cost(Stats.Blocking));
    }

    public static class Roster
    {
        public const int MostCustom = 6;

        /// <summary>Everyone who can be picked: the six original players, then the ones people built, then the career player.</summary>
        public static PlayerCard[] Players { get; private set; }
        public static readonly List<CustomPlayer> Custom = new List<CustomPlayer>();

        /// <summary>The career player, once there is one. They can also play in other matches.</summary>
        public static CustomPlayer Career;

        static Roster() => Refresh();

        /// <summary>Call after adding, changing or removing a built player.</summary>
        public static void Refresh() => Players = original.Concat(Custom.Concat(Career == null ? Enumerable.Empty<CustomPlayer>() : new[] { Career }).Select(p => p.ToCard())).ToArray();

        public static PlayerCard Find(string id) => Players.FirstOrDefault(p => p.Id == id);

        /// <summary>To change a player, edit the numbers here. How they look is in Tools/Players/players.py.</summary>
        static readonly PlayerCard[] original =
        {
            Card("Marcus", "Marcus Obi", "Big blocker", "Blocks and hits over the top", 2.06f,
                speed: 62, jump: 86, power: 90, accuracy: 68, passing: 66, setting: 72, defense: 60, blocking: 96, build: 0.8f),
            Card("Kai", "Kai Makoa", "Fast defender", "Dives and long rallies", 1.80f,
                speed: 96, jump: 78, power: 62, accuracy: 86, passing: 90, setting: 82, defense: 96, blocking: 40, build: -0.5f),
            Card("Erik", "Erik Lund", "Power hitter", "The hardest hit in the game", 1.98f,
                speed: 72, jump: 90, power: 97, accuracy: 66, passing: 68, setting: 66, defense: 64, blocking: 80, build: 1),
            Card("Leo", "Leo Moretti", "All-rounder", "No weak spots", 1.90f,
                speed: 80, jump: 80, power: 80, accuracy: 80, passing: 80, setting: 80, defense: 78, blocking: 74, build: 0),
            Card("Maya", "Maya Reyes", "Playmaker", "Perfect sets and cut shots", 1.78f,
                speed: 88, jump: 74, power: 64, accuracy: 94, passing: 92, setting: 97, defense: 84, blocking: 42, build: -0.3f, woman: true),
            Card("Nina", "Nina Cole", "Athlete", "High jump and quick sets", 1.90f,
                speed: 82, jump: 97, power: 82, accuracy: 74, passing: 72, setting: 70, defense: 72, blocking: 84, build: 0.1f, woman: true),
        };

        static PlayerCard Card(string id, string fullName, string role, string bestAt, float height,
            int speed, int jump, int power, int accuracy, int passing, int setting, int defense, int blocking, float build = 0, bool woman = false) => new PlayerCard
        {
            Id = id,
            ShortName = id,
            FullName = fullName,
            Role = role,
            BestAt = bestAt,
            Stats = new PlayerStats
            {
                Name = id, HeightMeters = height, Speed = speed, Jump = jump, Power = power, Accuracy = accuracy,
                Passing = passing, Setting = setting, Defense = defense, Blocking = blocking, Build = build, Woman = woman
            }
        };
    }
}
