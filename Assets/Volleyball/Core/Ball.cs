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
        public Vector3 Velocity;

        public void Step(float dt)
        {
            Position += Velocity * dt;
            Position.Y -= 0.5f * Gravity * dt * dt;
            Velocity.Y -= Gravity * dt;
        }

        public Vector3 At(float t) =>
            Position + Velocity * t - new Vector3(0, 0.5f * Gravity * t * t, 0);

        public float ApexHeight =>
            Velocity.Y > 0 ? Position.Y + Velocity.Y * Velocity.Y / (2 * Gravity) : Position.Y;

        /// <summary>
        /// Seconds until the ball falls through this height. Negative if it already has.
        /// NaN if this arc never reaches the height.
        /// </summary>
        public float TimeToFallTo(float height)
        {
            float d = Velocity.Y * Velocity.Y + 2 * Gravity * (Position.Y - height);
            return d < 0 ? float.NaN : (Velocity.Y + MathF.Sqrt(d)) / Gravity;
        }

        /// <summary>Velocity that carries the ball from one point to another in the given time.</summary>
        public static Vector3 LaunchInTime(Vector3 from, Vector3 to, float time)
        {
            Vector3 v = (to - from) / time;
            v.Y += 0.5f * Gravity * time;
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
        public static Vector3 LaunchOverNet(Vector3 from, Vector3 to, float speed, float clearance)
        {
            float time = Math.Max(0.15f, Vector3.Distance(from, to) / speed);
            Vector3 v = LaunchInTime(from, to, time);
            for (int i = 0; i < 300 && Math.Abs(v.Z) > 0.01f; i++)
            {
                float tNet = -from.Z / v.Z;
                float y = from.Y + v.Y * tNet - 0.5f * Gravity * tNet * tNet;
                if (tNet <= 0 || y >= Court.NetTop + Radius + clearance) break;
                time += 0.01f;
                v = LaunchInTime(from, to, time);
            }
            return v;
        }
    }
}
