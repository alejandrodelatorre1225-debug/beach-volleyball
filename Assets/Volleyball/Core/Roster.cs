namespace Volleyball.Core
{
    /// <summary>Everything about a player that you can pick: who they are, what they're good at, and which model they use.</summary>
    public class PlayerCard
    {
        /// <summary>Also the name of the model files in Resources/Players.</summary>
        public string Id, FullName, Role, BestAt;
        public PlayerStats Stats;

        public int Overall => (Stats.Speed + Stats.Jump + Stats.Power + Stats.Accuracy + Stats.Passing + Stats.Setting
            + Stats.Defense + Stats.Blocking + 4) / 8;
    }

    public static class Roster
    {
        /// <summary>To change a player, edit the numbers here. How they look is in Tools/Players/players.py.</summary>
        public static readonly PlayerCard[] Players =
        {
            Card("Marcus", "Marcus Obi", "Big blocker", "Blocks and hits over the top", 2.06f,
                speed: 62, jump: 86, power: 90, accuracy: 68, passing: 66, setting: 72, defense: 60, blocking: 96),
            Card("Kai", "Kai Makoa", "Fast defender", "Dives and long rallies", 1.80f,
                speed: 96, jump: 78, power: 62, accuracy: 86, passing: 90, setting: 82, defense: 96, blocking: 40),
            Card("Erik", "Erik Lund", "Power hitter", "The hardest hit in the game", 1.98f,
                speed: 72, jump: 90, power: 97, accuracy: 66, passing: 68, setting: 66, defense: 64, blocking: 80),
            Card("Leo", "Leo Moretti", "All-rounder", "No weak spots", 1.90f,
                speed: 80, jump: 80, power: 80, accuracy: 80, passing: 80, setting: 80, defense: 78, blocking: 74),
            Card("Maya", "Maya Reyes", "Playmaker", "Perfect sets and cut shots", 1.78f,
                speed: 88, jump: 74, power: 64, accuracy: 94, passing: 92, setting: 97, defense: 84, blocking: 42),
            Card("Nina", "Nina Cole", "Athlete", "High jump and quick sets", 1.90f,
                speed: 82, jump: 97, power: 82, accuracy: 74, passing: 72, setting: 70, defense: 72, blocking: 84),
        };

        static PlayerCard Card(string id, string fullName, string role, string bestAt, float height,
            int speed, int jump, int power, int accuracy, int passing, int setting, int defense, int blocking) => new PlayerCard
        {
            Id = id,
            FullName = fullName,
            Role = role,
            BestAt = bestAt,
            Stats = new PlayerStats
            {
                Name = id, HeightMeters = height, Speed = speed, Jump = jump, Power = power, Accuracy = accuracy,
                Passing = passing, Setting = setting, Defense = defense, Blocking = blocking
            }
        };
    }
}
