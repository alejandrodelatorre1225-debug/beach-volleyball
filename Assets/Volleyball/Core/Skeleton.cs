using System;
using System.Numerics;

namespace Volleyball.Core
{
    /// <summary>How a player stands when nothing else is going on.</summary>
    public enum Mood { Playing, Relaxed, Happy, Sad }

    /// <summary>The bones of a player model, in the order the model files use.</summary>
    public enum Bone
    {
        Pelvis, Spine, Chest, Neck, Head,
        ClavicleL, UpperArmL, ForearmL, HandL, FingersL,
        ClavicleR, UpperArmR, ForearmR, HandR, FingersR,
        ThighL, ShinL, FootL, ThighR, ShinR, FootR,
        // Extra pieces of the arms: the top of the upper arm, the end of the forearm, the fingertips and the thumbs.
        ShoulderL, WristL, TipsL, ShoulderR, WristR, TipsR, ThumbL, ThumbR,
        // Fingers and Tips are the middle finger. The others bend at their own knuckles.
        IndexL, IndexTipL, RingL, RingTipL, PinkyL, PinkyTipL, IndexR, IndexTipR, RingR, RingTipR, PinkyR, PinkyTipR
    }

    /// <summary>
    /// Animates a player in code. Each pose says where the hips, chest, hands and feet should be, the body
    /// moves smoothly toward it, and the arms and legs bend to reach. Bone lengths come from the player's model.
    /// Local space is X right, Y up, Z forward. Poses are written for a 1.92 m player and scaled.
    /// </summary>
    public class Skeleton
    {
        public const int Count = 41;
        const float PoseHeight = 1.92f;

        /// <summary>World position of each bone's start.</summary>
        public readonly Vector3[] Positions = new Vector3[Count];
        /// <summary>World turn of each bone from the way it points in the model file.</summary>
        public readonly Quaternion[] Rotations = new Quaternion[Count];

        readonly Vector3[] rest;
        readonly float scale;
        readonly float ankle;

        // Where the body is now and how fast it's moving. It chases the pose without ever starting or stopping suddenly.
        Shape body = new Shape
        {
            Pelvis = new Vector3(0, 0.9f, 0), Neck = new Vector3(0, 1.46f, 0.1f),
            Left = new Vector3(-0.3f, 1f, 0.35f), Right = new Vector3(0.3f, 1f, 0.35f),
            FootL = new Vector3(-0.2f, 0, 0), FootR = new Vector3(0.2f, 0, 0),
            HoldL = new Hold(new Vector3(0.4f, -0.8f, -0.5f), new Vector3(-1, 0, 0), 0, 0.4f),
            HoldR = new Hold(new Vector3(0.4f, -0.8f, -0.5f), new Vector3(-1, 0, 0), 0, 0.4f)
        };
        Shape bodySpeed;
        Vector3 place;              // where the player is drawn
        float yaw, yawSpeed;
        bool faced;
        Vector2 look;               // head turn and tilt, radians
        float stride, clock;
        float hop;
        float rollL, rollR;         // how far each palm is turned around the forearm
        float grip;                 // how closely the body follows a swing
        Vector3 reach;              // how far the hitting hand moves from its usual path to meet the ball
        bool flying;                // whether the player was in the air a moment ago, and how fast they were falling
        float falling, landed = 1;
        Mood moodBefore;
        float moodTime;
        int moods;                  // how many times this player has celebrated or been let down

        public const int Celebrations = 9, Letdowns = 4;
        /// <summary>Which celebration comes first. Each one after it is different.</summary>
        public int FirstCelebration;
        /// <summary>Stops the breathing and swaying.</summary>
        public bool Still;

        public Vector2 Facing => new Vector2(MathF.Sin(yaw), MathF.Cos(yaw));
        public Vector3 this[Bone bone] => Positions[(int)bone];

        /// <param name="rest">Where each bone starts in the model file, in metres. Leave out for a plain body.</param>
        public Skeleton(float height = PoseHeight, Vector3[] rest = null)
        {
            scale = height / PoseHeight;
            this.rest = rest ?? PlainBody(scale);
            ankle = Rest(Bone.FootL).Y;
        }

        static Vector3[] PlainBody(float scale)
        {
            var bones = new Vector3[Count];
            void Put(Bone bone, float x, float y, float z) => bones[(int)bone] = new Vector3(x, y, z) * scale;
            Put(Bone.Pelvis, 0, 0.99f, 0); Put(Bone.Spine, 0, 1.12f, 0); Put(Bone.Chest, 0, 1.28f, 0);
            Put(Bone.Neck, 0, 1.6f, -0.02f); Put(Bone.Head, 0, 1.7f, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                int arm = side < 0 ? 0 : Bone.ClavicleR - Bone.ClavicleL, leg = side < 0 ? 0 : Bone.ThighR - Bone.ThighL;
                Put(Bone.ClavicleL + arm, side * 0.03f, 1.53f, 0.05f); Put(Bone.UpperArmL + arm, side * 0.2f, 1.54f, 0);
                Put(Bone.ForearmL + arm, side * 0.4f, 1.33f, 0); Put(Bone.HandL + arm, side * 0.6f, 1.14f, 0.03f);
                Put(Bone.FingersL + arm, side * 0.67f, 1.07f, 0.04f);
                Put(Bone.ThighL + leg, side * 0.12f, 0.99f, 0); Put(Bone.ShinL + leg, side * 0.17f, 0.53f, 0.01f);
                Put(Bone.FootL + leg, side * 0.2f, 0.08f, 0);
                int more = side < 0 ? 0 : Bone.ShoulderR - Bone.ShoulderL;
                Put(Bone.ShoulderL + more, side * 0.2f, 1.54f, 0); Put(Bone.WristL + more, side * 0.4f, 1.33f, 0);
                Put(Bone.TipsL + more, side * 0.7f, 1.03f, 0.045f); Put(side < 0 ? Bone.ThumbL : Bone.ThumbR, side * 0.62f, 1.1f, 0.08f);
                Bone finger = side < 0 ? Bone.IndexL : Bone.IndexR;
                for (int i = 0; i < 3; i++)
                {
                    float z = i == 0 ? 0.065f : i == 1 ? 0.02f : 0;
                    Put(finger + i * 2, side * 0.67f, 1.07f, z);
                    Put(finger + i * 2 + 1, side * 0.7f, 1.03f, z);
                }
            }
            return bones;
        }

        Vector3 Rest(Bone bone) => rest[(int)bone];

        /// <param name="behind">How long ago the moment being drawn was, in seconds. The match moves in small steps, and this fills in between.</param>
        public void Update(Player p, Vector3 ball, float dt, Mood mood = Mood.Playing, float behind = 0)
        {
            place = p.At(behind);
            float net = -Court.Side(p.Team);
            var want = new Vector2(ball.X - place.X, ball.Z - place.Z);
            bool faceNet = p.Pose == Pose.AttackLoad || p.Pose == Pose.Swing || p.Pose == Pose.Block
                || p.Pose == Pose.ServeReady || p.Pose == Pose.ServeLoad || p.Pose == Pose.Serve;
            if (faceNet || want.Length() < 0.5f) want = new Vector2(0, net);
            if (p.Pose == Pose.Dive && p.Velocity.Length() > 0.5f) want = p.Velocity;
            float wantYaw = MathF.Atan2(want.X, want.Y);
            if (!faced || p.Pose == Pose.ServeReady) yaw = MathF.Atan2(0, net);
            faced = true;
            // The short way round.
            Chase(ref yaw, ref yawSpeed, yaw + MathF.IEEERemainder(wantYaw - yaw, 2 * MathF.PI), 13, dt);
            Vector2 facing = Facing;
            if (!Still) clock += dt;

            if (mood != moodBefore && (mood == Mood.Happy || mood == Mood.Sad)) moods++;
            moodTime = mood == moodBefore ? moodTime + dt : 0;
            moodBefore = mood;

            // The ball as the player sees it: how far to the side, up and in front.
            Vector3 toBall = ball - place;
            var near = new Vector3(toBall.X * facing.Y - toBall.Z * facing.X, toBall.Y, toBall.Z * facing.Y + toBall.X * facing.X) / scale;

            // A ready stance: knees bent, weight forward, hands in front.
            float breath = MathF.Sin(clock * 2.4f + p.Id * 1.7f) * 0.008f;
            Vector3 wantPelvis = new Vector3(0, 0.88f + breath, -0.05f), wantNeck = new Vector3(0, 1.42f + breath, 0.13f);
            Vector3 left = new Vector3(-0.21f, 1.04f + breath, 0.42f), right = new Vector3(0.21f, 1.01f + breath, 0.44f);
            var hold = new Hold(new Vector3(0.38f, -0.9f, -0.5f), new Vector3(-0.8f, 0.45f, 0), -0.1f, 0.4f);
            Hold wantHoldL = hold, wantHoldR = hold;
            void Both(Hold h) => wantHoldL = wantHoldR = h;
            float speed = 14, wantTwist = 0, stance = 0.23f, wantHop = 0;
            float? tilt = null;         // where the head looks, up or down, when it isn't at the ball
            if (p.Pose == Pose.Ready && mood != Mood.Playing)
            {
                // Between rallies: stand up straight with the arms hanging, celebrate, or show it hurts.
                speed = 7;
                float sway = MathF.Sin(clock * 0.8f + p.Id) * 0.012f;
                wantPelvis = new Vector3(0.025f + sway, 0.965f + breath * 0.5f, 0);
                wantNeck = new Vector3(sway * 0.5f, 1.55f + breath, 0.005f);
                left = new Vector3(-0.265f, 0.87f + breath, 0.05f);
                right = new Vector3(0.265f, 0.87f + breath, 0.07f);
                Both(new Hold(new Vector3(0.35f, -0.2f, -1), new Vector3(-1, 0, -0.35f), 0.05f, 0.38f));
                stance = 0.15f;
                if (mood == Mood.Happy) Celebrate();
                else if (mood == Mood.Sad) LetDown();
            }

            void Celebrate()
            {
                // A long celebration, like after a won match, moves on to the next one.
                const float length = 3.2f;
                int kind = (FirstCelebration + (moods + (int)(moodTime / length)) * 4 + p.Id * 2 + p.Id / 2) % Celebrations;
                float t = moodTime % length, beat = MathF.Sin(t * 9);
                var fist = new Hold(new Vector3(0.7f, -0.6f, 0), new Vector3(-0.6f, 0, 0.8f), 0, 1.35f);
                speed = 11;
                switch (kind)
                {
                    case 0:     // Both fists up, bouncing.
                        wantHop = Math.Max(0, MathF.Sin(t * 8)) * 0.14f;
                        left = new Vector3(-0.34f, 2.0f, 0.1f);
                        right = new Vector3(0.34f, 2.02f, 0.1f);
                        Both(fist);
                        tilt = 0.25f;
                        break;
                    case 1:     // Pumps one fist down, hard.
                        float pull = MathF.Pow(0.5f + 0.5f * MathF.Sin(t * 6.5f), 2);
                        wantPelvis = new Vector3(0, 0.90f - 0.05f * pull, -0.05f);
                        wantNeck = new Vector3(0.02f, 1.47f - 0.07f * pull, 0.10f);
                        right = new Vector3(0.30f, 1.62f - 0.42f * pull, 0.34f);
                        left = new Vector3(-0.30f, 1.0f, 0.16f);
                        wantHoldR = new Hold(new Vector3(0.35f, -0.8f, -0.5f), new Vector3(-0.5f, 0, -0.9f), 0.1f, 1.4f);
                        wantHoldL = new Hold(new Vector3(0.5f, -0.3f, -1), new Vector3(-1, 0, -0.2f), 0, 1.3f);
                        wantTwist = 0.15f - 0.3f * pull;
                        stance = 0.27f;
                        break;
                    case 2:     // Flexes both arms.
                        wantNeck = new Vector3(0, 1.56f, -0.01f);
                        float squeeze = 0.03f * beat;
                        left = new Vector3(-0.41f + squeeze, 1.85f, 0.07f);
                        right = new Vector3(0.41f - squeeze, 1.85f, 0.07f);
                        Both(new Hold(new Vector3(1, -0.12f, 0.05f), new Vector3(-0.8f, 0, -0.5f), 0.35f, 1.4f));
                        wantTwist = 0.22f * MathF.Sin(t * 2.2f);
                        stance = 0.24f;
                        break;
                    case 3:     // Points to the sky, with a hand on the heart.
                        right = new Vector3(0.20f, 2.20f, 0.16f);
                        left = new Vector3(0.04f, 1.36f, 0.21f);
                        wantHoldR = new Hold(new Vector3(0.7f, -0.3f, 0.2f), new Vector3(-0.3f, 0, 1), 0, 0.12f);
                        wantHoldL = new Hold(new Vector3(0.7f, -0.8f, 0.2f), new Vector3(-0.1f, 0, -1), 0, 0.15f);
                        tilt = 0.7f;
                        break;
                    case 4:     // Claps.
                        float apart = 0.035f + 0.13f * (0.5f + 0.5f * MathF.Sin(t * 17));
                        left = new Vector3(-apart, 1.38f, 0.46f);
                        right = new Vector3(apart, 1.38f, 0.46f);
                        Both(new Hold(new Vector3(0.3f, -1, -0.2f), new Vector3(-1, 0.1f, 0), -0.1f, 0.12f));
                        wantPelvis.Y += 0.015f * beat;
                        break;
                    case 5:     // Arms out like an aeroplane, tipping from side to side.
                        float tip = 0.24f * MathF.Sin(t * 3.4f);
                        wantNeck = new Vector3(0.14f * MathF.Sin(t * 3.4f), 1.52f, 0.06f);
                        left = new Vector3(-0.84f, 1.45f + tip, 0.02f);
                        right = new Vector3(0.84f, 1.45f - tip, 0.02f);
                        Both(new Hold(new Vector3(0.2f, -1, -0.3f), new Vector3(0, -1, 0.1f), 0, 0.08f));
                        stance = 0.26f;
                        break;
                    case 6:     // Crouches, then jumps and punches the air.
                        float jump = MathF.Sin(Math.Clamp((t % 1.6f - 0.45f) / 0.55f, 0, 1) * MathF.PI);
                        bool low = t % 1.6f < 0.4f;
                        wantHop = 0.34f * jump;
                        wantPelvis = new Vector3(0, low ? 0.80f : 0.97f, low ? -0.07f : 0);
                        wantNeck = new Vector3(0, low ? 1.33f : 1.55f, low ? 0.16f : 0);
                        right = low ? new Vector3(0.30f, 1.05f, 0.22f) : new Vector3(0.18f, 2.16f, 0.14f);
                        left = low ? new Vector3(-0.30f, 1.05f, 0.18f) : new Vector3(-0.28f, 1.16f, 0.22f);
                        Both(new Hold(new Vector3(0.6f, -0.6f, -0.3f), new Vector3(-0.7f, 0, 0.6f), 0, 1.4f));
                        speed = 18;
                        break;
                    case 7:     // Chest out and arms low, shouting.
                        float shake = 0.018f * MathF.Sin(t * 26);
                        wantPelvis = new Vector3(0, 0.90f, 0);
                        wantNeck = new Vector3(0, 1.47f, 0.07f);
                        left = new Vector3(-0.44f, 1.03f + shake, 0.24f);
                        right = new Vector3(0.44f, 1.03f - shake, 0.24f);
                        Both(new Hold(new Vector3(1, -0.3f, -0.6f), new Vector3(-0.5f, 0.9f, 0.2f), 0.2f, 1.2f));
                        stance = 0.3f;
                        tilt = 0.2f;
                        break;
                    default:    // Spins a towel that isn't there.
                        right = new Vector3(0.26f + 0.13f * MathF.Cos(t * 11), 2.08f, 0.10f + 0.13f * MathF.Sin(t * 11));
                        left = new Vector3(-0.26f, 1.02f, 0.02f);
                        wantHoldR = new Hold(new Vector3(1, -0.4f, 0.2f), new Vector3(-0.4f, 0, 1), 0, 1.3f);
                        wantHoldL = new Hold(new Vector3(1, -0.1f, -0.5f), new Vector3(-0.6f, -0.3f, -0.6f), -0.5f, 0.3f);
                        wantPelvis.X += 0.05f * MathF.Sin(t * 5.5f);
                        speed = 16;
                        break;
                }
            }

            void LetDown()
            {
                switch ((FirstCelebration + moods + p.Id * 3) % Letdowns)
                {
                    case 0:     // Head down, arms hanging.
                        wantNeck = new Vector3(0, 1.51f + breath, 0.08f);
                        tilt = -0.55f;
                        break;
                    case 1:     // Hands on the knees.
                        wantPelvis = new Vector3(0, 0.84f, -0.16f);
                        wantNeck = new Vector3(0, 1.27f + breath, 0.26f);
                        left = new Vector3(-0.22f, 0.63f, 0.22f);
                        right = new Vector3(0.22f, 0.63f, 0.22f);
                        Both(new Hold(new Vector3(1, 0, -0.2f), new Vector3(-0.2f, -0.6f, -0.8f), -0.35f, 0.5f));
                        stance = 0.24f;
                        tilt = -0.35f;
                        break;
                    case 2:     // Hands on the head.
                        wantNeck = new Vector3(0, 1.54f + breath, -0.02f);
                        left = new Vector3(-0.10f, 1.85f, -0.01f);
                        right = new Vector3(0.10f, 1.85f, -0.01f);
                        Both(new Hold(new Vector3(1, -0.05f, 0.25f), new Vector3(-0.6f, -0.8f, 0), 0.25f, 0.35f));
                        tilt = 0.05f;
                        break;
                    default:    // Hands on the hips.
                        left = new Vector3(-0.17f, 1.02f + breath, 0.07f);
                        right = new Vector3(0.17f, 1.02f + breath, 0.07f);
                        Both(new Hold(new Vector3(1, 0.1f, -0.35f), new Vector3(-1, -0.2f, 0), 0.5f, 0.5f));
                        wantPelvis.X += 0.02f;
                        tilt = -0.2f;
                        break;
                }
            }

            switch (p.Pose)
            {
                case Pose.PassArmed:
                case Pose.SetArmed:
                    Receive(p.Pose == Pose.SetArmed, !p.IsWaitingToPass);
                    speed = 20;
                    break;
                case Pose.Block:
                    speed = 15;
                    wantPelvis = new Vector3(0, 0.98f, -0.03f);
                    wantNeck = new Vector3(0, 1.55f, 0.02f);
                    left = new Vector3(-0.17f, 2.36f, 0.2f);
                    right = new Vector3(0.17f, 2.36f, 0.2f);
                    Both(new Hold(new Vector3(0.8f, -0.2f, 0.3f), new Vector3(0, -0.15f, 1), 0.3f, 0.06f));
                    break;
                case Pose.Dive:
                    speed = 13;
                    wantPelvis = new Vector3(0, 0.24f, 0.15f);
                    wantNeck = new Vector3(0, 0.36f, 0.72f);
                    left = new Vector3(-0.06f, 0.16f, 1.42f);
                    right = new Vector3(0.06f, 0.16f, 1.42f);
                    Both(new Hold(new Vector3(1, 0.3f, 0), new Vector3(-0.6f, -0.6f, 0), 0, 0.4f));
                    break;
            }

            // Passing and setting. The hands give a little with the ball, then follow it out.
            void Receive(bool set, bool after)
            {
                if (set)
                {
                    wantPelvis = new Vector3(0, after ? 0.98f : 0.88f, 0);
                    wantNeck = new Vector3(0, after ? 1.57f : 1.47f, after ? 0.04f : -0.01f);
                    float high = after ? 2.24f : 1.93f, far = after ? 0.3f : 0.17f;
                    left = new Vector3(-0.12f, high, far);
                    right = new Vector3(0.12f, high, far);
                    Both(new Hold(new Vector3(0.8f, -0.45f, 0.5f), new Vector3(-0.35f, 0.4f, 0.8f), after ? 0 : -0.65f, after ? 0.15f : 0.35f));
                    stance = 0.2f;
                }
                else
                {
                    wantPelvis = new Vector3(0, after ? 0.84f : 0.74f, after ? -0.08f : -0.14f);
                    wantNeck = new Vector3(0, after ? 1.35f : 1.24f, after ? 0.16f : 0.17f);
                    left = right = after ? new Vector3(0, 1.04f, 0.7f) : new Vector3(0, 0.82f, 0.69f);
                    Both(new Hold(new Vector3(0.25f, -1, 0), new Vector3(-0.75f, 0.65f, 0.1f), -0.35f, 0.9f));
                    stance = 0.3f;
                }
                // Lean the arms toward a ball that comes in off to one side.
                Vector3 off = new Vector3(near.X, 0, near.Z - (set ? 0.17f : 0.62f));
                if (off.Length() > 0.3f) off *= 0.3f / off.Length();
                off *= Math.Clamp(1.6f - Vector3.Distance(near, left), 0, 1);
                left += off;
                right += off;
                wantNeck += off * 0.4f;
            }

            // Feet
            var v = p.Velocity;
            float running = Math.Min(1, v.Length() / 3f);
            stride += v.Length() * dt * 2.3f;
            float along = Vector2.Dot(v, facing), across = Vector2.Dot(v, new Vector2(facing.Y, -facing.X));
            Vector3 travel = v.Length() > 0.1f ? new Vector3(across, 0, along) / v.Length() : Vector3.Zero;
            float swing = MathF.Sin(stride), lift = MathF.Cos(stride);
            Vector3 stepL = travel * swing * 0.42f * running, stepR = -stepL;
            stepL.Y = Math.Max(0, lift) * 0.26f * running;
            stepR.Y = Math.Max(0, -lift) * 0.26f * running;
            Vector3 wantFootL = new Vector3(-stance + 0.08f * running, 0, 0.03f) + stepL;
            Vector3 wantFootR = new Vector3(stance - 0.08f * running, 0, -0.05f) + stepR;
            float wantToeL = stepL.Y * 2.2f, wantToeR = stepR.Y * 2.2f;
            if (p.Airborne)
            {
                // Legs trail after take-off, then come forward to land.
                float rising = Math.Clamp(p.VerticalSpeed / 3f, -1, 1);
                wantFootL = new Vector3(-0.15f, 0.1f + 0.06f * rising, -0.12f - 0.16f * rising);
                wantFootR = new Vector3(0.15f, 0.06f, -0.04f - 0.1f * rising);
                wantToeL = wantToeR = 0.75f;
            }
            else if (wantHop > 0.02f || hop > 0.04f)
            {
                wantToeL = wantToeR = Math.Min(0.8f, hop * 6);
            }
            else if (p.Pose == Pose.Dive)
            {
                wantFootL = new Vector3(-0.15f, 0.12f, -0.72f);
                wantFootR = new Vector3(0.15f, 0.04f, -0.7f);
                wantToeL = wantToeR = 1.35f;
            }
            else if (p.Pose == Pose.Ready && running > 0.2f)
            {
                // Lean into the run and pump the arms.
                wantNeck += travel * 0.1f * running;
                wantPelvis.Y += (0.03f * MathF.Abs(lift) - 0.02f) * running;
                left = Vector3.Lerp(left, new Vector3(-0.23f - 0.05f * swing, 1.12f - 0.18f * swing, 0.35f - 0.22f * swing), running);
                right = Vector3.Lerp(right, new Vector3(0.23f - 0.05f * swing, 1.12f + 0.18f * swing, 0.35f + 0.22f * swing), running);
                var pumping = new Hold(new Vector3(0.25f, -1, -0.6f), new Vector3(-1, 0, 0), 0, 1.0f);
                wantHoldL = Hold.Mix(wantHoldL, pumping, running);
                wantHoldR = Hold.Mix(wantHoldR, pumping, running);
                wantHop = 0;
                wantTwist = -0.18f * swing * running * Math.Sign(along);
            }

            Shape Now() => new Shape
            {
                Pelvis = wantPelvis, Neck = wantNeck, Left = left, Right = right, HoldL = wantHoldL, HoldR = wantHoldR, Twist = wantTwist,
                FootL = wantFootL, FootR = wantFootR, ToeL = wantToeL, ToeR = wantToeR
            };
            Shape shape = Now(), shapeSpeed = default;
            float footSpeed = 42;
            if (p.Pose == Pose.Ready && mood == Mood.Playing && p.Expecting > 0)
            {
                // Get the hands up before the ball arrives.
                Receive(p.ExpectingSet, false);
                shape = Shape.Mix(shape, Now(), Smooth(p.Expecting));
            }

            speed *= 1.7f;      // a smooth start costs a little time, so chase harder to arrive at the same moment
            landed += dt;
            if (landed < 0.3f) speed = Math.Min(speed, 11);
            Motion motion = p.Pose == Pose.AttackLoad || p.Pose == Pose.Swing ? Swings.Hit
                : p.Pose == Pose.ServeLoad || p.Pose == Pose.ServeReady ? Swings.Toss
                : p.Pose == Pose.Serve ? Swings.Serve : null;
            if (motion != null)
            {
                const float moment = 0.004f;
                float time = p.Pose == Pose.ServeReady ? 0 : p.PoseTimer - behind + 0.012f;   // a touch early, for the body to keep up
                float Clock(float seconds) => motion == Swings.Hit ? Beat(seconds, p.JumpSeconds) : seconds;
                Shape legs = shape;
                shape = motion.At(Clock(time));
                shapeSpeed = (motion.At(Clock(time + moment)) - shape) * (1 / moment);
                if (motion == Swings.Hit)
                {
                    // The legs run up by themselves, then the last step plants for the jump.
                    float beat = Clock(time), own = p.Airborne ? 1 : beat < -1 ? Smooth((beat + 1.5f) / 0.3f) : 0;
                    shape.FootL = Vector3.Lerp(legs.FootL, shape.FootL, own);
                    shape.FootR = Vector3.Lerp(legs.FootR, shape.FootR, own);
                    shape.ToeL = legs.ToeL + (shape.ToeL - legs.ToeL) * own;
                    shape.ToeR = legs.ToeR + (shape.ToeR - legs.ToeR) * own;
                    shapeSpeed.FootL *= own;
                    shapeSpeed.FootR *= own;
                }
                if (motion != Swings.Toss)
                {
                    // Steer the hand to where the ball is. After the hit it carries on along the same line.
                    if (time <= 0)
                    {
                        reach = near + new Vector3(0, -0.02f, -0.1f) - motion.At(0).Right;
                        if (reach.Length() > 0.32f) reach *= 0.32f / reach.Length();
                    }
                    float close = time <= 0 ? Smooth(1.15f + time / 0.12f) : Smooth(1 - time / 0.25f);
                    shape.Right += reach * close;
                    shape.Neck += reach * (0.25f * close);
                }
                grip += (75 - grip) * Blend(9, dt);
                speed = grip;
            }
            else grip = 14;

            // Falling onto the sand carries the hips down until the legs catch them.
            if (flying && !p.Airborne)
            {
                float fall = Math.Min(falling, 4.5f);
                bodySpeed.Pelvis.Y -= fall * 0.8f;
                bodySpeed.Neck.Y -= fall * 0.8f;
                bodySpeed.Left.Y -= fall * 0.6f;
                bodySpeed.Right.Y -= fall * 0.6f;
                landed = 0;
            }
            flying = p.Airborne;
            falling = -p.VerticalSpeed;

            Vector3 footL = body.FootL, footR = body.FootR, footSpeedL = bodySpeed.FootL, footSpeedR = bodySpeed.FootR;
            Vector3 handBefore = body.Left;
            Chase(ref body, ref bodySpeed, shape, shapeSpeed, speed, dt);
            Chase(ref footL, ref footSpeedL, shape.FootL, shapeSpeed.FootL, footSpeed, dt);
            Chase(ref footR, ref footSpeedR, shape.FootR, shapeSpeed.FootR, footSpeed, dt);
            (body.FootL, body.FootR, bodySpeed.FootL, bodySpeed.FootR) = (footL, footR, footSpeedL, footSpeedR);
            if (p.Pose == Pose.ServeReady || p.Pose == Pose.ServeLoad && p.PoseTimer - behind < Match.TossLetGo(p))
            {
                // The ball lies in the left hand until the toss lets go of it.
                body.Left = near - new Vector3(0, 0.12f, 0);
                if (dt > 0) bodySpeed.Left = p.Pose == Pose.ServeReady ? Vector3.Zero : (body.Left - handBefore) / dt;
            }
            hop += (wantHop - hop) * Blend(22, dt);

            // Eyes on the ball.
            toBall.Y -= body.Neck.Y * scale + 0.15f;
            float ahead = near.Z * scale, aside = near.X * scale;
            float flat = MathF.Sqrt(ahead * ahead + aside * aside);
            var wantLook = flat < 0.3f && toBall.Y < 0.3f ? Vector2.Zero : new Vector2(
                Math.Clamp(MathF.Atan2(aside, Math.Max(ahead, 0.05f)), -1.1f, 1.1f),
                Math.Clamp(MathF.Atan2(toBall.Y, flat), -0.6f, 0.8f));
            if (tilt.HasValue) wantLook = new Vector2(wantLook.X * 0.3f, tilt.Value);
            look += (wantLook - look) * Blend(9, dt);

            Solve(p, dt);
        }

        void Solve(Player p, float dt)
        {
            Vector3 up = Vector3.Normalize(body.Neck - body.Pelvis);
            Quaternion chest = Facing3(up, Vector3.UnitZ) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, body.Twist);
            // Hips tilt only part of the way with the back, and turn only part of the way with the shoulders.
            Vector3 hipUp = Vector3.Normalize(Vector3.Lerp(Vector3.UnitY, up, up.Y < 0.5f ? 1 : 0.55f));
            Quaternion hips = Facing3(hipUp, Vector3.UnitZ) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, body.Twist * 0.35f);

            Put(Bone.Pelvis, body.Pelvis * scale, hips);
            Attach(Bone.Spine, Bone.Pelvis, Quaternion.Slerp(hips, chest, 0.5f));
            Attach(Bone.Chest, Bone.Spine, chest);
            Quaternion level = Quaternion.CreateFromAxisAngle(Vector3.UnitY, look.X) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -look.Y);
            Attach(Bone.Neck, Bone.Chest, Quaternion.Slerp(chest, level, 0.4f));
            Attach(Bone.Head, Bone.Neck, Quaternion.Slerp(chest, level, 0.9f));

            Arm(Bone.ClavicleL, Bone.ShoulderL, body.Left * scale, body.HoldL, ref rollL, -1, chest, dt);
            Arm(Bone.ClavicleR, Bone.ShoulderR, body.Right * scale, body.HoldR, ref rollR, 1, chest, dt);
            Leg(Bone.ThighL, body.FootL * scale, body.ToeL, -1);
            Leg(Bone.ThighR, body.FootR * scale, body.ToeR, 1);

            // Getting up from a dive can push a knee into the sand, so lift the body just enough.
            float sink = Math.Max(0, 0.06f * scale - Math.Min(this[Bone.ShinL].Y, this[Bone.ShinR].Y));
            for (int i = 0; i < Count; i++) Positions[i].Y += sink + hop * scale;

            // Turn the whole body the way the player faces and put it on the court.
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
            for (int i = 0; i < Count; i++)
            {
                Positions[i] = place + Vector3.Transform(Positions[i], turn);
                Rotations[i] = Quaternion.Normalize(turn * Rotations[i]);
            }
        }

        void Put(Bone bone, Vector3 position, Quaternion rotation)
        {
            Positions[(int)bone] = position;
            Rotations[(int)bone] = rotation;
        }

        /// <summary>Puts a bone where its parent carries it.</summary>
        void Attach(Bone bone, Bone parent, Quaternion rotation) =>
            Put(bone, this[parent] + Vector3.Transform(Rest(bone) - Rest(parent), Rotations[(int)parent]), rotation);

        void Arm(Bone clavicle, Bone extra, Vector3 hand, Hold hold, ref float roll, int side, Quaternion chest, float dt)
        {
            Bone upper = clavicle + 1, fore = clavicle + 2, palm = clavicle + 3, fingers = clavicle + 4;
            Bone shoulder = extra, wrist = extra + 1, tips = extra + 2;
            // The shoulder rises as the hand goes overhead, and comes forward as the hand reaches forward.
            Attach(clavicle, Bone.Chest, chest);
            Attach(upper, clavicle, chest);
            Vector3 reach = Vector3.Normalize(hand - this[upper]);
            float raise = Math.Clamp(Vector3.Dot(reach, Vector3.Transform(Vector3.UnitY, chest)), 0, 1) * 0.45f;
            float forward = Math.Clamp(Vector3.Dot(reach, Vector3.Transform(Vector3.UnitZ, chest)), -0.6f, 1) * 0.22f;
            Rotations[(int)clavicle] = chest * Quaternion.CreateFromAxisAngle(Vector3.UnitY, -forward * side)
                * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, raise * side);
            Attach(upper, clavicle, chest);

            float upperLength = Vector3.Distance(Rest(upper), Rest(fore));
            float foreLength = Vector3.Distance(Rest(fore), Rest(palm)), palmLength = Vector3.Distance(Rest(palm), Rest(fingers));
            // Lying flat, elbows only point out, so they don't dig into the sand.
            Vector3 pole = body.Pelvis.Y < 0.5f ? new Vector3(1, 0.3f, 0) : hold.Elbow;
            pole.X *= side;
            // An arm slows down as it straightens instead of locking, and never quite gets there.
            float full = upperLength + foreLength + palmLength, stretch = Vector3.Distance(hand, this[upper]) / full;
            const float soft = 0.08f;
            if (stretch > 1 - soft) hand = this[upper] + reach * (full * (1 - soft * MathF.Exp((1 - soft - stretch) / soft)));
            Bend(this[upper], hand, upperLength, foreLength + palmLength, pole, out Vector3 elbow, out Vector3 end, out Vector3 point);

            Vector3 back = -Vector3.UnitZ;
            Quaternion upperTurn = Turn(Rest(fore) - Rest(upper), back, elbow - this[upper], point);
            Quaternion foreTurn = Turn(Rest(palm) - Rest(fore), back, end - elbow, point);
            Rotations[(int)upper] = upperTurn;
            Put(fore, elbow, foreTurn);

            // Next to the shoulder the arm only swings, with half of the roll, so the skin there doesn't wring.
            Vector3 along = Vector3.Normalize(Rest(fore) - Rest(upper));
            Quaternion swing = Between(Vector3.Transform(along, chest), Vector3.Normalize(elbow - this[upper])) * chest;
            Put(shoulder, this[upper], Quaternion.Slerp(swing, upperTurn, 0.5f));

            // Turn the palm the way it should face. The forearm turns with it, more and more toward the wrist.
            Vector3 axis = Vector3.Normalize(Rest(palm) - Rest(fore)), down = -Vector3.UnitY;
            Vector3 palmFaces = Vector3.Transform(Vector3.Normalize(down - axis * Vector3.Dot(down, axis)), foreTurn);
            Vector3 line = Vector3.Normalize(end - elbow), want = new Vector3(hold.Palm.X * side, hold.Palm.Y, hold.Palm.Z);
            want -= line * Vector3.Dot(want, line);
            if (want.Length() > 0.25f)
            {
                want = Vector3.Normalize(want);
                float angle = MathF.Atan2(Vector3.Dot(line, Vector3.Cross(palmFaces, want)), Vector3.Dot(palmFaces, want));
                roll += (Math.Clamp(angle, -1.9f, 1.9f) - roll) * Blend(14, dt);
            }
            Put(wrist, elbow, foreTurn * Quaternion.CreateFromAxisAngle(axis, roll * 0.6f));
            // The wrist and fingers bend around the axis that runs across the palm.
            Vector3 across = Vector3.Normalize(Vector3.Cross(axis, down));
            Quaternion Curl(float bend) => Quaternion.CreateFromAxisAngle(across, bend);
            Quaternion palmTurn = foreTurn * Quaternion.CreateFromAxisAngle(axis, roll) * Curl(hold.Wrist);
            Attach(palm, fore, palmTurn);
            // The thumb closes over the fingers.
            float close = Math.Clamp((hold.Curl - 0.3f) / 1.1f, 0, 1);
            Vector3 straight = Vector3.Normalize(Rest(tips) - Rest(fingers));
            void Finger(Bone knuckle, Bone tip, float more)
            {
                // Spread fingers close up as they bend.
                Quaternion inward = Quaternion.Slerp(Quaternion.Identity, Between(Vector3.Normalize(Rest(tip) - Rest(knuckle)), straight), close);
                Attach(knuckle, palm, palmTurn * Curl(hold.Curl * more) * inward);
                Attach(tip, knuckle, palmTurn * Curl(hold.Curl * (1.2f + more)) * inward);
            }
            Bone index = side < 0 ? Bone.IndexL : Bone.IndexR;
            Finger(index, index + 1, 0.95f);
            Finger(fingers, tips, 1);
            Finger(index + 2, index + 3, 1.05f);
            Finger(index + 4, index + 5, 1.1f);
            Vector3 palmOut = Vector3.Normalize(down - axis * Vector3.Dot(down, axis));
            Attach(side < 0 ? Bone.ThumbL : Bone.ThumbR, palm, palmTurn * Quaternion.CreateFromAxisAngle(palmOut, -0.5f * close * side)
                * Quaternion.CreateFromAxisAngle(axis, 1.1f * close * side));
        }

        /// <summary>The shortest turn from one direction to another.</summary>
        static Quaternion Between(Vector3 from, Vector3 to)
        {
            Vector3 cross = Vector3.Cross(from, to);
            float dot = Vector3.Dot(from, to);
            if (dot < -0.999f) return Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI);
            return Quaternion.Normalize(new Quaternion(cross, 1 + dot));
        }

        void Leg(Bone thigh, Vector3 foot, float toe, int side)
        {
            Bone shin = thigh + 1, ankleBone = thigh + 2;
            Attach(thigh, Bone.Pelvis, Quaternion.Identity);
            foot.Y += ankle;
            Bend(this[thigh], foot, Vector3.Distance(Rest(thigh), Rest(shin)), Vector3.Distance(Rest(shin), Rest(ankleBone)),
                new Vector3(0.18f * side, 0, 1), out Vector3 knee, out Vector3 end, out Vector3 point);
            Vector3 front = Vector3.UnitZ;
            Rotations[(int)thigh] = Turn(Rest(shin) - Rest(thigh), front, knee - this[thigh], point);
            Put(shin, knee, Turn(Rest(ankleBone) - Rest(shin), front, end - knee, point));
            // Feet turn out a little, and the toes point down as the heel lifts.
            Put(ankleBone, end, Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.12f * side) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, toe));
        }

        /// <summary>Bends an arm or leg so its end reaches the target, with the middle joint toward the pole.</summary>
        static void Bend(Vector3 root, Vector3 target, float upper, float lower, Vector3 pole,
            out Vector3 middle, out Vector3 end, out Vector3 point)
        {
            Vector3 to = target - root;
            float length = Math.Clamp(to.Length(), MathF.Abs(upper - lower) + 0.02f, (upper + lower) * 0.998f);
            Vector3 direction = Vector3.Normalize(to);
            end = root + direction * length;
            float along = (upper * upper - lower * lower + length * length) / (2 * length);
            float sideways = MathF.Sqrt(Math.Max(0, upper * upper - along * along));
            point = pole - direction * Vector3.Dot(pole, direction);
            point = point.Length() < 0.001f ? Vector3.UnitZ : Vector3.Normalize(point);
            middle = root + direction * along + point * sideways;
        }

        /// <summary>The turn that takes one direction and its side to another direction and side.</summary>
        static Quaternion Turn(Vector3 from, Vector3 fromSide, Vector3 to, Vector3 toSide) =>
            Quaternion.Normalize(Facing3(to, toSide) * Quaternion.Conjugate(Facing3(from, fromSide)));

        /// <summary>The turn that points Y along `up` and Z as near to `forward` as it can.</summary>
        static Quaternion Facing3(Vector3 up, Vector3 forward)
        {
            Vector3 y = Vector3.Normalize(up);
            Vector3 z = forward - y * Vector3.Dot(forward, y);
            z = z.Length() < 0.001f ? Vector3.Normalize(Vector3.Cross(Vector3.UnitX, y)) : Vector3.Normalize(z);
            Vector3 x = Vector3.Cross(y, z);
            return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(
                x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1)));
        }

        /// <summary>
        /// Pulls a value to where it should be like a spring that never swings past, so it speeds up and slows down smoothly.
        /// The answer is exact, so it looks the same at any frame rate.
        /// </summary>
        static void Chase(ref float value, ref float speed, float want, float pull, float dt)
        {
            float off = value - want, push = (speed + off * pull) * dt, fade = MathF.Exp(-pull * dt);
            value = want + (off + push) * fade;
            speed = (speed - push * pull) * fade;
        }

        static void Chase(ref Vector3 value, ref Vector3 speed, Vector3 want, Vector3 wantSpeed, float pull, float dt)
        {
            Vector3 off = value - want, extra = speed - wantSpeed, push = (extra + off * pull) * dt;
            float fade = MathF.Exp(-pull * dt);
            value = want + (off + push) * fade;
            speed = wantSpeed + (extra - push * pull) * fade;
        }

        static void Chase(ref Shape value, ref Shape speed, Shape want, Shape wantSpeed, float pull, float dt)
        {
            Shape off = value - want, extra = speed - wantSpeed, push = (extra + off * pull) * dt;
            float fade = MathF.Exp(-pull * dt);
            value = want + (off + push) * fade;
            speed = wantSpeed + (extra - push * pull) * fade;
        }

        /// <summary>Turns seconds before or after a hit into jumps: -1 is leaving the sand and 1 is about landing.</summary>
        static float Beat(float seconds, float jump)
        {
            const float usual = 0.35f;
            if (jump <= 0) jump = usual;
            return seconds < -jump ? (seconds + jump) / usual - 1 : seconds < 0 ? seconds / jump : seconds / usual;
        }

        static float Smooth(float t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }

        static float Blend(float speed, float dt) => 1 - MathF.Exp(-speed * dt);
    }
}
