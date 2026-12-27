using System;
using System.Numerics;

namespace Volleyball.Core
{
    /// <summary>
    /// Where the camera stands behind the blue side. It moves in close during a rally, and drops back for a serve,
    /// a deep ball, or a ball high above the net.
    /// </summary>
    public class MatchCamera
    {
        public const float FieldOfView = 42;
        const float Nearest = -13.2f, Farthest = -17.8f, Behind = 8.4f;

        public Vector3 Position { get; private set; }
        public Vector3 LookAt { get; private set; }

        float x, z = Farthest;

        public MatchCamera() => Place();

        public void Update(Match match, float dt)
        {
            Ball ball = match.Ball;
            x += (Math.Clamp(ball.Position.X, -5, 5) * 0.35f - x) * (1 - MathF.Exp(-3 * dt));

            // Keep the blue players' feet and the spot where the ball will land in the picture.
            float back = 0;
            foreach (Player p in match.Players)
                if (p.Team == 0) back = Math.Min(back, p.Position.Z);
            float fall = ball.TimeToFallTo(Ball.Radius), top = ball.Position.Y;
            if (match.Phase == Phase.Rally && !float.IsNaN(fall) && fall > 0)
            {
                Vector3 landing = ball.At(fall);
                if (Math.Abs(landing.X) < Court.HalfWidth + 1.5f) back = Math.Min(back, Math.Max(landing.Z, -Court.HalfLength - 0.5f));
                top = Math.Max(top, ball.At(fall * 0.5f).Y);
            }
            // Start backing up as soon as blue wins the point, because blue serves next.
            bool serving = match.Phase == Phase.Serving ? match.ServingTeam == 0 : match.Phase == Phase.PointOver && match.PointWinner == 0;
            float want = Math.Clamp(Math.Min(back - Behind, Nearest - (top - 6.2f)), Farthest, Nearest);
            if (serving) want = Farthest;
            // Back away quickly so nothing is missed, and come in gently.
            z += (want - z) * (1 - MathF.Exp(-(want < z ? 4f : 1.2f) * dt));
            Place();
        }

        void Place()
        {
            float close = (z - Farthest) / (Nearest - Farthest);
            Position = new Vector3(x, 6.2f - 0.9f * close, z);
            LookAt = new Vector3(x * 0.7f, 1.3f + 0.4f * close, -0.5f);
        }
    }
}
