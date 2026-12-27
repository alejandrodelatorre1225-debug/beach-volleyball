using System.Linq;

namespace Volleyball.Core
{
    public enum GameMode { Solo, Together, Versus }

    public enum Difficulty { Easy, Medium, Hard }

    /// <summary>Everything chosen before a match: who plays, as whom, and to how many points.</summary>
    public class MatchSetup
    {
        public GameMode Mode = GameMode.Solo;
        /// <summary>Places in the roster: two for the home team, then two for the away team.</summary>
        public int[] Picks = { 3, 0, 2, 1 };
        public int Points = 11;
        public Difficulty Difficulty = Difficulty.Easy;

        public PlayerCard Card(int player) => Roster.Players[Picks[player]];
        public PlayerStats[] Stats() => Picks.Select(i => Roster.Players[i].Stats).ToArray();

        public float ComputerSkill =>
            Difficulty == Difficulty.Easy ? ComputerPlayer.StarterSkill : Difficulty == Difficulty.Medium ? 0.55f : 0.85f;

        public string HomeName => Mode == GameMode.Versus ? "BLUE" : Mode == GameMode.Solo ? "YOU" : "YOUR TEAM";
        public string AwayName => Mode == GameMode.Versus ? "RED" : "CPU";
    }
}
