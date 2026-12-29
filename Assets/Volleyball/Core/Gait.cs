using System;
using System.Numerics;

namespace Volleyball.Core
{
    /// <summary>What makes one player's walk and run their own. 1 is usual for most of these.</summary>
    public class MoveStyle
    {
        /// <summary>How quick the steps are, how high the body bounces, how high the knees come up.</summary>
        public float Quickness = 1, Bounce = 1, KneeLift = 1;
        /// <summary>How far the arms swing, how much the hips turn and drop, and how much the shoulders turn against them.</summary>
        public float ArmSwing = 1, Hips = 1, Shoulders = 1;
        /// <summary>How far the feet and the arms are from the middle.</summary>
        public float Width = 1, ArmWidth = 1;
        /// <summary>How far they lean into a run and how far the feet point out, in radians.</summary>
        public float Lean = 1, ToeOut = 0.12f;

        /// <summary>
        /// Tall players take long, slow strides and small ones quick steps. Strong players run wider and lower with the arms
        /// further out. On top of that every name has a few habits of its own.
        /// </summary>
        public static MoveStyle Of(PlayerStats stats)
        {
            float tall = Math.Clamp((stats.HeightMeters - 1.9f) / 0.15f, -1.4f, 1.4f), strong = Math.Clamp(stats.Build, -1, 1), woman = stats.Woman ? 1 : 0;
            uint seed = 2166136261;
            foreach (char c in stats.Name ?? "") seed = (seed ^ c) * 16777619;
            // From -1 to 1, always the same for the same name.
            float Habit()
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                return seed % 2001 / 1000f - 1;
            }
            for (int i = 0; i < 4; i++) Habit();
            return new MoveStyle
            {
                Quickness = 1 - 0.07f * tall - 0.02f * strong + 0.03f * Habit(),
                Bounce = 1 - 0.12f * tall - 0.25f * strong + 0.2f * Habit(),
                KneeLift = 1 - 0.08f * tall - 0.1f * strong + 0.14f * Habit(),
                ArmSwing = 1 + 0.05f * tall - 0.1f * strong + 0.14f * Habit(),
                Hips = 1 + 0.45f * woman - 0.15f * strong + 0.15f * Habit(),
                Shoulders = 1 + 0.3f * strong - 0.2f * woman + 0.15f * Habit(),
                Width = 1 + 0.16f * strong - 0.12f * woman + 0.08f * Habit(),
                ArmWidth = 1 + 0.2f * strong - 0.05f * woman + 0.08f * Habit(),
                Lean = 1 - 0.1f * tall + 0.25f * Habit(),
                ToeOut = 0.13f + 0.05f * strong - 0.05f * woman + 0.06f * Habit()
            };
        }
    }

    /// <summary>
    /// The feet of a player who is standing, walking or running. A foot on the sand stays exactly where it is while the body
    /// moves over it, then swings to where the body is going to be. Works on the court, in metres.
    /// </summary>
    public class Gait
    {
        public class Foot
        {
            /// <summary>Where the foot is on the court when flat, how high the ankle is lifted, and which way it points.</summary>
            public Vector2 At;
            public float Height, Yaw;
            /// <summary>How far the heel is up, or the toes when it's below 0. In radians.</summary>
            public float Pitch;
            internal Vector2 From;
            internal float FromHeight, FromYaw, FromPitch;
            internal float Swing = -1;      // how far through a step, from 0 to 1, or -1 on the sand
            internal bool Quick;            // a small step on the spot
            public bool Planted => Swing < 0;
        }

        public readonly Foot Left = new Foot(), Right = new Foot();
        /// <summary>How far through the two steps: the left foot lands at 0 and the right one about half way.</summary>
        public float Phase { get; private set; }
        /// <summary>0 when standing and 1 when moving. Fades smoothly between them.</summary>
        public float Moving { get; private set; }
        /// <summary>0 for a walk and 1 for a full run.</summary>
        public float Running { get; private set; }
        /// <summary>Two steps a second is 1.</summary>
        public float Rate { get; private set; }
        /// <summary>The part of the time each foot is on the sand.</summary>
        public float Contact { get; private set; } = 0.6f;
        /// <summary>How much of a step on the sand is in front of the body. Runners land nearly under themselves.</summary>
        float Front => 0.5f - 0.07f * Natural - 0.14f * Running;
        /// <summary>How much of the step comes from recordings of real people: 1 going forwards, 0 sideways and backwards.</summary>
        public float Natural { get; private set; }
        bool going;

        /// <summary>Takes over the feet from another movement, from where they are now.</summary>
        public void Start(Vector2 left, float leftHeight, float leftPitch, Vector2 right, float rightHeight, float rightPitch, float yaw)
        {
            void Take(Foot foot, Vector2 at, float height, float pitch)
            {
                foot.At = foot.From = at;
                foot.Height = foot.FromHeight = height;
                foot.Pitch = foot.FromPitch = pitch;
                foot.Yaw = foot.FromYaw = yaw;
                foot.Swing = height > 0.1f ? 0 : -1;
                foot.Quick = true;
            }
            Take(Left, left, leftHeight, leftPitch);
            Take(Right, right, rightHeight, rightPitch);
            going = false;
        }

        /// <param name="homeL">Where the left foot would stand if the player stood still, on the court.</param>
        public void Step(Vector2 velocity, Vector2 facing, Vector2 homeL, Vector2 homeR, float yaw, float size, MoveStyle style, float dt)
        {
            if (dt <= 0) return;
            float speed = velocity.Length();
            Vector2 way = speed > 0.01f ? velocity / speed : facing;
            var side = new Vector2(facing.Y, -facing.X);
            float across = Math.Abs(Vector2.Dot(way, side)), ahead = Vector2.Dot(way, facing);
            bool wasGoing = going;
            going = speed > (going ? 0.25f : 0.4f);
            Moving += (Math.Clamp(speed / 1.2f, 0, 1) - Moving) * (1 - MathF.Exp(-12 * dt));
            float run = Math.Clamp((speed - 1.6f) / 2.2f, 0, 1);
            Running += (run * run * (3 - 2 * run) - Running) * (1 - MathF.Exp(-12 * dt));

            // Faster players step more often and also further. Sideways steps are short and quick, so the feet don't cross.
            float rate = (0.6f + 0.36f * MathF.Pow(speed, 0.68f)) * style.Quickness / MathF.Sqrt(size);
            rate = Math.Max(rate, across * across * speed / (0.85f * size));
            if (ahead < 0) rate *= 1 - 0.25f * ahead;
            Rate = Math.Min(rate, 2.9f);
            Natural += (Ease((ahead - 0.45f) / 0.4f) - Natural) * (1 - MathF.Exp(-12 * dt));
            Contact = 0.63f - 0.27f * Running - 0.05f * Math.Clamp((speed - 4) / 2, 0, 1);
            float half = 0.5f - 0.13f * across * across * Math.Min(1, speed);
            // The foot on the side the player is going to leads.
            float offset = Vector2.Dot(way, side) > 0 ? 1 - half : half;

            if (going)
            {
                if (!wasGoing) Phase = StartPhase(way, offset);
                // A foot that has been left far behind, like after a hard start, comes off the sand sooner.
                float reach = speed * Contact / Rate * (1 - Front) + 0.1f, behind = 0;
                if (Left.Planted) behind = Math.Max(behind, Vector2.Dot(homeL - Left.At, way) - reach);
                if (Right.Planted) behind = Math.Max(behind, Vector2.Dot(homeR - Right.At, way) - reach);
                Phase += dt * Rate * (1 + Math.Min(behind * 8, 2));
                Phase -= MathF.Floor(Phase);
            }
            Go(Left, Phase, homeL, false);
            Go(Right, Phase + 1 - offset, homeR, true);

            if (!going && Left.Planted && Right.Planted)
            {
                // Standing with a foot in the wrong place: move the worst one with a small step.
                float Off(Foot foot, Vector2 home) => Vector2.Distance(foot.At, home) + 0.25f * Math.Abs(MathF.IEEERemainder(foot.Yaw - yaw, 2 * MathF.PI));
                float left = Off(Left, homeL), right = Off(Right, homeR);
                if (Math.Max(left, right) > 0.1f * size) Lift(left > right ? Left : Right, true);
            }

            void Go(Foot foot, float phase, Vector2 home, bool right)
            {
                phase -= MathF.Floor(phase);
                float peak = (0.55f + 0.5f * Running) * Math.Max(0.35f, Math.Abs(ahead));
                float strike = 0.24f * Math.Max(0, ahead) * (1 - 0.7f * Running);
                bool stepping = going && !foot.Quick;
                if (going && foot.Planted && phase >= Contact)
                {
                    Lift(foot, false);
                    stepping = true;
                }
                if (foot.Planted)
                {
                    foot.Height *= MathF.Exp(-30 * dt);
                    // The heel comes up as the body gets ahead of the foot, however that came about.
                    float t = phase / Contact, want = 0;
                    if (going) want = Mix(peak * Ease((t - 0.45f) / 0.55f), Strides.Roll.At(t, Running));
                    foot.Pitch += (want - foot.Pitch) * (1 - MathF.Exp(-(going ? 40 : 14) * dt));
                    return;
                }
                float seconds = stepping ? (1 - Contact) / Rate : 0.24f;
                float u = stepping ? Math.Max((phase - Contact) / (1 - Contact), foot.Swing) : foot.Swing + dt / seconds;
                if (stepping && phase < Contact) u = 1;
                // A foot that joins in the middle of a step catches up quickly, but never jumps there.
                if (stepping) u = Math.Min(u, foot.Swing + dt / 0.13f);
                foot.Swing = Math.Min(u, 1);
                float left = (1 - foot.Swing) * seconds;
                Vector2 to = home + velocity * (left + (going ? Contact / Rate * Front : 0));
                float moved = Ease(foot.Swing), real = stepping ? Natural : 0;
                foot.At = Vector2.Lerp(foot.From, to, moved + (Strides.Along.At(foot.Swing, Running) - moved) * real);
                foot.Yaw = foot.FromYaw + MathF.IEEERemainder(yaw - foot.FromYaw, 2 * MathF.PI) * moved;

                float far = Math.Min(1, Vector2.Distance(foot.From, to) / 0.5f);
                float lift = size * (stepping ? (0.07f + 0.17f * Running * Math.Max(0.5f, ahead)) * style.KneeLift : 0.03f + 0.05f * far);
                // Highest early on, as the heel comes up behind.
                float arc = MathF.Sin(MathF.PI * MathF.Pow(foot.Swing, 0.8f));
                float higher = size * style.KneeLift * Strides.Lift.At(foot.Swing, Running);
                foot.Height = foot.FromHeight * (1 - moved) + lift * arc + (higher - lift * arc) * real;
                foot.Pitch = foot.FromPitch * (1 - Ease(foot.Swing / 0.7f)) + 0.35f * Running * arc * (1 - foot.Swing) - (stepping ? strike * Ease((foot.Swing - 0.55f) / 0.4f) : 0);
                if (real > 0)
                {
                    float tipped = Strides.Pitch.At(foot.Swing, Running) + (foot.FromPitch - Strides.Pitch.At(0, Running)) * (1 - Ease(foot.Swing / 0.5f));
                    foot.Pitch += (tipped - foot.Pitch) * real;
                }
                if (foot.Swing < 1) return;
                foot.Swing = -1;
                foot.Quick = false;
                foot.Height = 0;
            }
        }

        float Mix(float made, float recorded) => made + (recorded - made) * Natural;

        static void Lift(Foot foot, bool quick)
        {
            foot.From = foot.At;
            foot.FromHeight = foot.Height;
            foot.FromYaw = foot.Yaw;
            foot.FromPitch = foot.Pitch;
            foot.Swing = 0;
            foot.Quick = quick;
        }

        /// <summary>The first step is taken by whichever foot is further back.</summary>
        float StartPhase(Vector2 way, float offset)
        {
            bool left = Left.Planted == Right.Planted ? Vector2.Dot(Left.At - Right.At, way) < 0 : !Left.Planted;
            float lifting = Contact + 0.001f;
            float phase = left ? lifting : lifting + offset;
            Left.Quick = Right.Quick = false;
            return phase - MathF.Floor(phase);
        }

        static float Ease(float t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }
    }
}
