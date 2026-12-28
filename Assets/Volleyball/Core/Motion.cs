using System;
using System.Numerics;

namespace Volleyball.Core
{
    /// <summary>
    /// How an arm is held. Directions are for the right arm and are mirrored for the left: X is away from the body.
    /// </summary>
    struct Hold
    {
        public Vector3 Elbow;       // which way the elbow points
        public Vector3 Palm;        // which way the palm faces
        public float Wrist, Curl;   // how far the wrist bends and the fingers close

        public Hold(Vector3 elbow, Vector3 palm, float wrist, float curl)
        {
            Elbow = elbow;
            Palm = palm;
            Wrist = wrist;
            Curl = curl;
        }

        public static Hold operator +(Hold a, Hold b) => new Hold(a.Elbow + b.Elbow, a.Palm + b.Palm, a.Wrist + b.Wrist, a.Curl + b.Curl);
        public static Hold operator -(Hold a, Hold b) => a + b * -1;
        public static Hold operator *(Hold a, float f) => new Hold(a.Elbow * f, a.Palm * f, a.Wrist * f, a.Curl * f);
        public static Hold Mix(Hold a, Hold b, float t) => a + (b - a) * t;
    }

    /// <summary>Where the hips, chest, hands and feet are at one moment, for a 1.92 m player. Everything else follows from these.</summary>
    struct Shape
    {
        public Vector3 Pelvis, Neck, Left, Right, FootL, FootR;
        public Hold HoldL, HoldR;
        public float Twist, ToeL, ToeR;

        public static Shape operator +(Shape a, Shape b) => new Shape
        {
            Pelvis = a.Pelvis + b.Pelvis, Neck = a.Neck + b.Neck, Left = a.Left + b.Left, Right = a.Right + b.Right,
            FootL = a.FootL + b.FootL, FootR = a.FootR + b.FootR, HoldL = a.HoldL + b.HoldL, HoldR = a.HoldR + b.HoldR,
            Twist = a.Twist + b.Twist, ToeL = a.ToeL + b.ToeL, ToeR = a.ToeR + b.ToeR
        };
        public static Shape operator -(Shape a, Shape b) => a + b * -1;
        public static Shape operator *(Shape a, float f) => new Shape
        {
            Pelvis = a.Pelvis * f, Neck = a.Neck * f, Left = a.Left * f, Right = a.Right * f,
            FootL = a.FootL * f, FootR = a.FootR * f, HoldL = a.HoldL * f, HoldR = a.HoldR * f,
            Twist = a.Twist * f, ToeL = a.ToeL * f, ToeR = a.ToeR * f
        };
        public static Shape Mix(Shape a, Shape b, float t) => a + (b - a) * t;
    }

    /// <summary>
    /// A movement drawn as a few key moments. The body flows through all of them on one smooth curve, without stopping at any.
    /// </summary>
    class Motion
    {
        readonly (float time, Shape shape)[] keys;
        readonly Shape[] slopes;

        public Motion(params (float time, Shape shape)[] keys)
        {
            this.keys = keys;
            slopes = new Shape[keys.Length];
            for (int i = 1; i < keys.Length - 1; i++)
                slopes[i] = (keys[i + 1].shape - keys[i - 1].shape) * (1 / (keys[i + 1].time - keys[i - 1].time));
        }

        public Shape At(float time)
        {
            if (time <= keys[0].time) return keys[0].shape;
            int i = 1;
            while (i < keys.Length && keys[i].time < time) i++;
            if (i == keys.Length) return keys[i - 1].shape;
            float length = keys[i].time - keys[i - 1].time, t = (time - keys[i - 1].time) / length;
            float t2 = t * t, t3 = t2 * t;
            return keys[i - 1].shape * (2 * t3 - 3 * t2 + 1) + keys[i].shape * (3 * t2 - 2 * t3)
                + slopes[i - 1] * ((t3 - 2 * t2 + t) * length) + slopes[i] * ((t3 - t2) * length);
        }
    }

    /// <summary>The swings: hitting a set ball and serving.</summary>
    static class Swings
    {
        // How the arms are held at each stage. The left arm points at the ball, then tucks in and pulls the shoulder round.
        static readonly Hold Loose = new Hold(new Vector3(0.4f, -0.5f, -0.9f), new Vector3(-0.9f, 0, -0.2f), 0, 0.45f);
        static readonly Hold Back = new Hold(new Vector3(0.6f, 0.2f, -0.6f), new Vector3(-0.8f, 0.2f, -0.3f), 0, 0.3f);
        static readonly Hold Scoop = new Hold(new Vector3(0.6f, -0.3f, -0.8f), new Vector3(-0.8f, 0.3f, 0.3f), 0, 0.25f);
        static readonly Hold Point = new Hold(new Vector3(0.7f, -0.5f, 0.1f), new Vector3(0, -0.2f, 1), 0, 0.25f);
        static readonly Hold Tuck = new Hold(new Vector3(0.5f, -0.4f, -1), new Vector3(-1, 0, 0), 0, 0.6f);
        static readonly Hold Cocked = new Hold(new Vector3(1, 0.15f, -0.45f), new Vector3(0, 0.1f, 1), -0.35f, 0.2f);
        static readonly Hold Whip = new Hold(new Vector3(0.9f, 0.45f, 0.25f), new Vector3(0, 0.3f, 1), -0.5f, 0.15f);
        static readonly Hold Contact = new Hold(new Vector3(0.8f, 0, 0.1f), new Vector3(0, -0.2f, 1), 0.05f, 0.1f);
        static readonly Hold Snap = new Hold(new Vector3(0.8f, -0.1f, 0.1f), new Vector3(-0.1f, -0.7f, 0.5f), 0.6f, 0.15f);
        static readonly Hold Through = new Hold(new Vector3(0.8f, -0.3f, 0), new Vector3(-0.4f, -0.5f, -0.5f), 0.35f, 0.3f);
        static readonly Hold Lift = new Hold(new Vector3(0.6f, -0.7f, 0.1f), new Vector3(-0.2f, 1, 0.2f), -0.3f, 0.3f);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static Shape Body(Vector3 pelvis, Vector3 neck, float twist, Vector3 left, Hold holdL, Vector3 right, Hold holdR,
            Vector3 footL, Vector3 footR, float toeL, float toeR) => new Shape
        {
            Pelvis = pelvis, Neck = neck, Twist = twist, Left = left, HoldL = holdL, Right = right, HoldR = holdR,
            FootL = footL, FootR = footR, ToeL = toeL, ToeR = toeR
        };

        /// <summary>
        /// Hitting. The clock counts in jumps: -1 is leaving the sand, 0 is touching the ball and 1 is landing.
        /// Before -1.4 the legs run by themselves.
        /// </summary>
        public static readonly Motion Hit = new Motion(
            (-2.6f, Body(V(0, 0.88f, -0.03f), V(0, 1.42f, 0.16f), 0, V(-0.27f, 1.08f, 0.28f), Loose, V(0.27f, 1.08f, 0.28f), Loose, V(-0.2f, 0, 0), V(0.2f, 0, 0), 0, 0)),
            (-2.0f, Body(V(0, 0.84f, -0.05f), V(0, 1.36f, 0.2f), 0, V(-0.29f, 0.94f, 0), Loose, V(0.29f, 0.94f, 0), Loose, V(-0.2f, 0, 0), V(0.2f, 0, 0), 0, 0)),
            (-1.45f, Body(V(0, 0.75f, -0.1f), V(0, 1.22f, 0.2f), 0.1f, V(-0.33f, 1.0f, -0.5f), Back, V(0.33f, 1.0f, -0.5f), Back, V(-0.17f, 0, 0.16f), V(0.19f, 0, -0.06f), 0, 0)),
            (-1.18f, Body(V(0, 0.8f, -0.05f), V(0, 1.31f, 0.13f), 0.14f, V(-0.31f, 0.74f, 0.02f), Scoop, V(0.33f, 0.74f, -0.04f), Scoop, V(-0.16f, 0, 0.12f), V(0.18f, 0, -0.08f), 0.15f, 0.2f)),
            (-1.0f, Body(V(0, 0.97f, 0), V(0, 1.52f, 0.03f), 0.2f, V(-0.25f, 1.42f, 0.52f), Scoop, V(0.32f, 1.3f, 0.44f), Scoop, V(-0.15f, -0.05f, 0.0f), V(0.17f, -0.05f, -0.1f), 0.7f, 0.7f)),
            (-0.72f, Body(V(0, 0.99f, 0.05f), V(0, 1.55f, -0.02f), 0.45f, V(-0.18f, 1.98f, 0.42f), Point, V(0.42f, 1.62f, 0.16f), Cocked, V(-0.15f, 0.03f, -0.18f), V(0.16f, 0.06f, -0.24f), 0.8f, 0.8f)),
            (-0.4f, Body(V(0, 0.98f, 0.1f), V(0, 1.53f, -0.1f), 0.72f, V(-0.18f, 2.08f, 0.36f), Point, V(0.46f, 1.74f, -0.18f), Cocked, V(-0.15f, 0.2f, -0.32f), V(0.16f, 0.26f, -0.4f), 1.0f, 1.0f)),
            (-0.2f, Body(V(0, 0.97f, 0.07f), V(0, 1.53f, -0.07f), 0.46f, V(-0.25f, 1.82f, 0.38f), Point, V(0.38f, 1.64f, -0.28f), Whip, V(-0.15f, 0.18f, -0.26f), V(0.16f, 0.22f, -0.32f), 0.95f, 0.95f)),
            (-0.1f, Body(V(0, 0.96f, 0.02f), V(0, 1.52f, 0.01f), 0.14f, V(-0.29f, 1.55f, 0.34f), Tuck, V(0.29f, 2.06f, -0.08f), Whip, V(-0.15f, 0.14f, -0.12f), V(0.16f, 0.16f, -0.18f), 0.85f, 0.85f)),
            (0, Body(V(0, 0.95f, -0.03f), V(0, 1.5f, 0.08f), -0.14f, V(-0.29f, 1.32f, 0.27f), Tuck, V(0.17f, 2.36f, 0.32f), Contact, V(-0.15f, 0.0f, 0), V(0.16f, 0.02f, -0.08f), 0.75f, 0.75f)),
            (0.16f, Body(V(0, 0.94f, -0.07f), V(0, 1.46f, 0.15f), -0.38f, V(-0.29f, 1.16f, 0.18f), Tuck, V(0.1f, 1.96f, 0.6f), Snap, V(-0.15f, -0.05f, 0.06f), V(0.16f, -0.06f, 0), 0.65f, 0.65f)),
            (0.42f, Body(V(0, 0.93f, -0.09f), V(0, 1.43f, 0.19f), -0.52f, V(-0.33f, 1.1f, 0.04f), Tuck, V(-0.08f, 1.3f, 0.52f), Through, V(-0.17f, -0.08f, 0.06f), V(0.18f, -0.09f, 0.02f), 0.5f, 0.5f)),
            (0.75f, Body(V(0, 0.92f, -0.08f), V(0, 1.42f, 0.17f), -0.42f, V(-0.36f, 1.08f, 0), Tuck, V(-0.16f, 0.98f, 0.34f), Through, V(-0.2f, -0.06f, 0.04f), V(0.21f, -0.07f, 0), 0.35f, 0.35f)),
            (1.1f, Body(V(0, 0.9f, -0.06f), V(0, 1.42f, 0.14f), -0.15f, V(-0.3f, 1.04f, 0.22f), Loose, V(0.06f, 0.98f, 0.38f), Loose, V(-0.22f, 0, 0.03f), V(0.22f, 0, -0.03f), 0, 0)));

        static readonly Vector3 Front = new Vector3(-0.15f, 0, 0.24f), Rear = new Vector3(0.2f, 0, -0.2f);

        /// <summary>The toss. Seconds since the button went down. The left hand goes with the ball until it lets go of it.</summary>
        public static readonly Motion Toss = new Motion(
            (0, Body(V(0, 0.95f, -0.02f), V(0, 1.52f, 0.04f), 0.1f, V(-0.09f, 1.0f, 0.42f), Lift, V(0.1f, 1.2f, 0.42f), Loose, V(-0.15f, 0, 0.12f), Rear, 0, 0)),
            (0.13f, Body(V(0, 0.91f, -0.05f), V(0, 1.46f, 0.07f), 0.18f, V(-0.09f, 0.96f, 0.42f), Lift, V(0.27f, 1.0f, 0.3f), Loose, V(-0.15f, 0.05f, 0.18f), Rear, 0.1f, 0)),
            (0.32f, Body(V(0, 0.94f, 0), V(0, 1.52f, 0), 0.38f, V(-0.09f, 1.68f, 0.43f), Lift, V(0.43f, 1.22f, 0.02f), Loose, Front, Rear, 0, 0.1f)),
            (0.52f, Body(V(0, 0.95f, 0.03f), V(0, 1.54f, -0.04f), 0.52f, V(-0.12f, 2.0f, 0.39f), Point, V(0.44f, 1.5f, -0.1f), Cocked, Front, Rear, 0, 0.15f)),
            (0.8f, Body(V(0, 0.96f, 0.07f), V(0, 1.53f, -0.1f), 0.74f, V(-0.15f, 2.07f, 0.35f), Point, V(0.46f, 1.75f, -0.22f), Cocked, Front, Rear, 0, 0.25f)),
            (1.1f, Body(V(0, 0.95f, 0.08f), V(0, 1.52f, -0.11f), 0.78f, V(-0.16f, 2.05f, 0.35f), Point, V(0.46f, 1.75f, -0.25f), Cocked, Front, Rear, 0, 0.3f)));

        /// <summary>The serving swing. The clock is in seconds, and 0 is touching the ball.</summary>
        public static readonly Motion Serve = new Motion(
            (-Match.ServeSwingSeconds, Toss.At(0.8f)),
            (-0.075f, Body(V(0, 0.97f, 0.07f), V(0, 1.54f, -0.03f), 0.38f, V(-0.22f, 1.86f, 0.38f), Point, V(0.37f, 1.64f, -0.26f), Whip, Front, Rear, 0, 0.45f)),
            (-0.032f, Body(V(0, 0.99f, 0.09f), V(0, 1.55f, 0.05f), 0.1f, V(-0.27f, 1.6f, 0.35f), Tuck, V(0.29f, 2.02f, -0.1f), Whip, Front, Rear, 0, 0.6f)),
            (0, Body(V(0, 1.0f, 0.11f), V(0, 1.55f, 0.12f), -0.14f, V(-0.29f, 1.38f, 0.28f), Tuck, V(0.17f, 2.4f, 0.28f), Contact, Front, Rear + V(0, 0.02f, 0.02f), 0.1f, 0.75f)),
            (0.06f, Body(V(0, 0.98f, 0.13f), V(0, 1.51f, 0.22f), -0.36f, V(-0.3f, 1.2f, 0.2f), Tuck, V(0.1f, 2.04f, 0.62f), Snap, Front, V(0.19f, 0.06f, -0.12f), 0.05f, 0.7f)),
            (0.16f, Body(V(0, 0.94f, 0.12f), V(0, 1.46f, 0.27f), -0.5f, V(-0.33f, 1.12f, 0.06f), Tuck, V(-0.07f, 1.34f, 0.6f), Through, Front, V(0.18f, 0.11f, 0.1f), 0, 0.4f)),
            (0.32f, Body(V(0, 0.9f, 0.06f), V(0, 1.43f, 0.22f), -0.3f, V(-0.32f, 1.08f, 0.12f), Tuck, V(-0.1f, 1.0f, 0.42f), Through, V(-0.18f, 0, 0.12f), V(0.19f, 0, 0.22f), 0, 0)));

        // A skyball is hit from below: the arm swings like a pendulum with a loose fist, and the whole body goes up after the ball.
        static readonly Hold Hang = new Hold(new Vector3(0.5f, 0.1f, -1), new Vector3(-0.3f, 0.2f, 1), 0, 1.0f);
        static readonly Hold Pendulum = new Hold(new Vector3(0.6f, -0.2f, -1), new Vector3(-0.2f, 0.6f, 1), -0.1f, 1.1f);
        static readonly Hold Skyward = new Hold(new Vector3(0.8f, -0.4f, 0.1f), new Vector3(-0.4f, 0.1f, -1), 0, 0.8f);

        /// <summary>The low toss of a skyball. Seconds since the button went down.</summary>
        public static readonly Motion LowToss = new Motion(
            (0, Body(V(0, 0.93f, -0.02f), V(0, 1.46f, 0.12f), 0.1f, V(-0.09f, 0.82f, 0.43f), Lift, V(0.27f, 0.9f, 0.16f), Hang, V(-0.15f, 0, 0.16f), Rear, 0, 0)),
            (0.2f, Body(V(0, 0.9f, -0.04f), V(0, 1.4f, 0.15f), 0.25f, V(-0.09f, 0.78f, 0.43f), Lift, V(0.33f, 0.78f, -0.1f), Hang, Front, Rear, 0, 0)),
            (0.45f, Body(V(0, 0.87f, -0.06f), V(0, 1.36f, 0.16f), 0.48f, V(-0.09f, 0.93f, 0.43f), Lift, V(0.36f, 0.86f, -0.46f), Hang, Front, Rear, 0, 0.05f)),
            (0.72f, Body(V(0, 0.83f, -0.05f), V(0, 1.31f, 0.18f), 0.58f, V(-0.2f, 1.02f, 0.44f), Lift, V(0.36f, 0.95f, -0.56f), Hang, Front, Rear, 0, 0.1f)),
            (1.0f, Body(V(0, 0.82f, -0.04f), V(0, 1.3f, 0.18f), 0.6f, V(-0.22f, 1.02f, 0.42f), Lift, V(0.36f, 0.96f, -0.57f), Hang, Front, Rear, 0, 0.1f)));

        /// <summary>The swing of a skyball. The clock is in seconds, and 0 is touching the ball.</summary>
        public static readonly Motion Under = new Motion(
            (-Match.ServeSwingSeconds, LowToss.At(0.72f)),
            (-0.07f, Body(V(0, 0.83f, 0), V(0, 1.31f, 0.2f), 0.25f, V(-0.3f, 1.02f, 0.34f), Loose, V(0.3f, 0.64f, -0.16f), Pendulum, Front, Rear, 0, 0.3f)),
            (0, Body(V(0, 0.88f, 0.05f), V(0, 1.38f, 0.18f), 0, V(-0.34f, 1.02f, 0.22f), Loose, V(0.13f, 0.87f, 0.36f), Pendulum, Front, Rear, 0, 0.5f)),
            (0.09f, Body(V(0, 0.96f, 0.1f), V(0, 1.51f, 0.12f), -0.2f, V(-0.36f, 1.05f, 0.1f), Loose, V(0.08f, 1.6f, 0.56f), Pendulum, Front, Rear + V(0, 0.02f, 0.02f), 0.2f, 0.7f)),
            (0.2f, Body(V(0, 1.0f, 0.12f), V(0, 1.58f, 0.05f), -0.3f, V(-0.38f, 1.06f, 0.02f), Loose, V(0.1f, 2.16f, 0.34f), Skyward, Front, V(0.19f, 0.04f, -0.12f), 0.35f, 0.75f)),
            (0.42f, Body(V(0, 1.0f, 0.12f), V(0, 1.58f, 0.02f), -0.28f, V(-0.36f, 1.04f, 0.04f), Loose, V(0.14f, 2.2f, 0.2f), Skyward, Front, V(0.19f, 0.03f, -0.1f), 0.3f, 0.7f)),
            (0.75f, Body(V(0, 0.92f, 0.03f), V(0, 1.46f, 0.12f), -0.05f, V(-0.3f, 1.04f, 0.22f), Loose, V(0.26f, 1.1f, 0.36f), Loose, V(-0.18f, 0, 0.12f), V(0.19f, 0, 0.02f), 0, 0)));
    }

    /// <summary>
    /// Bumping and setting. The clock is in seconds, and 0 is the moment the ball arrives. They're drawn for a ball that comes
    /// to the usual place, and the skeleton shifts them to where the ball really is.
    /// </summary>
    static class Receives
    {
        // Arms apart and relaxed, then joined with the soft side of the forearms up and the thumbs pointing down.
        static readonly Hold Easy = new Hold(new Vector3(0.38f, -0.9f, -0.5f), new Vector3(-0.8f, 0.45f, 0), -0.1f, 0.4f);
        static readonly Hold Open = new Hold(new Vector3(0.35f, -1, -0.2f), new Vector3(-0.7f, 0.7f, 0.1f), -0.1f, 0.35f);
        // The left hand makes a loose fist and the right one wraps around it from below.
        static readonly Hold Joined = new Hold(new Vector3(0.3f, -1, 0), new Vector3(-0.75f, 0.7f, 0), -0.3f, 1.25f);
        static readonly Hold Wrapped = new Hold(new Vector3(0.3f, -1, 0), new Vector3(-0.65f, 0.8f, 0), -0.3f, 0.95f);
        // Hands shaped like the ball before it gets there, bent back as it sinks in, then opened out by the push.
        static readonly Hold Rise = new Hold(new Vector3(0.7f, -0.75f, 0.2f), new Vector3(-0.7f, 0.2f, 0.4f), -0.2f, 0.4f);
        static readonly Hold Basket = new Hold(new Vector3(0.85f, -0.6f, 0.35f), new Vector3(-0.6f, 0.45f, 0.6f), -0.55f, 0.42f);
        static readonly Hold Deep = new Hold(new Vector3(0.9f, -0.6f, 0.35f), new Vector3(-0.6f, 0.45f, 0.6f), -0.75f, 0.45f);
        static readonly Hold Push = new Hold(new Vector3(0.8f, -0.4f, 0.3f), new Vector3(-0.35f, 0.25f, 0.9f), 0.1f, 0.2f);
        static readonly Hold Finish = new Hold(new Vector3(0.8f, -0.3f, 0.25f), new Vector3(-0.1f, -0.15f, 1), 0.4f, 0.16f);

        /// <summary>Where the ball is when each one is touched, and how long the arms stay out afterwards.</summary>
        public static readonly Vector3 BumpSpot = new Vector3(0, 0.9f, 0.64f), SetSpot = new Vector3(0, 2.0f, 0.2f);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static Shape Body(Vector3 pelvis, Vector3 neck, float apart, float high, float far, Hold hold, float wide, float step, float toes, Hold? other = null) => new Shape
        {
            Pelvis = pelvis, Neck = neck, Left = V(-apart, high, far), Right = V(apart, high, far), HoldL = hold, HoldR = other ?? hold,
            FootL = V(-wide, 0, -step), FootR = V(wide, 0, step), ToeL = toes, ToeR = toes * 0.4f
        };

        static readonly Shape Ready = Body(V(0, 0.87f, -0.06f), V(0, 1.4f, 0.15f), 0.21f, 1.02f, 0.43f, Easy, 0.24f, 0.02f, 0);

        public static readonly Motion Bump = new Motion(
            (-0.7f, Ready),
            (-0.45f, Body(V(0, 0.83f, -0.09f), V(0, 1.35f, 0.17f), 0.2f, 0.9f, 0.5f, Open, 0.28f, 0.05f, 0)),
            (-0.26f, Body(V(0, 0.77f, -0.13f), V(0, 1.28f, 0.19f), 0.05f, 0.64f, 0.64f, Joined, 0.31f, 0.09f, 0, Wrapped)),
            (-0.1f, Body(V(0, 0.72f, -0.15f), V(0, 1.22f, 0.2f), 0.02f, 0.54f, 0.69f, Joined, 0.31f, 0.1f, 0, Wrapped)),
            (0, Body(V(0, 0.76f, -0.11f), V(0, 1.27f, 0.2f), 0.02f, 0.68f, 0.76f, Joined, 0.31f, 0.1f, 0.05f, Wrapped)),
            (0.12f, Body(V(0, 0.87f, -0.02f), V(0, 1.41f, 0.2f), 0.02f, 0.97f, 0.82f, Joined, 0.3f, 0.1f, 0.3f, Wrapped)),
            (0.26f, Body(V(0, 0.92f, 0.03f), V(0, 1.47f, 0.18f), 0.02f, 1.1f, 0.79f, Joined, 0.29f, 0.1f, 0.42f, Wrapped)),
            (0.4f, Body(V(0, 0.92f, 0.02f), V(0, 1.47f, 0.16f), 0.05f, 1.08f, 0.72f, Joined, 0.28f, 0.09f, 0.3f, Wrapped)),
            (0.56f, Body(V(0, 0.89f, -0.03f), V(0, 1.43f, 0.15f), 0.17f, 1.05f, 0.54f, Open, 0.26f, 0.05f, 0.1f)),
            (0.72f, Ready));

        public static readonly Motion Set = new Motion(
            (-0.7f, Ready),
            (-0.45f, Body(V(0, 0.87f, -0.04f), V(0, 1.43f, 0.08f), 0.21f, 1.38f, 0.4f, Rise, 0.2f, 0.06f, 0)),
            (-0.24f, Body(V(0, 0.86f, -0.02f), V(0, 1.45f, 0.02f), 0.16f, 1.82f, 0.3f, Basket, 0.17f, 0.12f, 0)),
            (-0.07f, Body(V(0, 0.84f, -0.02f), V(0, 1.43f, 0), 0.125f, 1.95f, 0.2f, Basket, 0.17f, 0.13f, 0)),
            (0, Body(V(0, 0.83f, -0.01f), V(0, 1.42f, 0), 0.115f, 1.96f, 0.15f, Basket, 0.17f, 0.13f, 0)),
            (0.055f, Body(V(0, 0.85f, 0), V(0, 1.44f, 0.01f), 0.115f, 1.9f, 0.14f, Deep, 0.17f, 0.13f, 0.05f)),
            (0.11f, Body(V(0, 0.91f, 0.03f), V(0, 1.5f, 0.03f), 0.12f, 2.0f, 0.18f, Push, 0.17f, 0.13f, 0.25f)),
            (0.2f, Body(V(0, 0.98f, 0.07f), V(0, 1.57f, 0.07f), 0.15f, 2.24f, 0.3f, Finish, 0.17f, 0.13f, 0.6f)),
            (0.42f, Body(V(0, 0.98f, 0.08f), V(0, 1.57f, 0.08f), 0.17f, 2.22f, 0.34f, Finish, 0.17f, 0.13f, 0.6f)),
            (0.6f, Body(V(0, 0.93f, 0.01f), V(0, 1.49f, 0.1f), 0.22f, 1.55f, 0.42f, Rise, 0.2f, 0.07f, 0.15f)),
            (0.74f, Ready));
    }
}
