using System;
using System.Numerics;

namespace Volleyball.Core
{
    public enum CameraAngle { Behind, Side }

    /// <summary>
    /// Where the camera stands. From behind, it's at the blue side's back and moves in close during a rally, then drops back
    /// for a serve, a deep ball, or a ball high above the net. From the side, blue is on the left and red is on the right,
    /// both the same size, so neither team sees the court better.
    /// </summary>
    public class MatchCamera
    {
        public const float FieldOfView = 42;
        const float Nearest = -13.2f, Farthest = -17.8f, Behind = 8.4f;
        const float SideNearest = 13f, SideFarthest = 19.5f, SideHeight = 4.3f;

        public Vector3 Position { get; private set; }
        public Vector3 LookAt { get; private set; }

        CameraAngle angle;
        float x, z = Farthest;
        float sideX = SideFarthest, sideZ;
        float up;           // looks up a little after a ball that goes very high

        public MatchCamera() => Place();

        public CameraAngle Angle
        {
            get => angle;
            set
            {
                angle = value;
                Place();
            }
        }

        /// <summary>The view each kind of match starts with. Two people facing each other get the fair one.</summary>
        public static CameraAngle UsualFor(GameMode mode) => mode == GameMode.Versus ? CameraAngle.Side : CameraAngle.Behind;

        /// <summary>Turns a stick direction on the screen into a direction on the court.</summary>
        public Vector2 ToCourt(Vector2 stick) => angle == CameraAngle.Side ? new Vector2(-stick.Y, stick.X) : stick;

        /// <summary>Follows the play. Both views keep up all the time, so switching never starts from an old spot.</summary>
        public void Update(Match match, float dt)
        {
            FollowFromSide(match, dt);
            FollowFromBehind(match, dt);
            float high = match.Phase == Phase.Rally ? Math.Clamp(match.Ball.Position.Y - 6.5f, 0, 6) * 0.35f : 0;
            up += (high - up) * (1 - MathF.Exp(-3 * dt));
            Place();
        }

        void FollowFromSide(Match match, float dt)
        {
            // Far enough away for all four players and the ball to fit, with some room around them.
            float left = 0, right = 0;
            void Include(float at)
            {
                left = Math.Min(left, at);
                right = Math.Max(right, at);
            }
            foreach (Player p in match.Players) Include(p.Position.Z);
            Ball ball = match.Ball;
            float fall = ball.TimeToFallTo(Ball.Radius), top = ball.Position.Y;
            if (match.Phase == Phase.Rally && !float.IsNaN(fall) && fall > 0)
            {
                Include(Math.Clamp(ball.At(fall).Z, -Court.HalfLength - 0.5f, Court.HalfLength + 0.5f));
                top = Math.Max(top, ball.At(fall * 0.5f).Y);
            }
            float middle = Math.Clamp((left + right) / 2, -2, 2) * 0.6f;
            sideZ += (middle - sideZ) * (1 - MathF.Exp(-2 * dt));

            float want = SideNearest;
            foreach (Player p in match.Players) want = Math.Max(want, p.Position.X + (Math.Abs(p.Position.Z - sideZ) + 1.1f) * 1.5f);
            want = Math.Max(want, 2 + (Math.Max(right - sideZ, sideZ - left) + 0.5f) * 1.5f);
            want = Math.Max(want, SideNearest + (top - 6) * 2.2f);
            want = Math.Min(want, SideFarthest);
            sideX += (want - sideX) * (1 - MathF.Exp(-(want > sideX ? 4f : 0.9f) * dt));
        }

        void FollowFromBehind(Match match, float dt)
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
            if (serving) want = Farthest - (match.Phase == Phase.Serving && match.Server.Serve == ServeKind.Jump ? 0.9f : 0);
            // Back away quickly so nothing is missed, and come in gently.
            z += (want - z) * (1 - MathF.Exp(-(want < z ? 4f : 1.2f) * dt));
        }

        void Place()
        {
            if (angle == CameraAngle.Side)
            {
                Position = new Vector3(sideX, SideHeight + (sideX - SideNearest) * 0.15f, sideZ);
                LookAt = new Vector3(0, 2.3f + up, sideZ);
                return;
            }
            float close = (z - Farthest) / (Nearest - Farthest);
            Position = new Vector3(x, 6.2f - 0.9f * close, z);
            LookAt = new Vector3(x * 0.7f, 1.3f + 0.4f * close + up, -0.5f);
        }
    }
}
