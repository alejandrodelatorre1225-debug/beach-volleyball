using System.Linq;

namespace Volleyball.Core
{
    public enum GameMode { Solo, Together, Versus }

    /// <summary>Where a match is played.</summary>
    public enum Place { Beach, Campus, Jungle, Volcano }

    public enum Difficulty { Easy, Medium, Hard, Impossible }

    /// <summary>Everything chosen before a match: who plays, as whom, and to how many points.</summary>
    public class MatchSetup
    {
        public GameMode Mode = GameMode.Solo;
        /// <summary>Places in the roster: two for the home team, then two for the away team.</summary>
        public int[] Picks = { 3, 0, 2, 1 };
        public int Points = 11;
        public Difficulty Difficulty = Difficulty.Easy;
        public Place Place = Place.Beach;
        public static readonly string[] PlaceNames = { "Fiji beach", "College campus", "Jungle", "Volcano" };

        /// <summary>Set for a career match, which has rivals who aren't in the roster.</summary>
        public PlayerCard[] Cards;
        /// <summary>The career level being played, or nothing.</summary>
        public CareerLevel Level;

        public PlayerCard Card(int player) => Cards != null ? Cards[player] : Roster.Players[Picks[player]];
        public PlayerStats[] Stats() => Enumerable.Range(0, 4).Select(i => Card(i).Stats).ToArray();

        // From very late and slow to react, up to sharp on almost every touch.
        static readonly float[] skills = { -0.6f, 0.3f, 0.55f, 0.85f };
        public static float SkillOf(Difficulty difficulty) => skills[(int)difficulty];
        public float ComputerSkill => Level != null ? Level.Skill : SkillOf(Difficulty);

        public string HomeName => Mode == GameMode.Versus ? "BLUE" : Mode == GameMode.Solo ? "YOU" : "YOUR TEAM";
        public string AwayName => Mode == GameMode.Versus ? "RED" : "CPU";
    }
}
