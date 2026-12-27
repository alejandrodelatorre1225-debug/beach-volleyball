namespace Volleyball.Core
{
    public class PlayerLine
    {
        public int Kills, Aces, Blocks, Digs, Perfects;
        public int Points => Kills + Aces + Blocks;
    }

    /// <summary>Keeps the numbers for the screen at the end of a match.</summary>
    public class MatchStats
    {
        public readonly PlayerLine[] Players = { new PlayerLine(), new PlayerLine(), new PlayerLine(), new PlayerLine() };

        public MatchStats(Match match)
        {
            Touch before = Touch.Serve;
            match.Touched += e =>
            {
                PlayerLine line = Players[e.Player.Id];
                if (e.Grade == Grade.Perfect && e.Touch != Touch.Block) line.Perfects++;
                // Keeping an attack off the sand is a dig.
                if (e.Touch == Touch.Pass && (before == Touch.Spike || before == Touch.SoftShot)) line.Digs++;
                before = e.Touch;
            };
            match.PointEnded += () =>
            {
                if (match.LastToucher == null || match.PointWinner != match.LastTouchTeam) return;
                PlayerLine line = Players[match.LastToucher.Id];
                if (match.LastTouch == Touch.Serve) line.Aces++;
                else if (match.LastTouch == Touch.Block) line.Blocks++;
                else if (match.LastTouch == Touch.Spike || match.LastTouch == Touch.SoftShot) line.Kills++;
            };
        }

        /// <summary>The player who did the most for the winning team.</summary>
        public int Best(int team)
        {
            int Value(int i) => Players[i].Points * 3 + Players[i].Digs * 2 + Players[i].Perfects;
            return Value(team * 2) >= Value(team * 2 + 1) ? team * 2 : team * 2 + 1;
        }
    }
}
