using System;
using System.Numerics;

namespace Volleyball.Core
{
    /// <summary>Beach court measurements in meters. The net is at z = 0; team 0 plays on negative z.</summary>
    public static class Court
    {
        public const float HalfWidth = 4f;
        public const float HalfLength = 8f;
        public const float NetTop = 2.43f;
        public const float NetBottom = 1.43f;
        public const float FreeZone = 4f;

        public static float Side(int team) => team == 0 ? -1f : 1f;
        public static int TeamAt(float z) => z < 0 ? 0 : 1;
        public static bool IsIn(Vector3 p) =>
            Math.Abs(p.X) <= HalfWidth + Ball.Radius && Math.Abs(p.Z) <= HalfLength + Ball.Radius;
    }

    /// <summary>The ball flies on an exact arc, so landing spots and timing can be predicted.</summary>
    public class Ball
    {
        public const float Radius = 0.105f;
        public const float Gravity = 9.81f;

        public Vector3 Position;
        Vector3 velocity;

        /// <summary>How the ball flies now. Every touch takes the spin off it.</summary>
        public Vector3 Velocity
        {
            get => velocity;
            set => (velocity, Pull) = (value, Gravity);
        }

        /// <summary>How hard the ball is pulled down. Topspin makes it dip, which adds to gravity.</summary>
        public float Pull { get; private set; } = Gravity;

        /// <summary>Sends the ball off with topspin, for a launch that was worked out with the same pull.</summary>
        public void Spin(Vector3 launch, float pull) => (velocity, Pull) = (launch, pull);

        public void Step(float dt)
        {
            Position += velocity * dt;
            Position.Y -= 0.5f * Pull * dt * dt;
            velocity.Y -= Pull * dt;
        }

        public Vector3 At(float t) =>
            Position + Velocity * t - new Vector3(0, 0.5f * Pull * t * t, 0);

        public float ApexHeight =>
            Velocity.Y > 0 ? Position.Y + Velocity.Y * Velocity.Y / (2 * Pull) : Position.Y;

        /// <summary>
        /// Seconds until the ball falls through this height. Negative if it already has.
        /// NaN if this arc never reaches the height.
        /// </summary>
        public float TimeToFallTo(float height)
        {
            float d = Velocity.Y * Velocity.Y + 2 * Pull * (Position.Y - height);
            return d < 0 ? float.NaN : (Velocity.Y + MathF.Sqrt(d)) / Pull;
        }

        /// <summary>Velocity that carries the ball from one point to another in the given time.</summary>
        public static Vector3 LaunchInTime(Vector3 from, Vector3 to, float time, float pull = Gravity)
        {
            Vector3 v = (to - from) / time;
            v.Y += 0.5f * pull * time;
            return v;
        }

        /// <summary>Velocity for an arc that peaks at the given height and comes down on the target.</summary>
        public static Vector3 LaunchWithApex(Vector3 from, Vector3 to, float apex)
        {
            apex = Math.Max(apex, Math.Max(from.Y, to.Y) + 0.2f);
            float time = MathF.Sqrt(2 * (apex - from.Y) / Gravity) + MathF.Sqrt(2 * (apex - to.Y) / Gravity);
            return LaunchInTime(from, to, time);
        }

        /// <summary>Fastest flight no quicker than <paramref name="speed"/> that still clears the net.</summary>
        public static Vector3 LaunchOverNet(Vector3 from, Vector3 to, float speed, float clearance, float pull = Gravity)
        {
            float time = Math.Max(0.15f, Vector3.Distance(from, to) / speed);
            Vector3 v = LaunchInTime(from, to, time, pull);
            for (int i = 0; i < 300 && Math.Abs(v.Z) > 0.01f; i++)
            {
                float tNet = -from.Z / v.Z;
                float y = from.Y + v.Y * tNet - 0.5f * pull * tNet * tNet;
                if (tNet <= 0 || y >= Court.NetTop + Radius + clearance) break;
                time += 0.01f;
                v = LaunchInTime(from, to, time, pull);
            }
            return v;
        }
    }
}
