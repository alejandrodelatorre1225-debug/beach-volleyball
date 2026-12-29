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
        IndexL, IndexTipL, RingL, RingTipL, PinkyL, PinkyTipL, IndexR, IndexTipR, RingR, RingTipR, PinkyR, PinkyTipR,
        EyeL, EyeR
    }

    /// <summary>
    /// Animates a player in code. Each pose says where the hips, chest, hands and feet should be, the body
    /// moves smoothly toward it, and the arms and legs bend to reach. Bone lengths come from the player's model.
    /// Local space is X right, Y up, Z forward. Poses are written for a 1.92 m player and scaled.
    /// </summary>
    public class Skeleton
    {
        public const int Count = 43;
        const float PoseHeight = 1.92f;

        /// <summary>World position of each bone's start.</summary>
        public readonly Vector3[] Positions = new Vector3[Count];
        /// <summary>World turn of each bone from the way it points in the model file.</summary>
        public readonly Quaternion[] Rotations = new Quaternion[Count];

        readonly Vector3[] rest;
        readonly float scale;
        readonly float ankle;
        readonly float armLength;       // shoulder to knuckles, for a 1.92 m player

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
        float steps, clock;         // steps: how much the walk or run moves the hips and shoulders
        float hop;
        float rollL, rollR;         // how far each palm is turned around the forearm
        float grip;                 // how closely the body follows a swing
        Vector3 reach;              // how far the hitting hand moves from its usual path to meet the ball
        bool flying;                // whether the player was in the air a moment ago, and how fast they were falling
        float falling, landed = 1;
        float idle;                 // 1 when the arms only hang or swing with the steps
        Mood moodBefore;
        float moodTime;
        int moods;                  // how many times this player has celebrated or been let down

        public const int Celebrations = 9, Letdowns = 4;
        /// <summary>Which celebration comes first. Each one after it is different.</summary>
        public int FirstCelebration;
        /// <summary>From PlayerModel.Hips. Hanging hands stay clear of this much around the legs.</summary>
        public Vector2 Hips;
        /// <summary>Stops the breathing and swaying.</summary>
        public bool Still;

        /// <summary>What the face and the arm muscles are doing.</summary>
        public readonly Expression Face = new Expression();
        Vector3 gaze = Vector3.UnitZ;   // from the head to what the eyes look at, as the body faces
        bool fromTilt;                  // whether the head isn't looking at the ball
        Mood moodNow;
        bool shouting;                  // whether this celebration is more of a roar than a smile

        public Vector2 Facing => new Vector2(MathF.Sin(yaw), MathF.Cos(yaw));
        public Vector3 this[Bone bone] => Positions[(int)bone];

        /// <param name="rest">Where each bone starts in the model file, in metres. Leave out for a plain body.</param>
        public Skeleton(float height = PoseHeight, Vector3[] rest = null)
        {
            scale = height / PoseHeight;
            this.rest = rest ?? PlainBody(scale);
            ankle = Rest(Bone.FootL).Y;
            armLength = (Vector3.Distance(Rest(Bone.UpperArmR), Rest(Bone.ForearmR)) + Vector3.Distance(Rest(Bone.ForearmR), Rest(Bone.HandR))
                + Vector3.Distance(Rest(Bone.HandR), Rest(Bone.FingersR))) / scale;
        }

        static Vector3[] PlainBody(float scale)
        {
            var bones = new Vector3[Count];
            void Put(Bone bone, float x, float y, float z) => bones[(int)bone] = new Vector3(x, y, z) * scale;
            Put(Bone.Pelvis, 0, 0.99f, 0); Put(Bone.Spine, 0, 1.12f, 0); Put(Bone.Chest, 0, 1.28f, 0);
            Put(Bone.Neck, 0, 1.6f, -0.02f); Put(Bone.Head, 0, 1.7f, 0);
            Put(Bone.EyeL, -0.034f, 1.78f, 0.09f); Put(Bone.EyeR, 0.034f, 1.78f, 0.09f);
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
            bool guarding = p.Guarding && mood == Mood.Playing;
            if (faceNet || want.Length() < 0.5f) want = new Vector2(0, net);
            // Square to the net, only a little toward the ball.
            else if (guarding) want = new Vector2(Math.Clamp(want.X, -1, 1) * 0.35f, net);
            if (p.Lying) want = p.DiveWay;     // and stays that way until they get up
            if (IsReceiving(p)) want = p.Receive.Facing;
            if (p.Stats != styleOf) (styleOf, Style) = (p.Stats, MoveStyle.Of(p.Stats));
            float wantYaw = MathF.Atan2(want.X, want.Y);
            if (p.Pose == Pose.Ready && !p.Airborne && !guarding) wantYaw += TurnToRun(p, wantYaw, mood);
            if (!faced || p.Pose == Pose.ServeReady) yaw = MathF.Atan2(0, net);
            faced = true;
            // The short way round.
            Chase(ref yaw, ref yawSpeed, yaw + MathF.IEEERemainder(wantYaw - yaw, 2 * MathF.PI), 13, dt);
            Vector2 facing = Facing;
            if (!Still) clock += dt;

            if (mood != moodBefore && (mood == Mood.Happy || mood == Mood.Sad)) moods++;
            moodTime = mood == moodBefore ? moodTime + dt : 0;
            moodBefore = mood;

            float bulk = Math.Clamp((p.Stats.Build - 0.6f) / 0.4f, 0, 1);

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
            if (guarding)
            {
                // Waiting to block: hands in front of the chest with the palms to the net, lower in the knees as the hit gets close.
                float load = Smooth(p.GuardLoad);
                wantPelvis = new Vector3(0, 0.90f - 0.10f * load + breath, -0.05f - 0.04f * load);
                wantNeck = new Vector3(0, 1.46f - 0.11f * load + breath, 0.07f + 0.05f * load);
                left = new Vector3(-0.25f, 1.30f - 0.07f * load + breath, 0.33f);
                right = new Vector3(0.25f, 1.30f - 0.07f * load + breath, 0.33f);
                Both(new Hold(new Vector3(0.45f, -1, -0.1f), new Vector3(0, -0.6f, 1), -1.02f, 0.12f));
                stance = 0.25f;
            }
            else if (p.Pose == Pose.Ready && mood != Mood.Playing)
            {
                // Between rallies: stand up straight with the arms hanging, celebrate, or show it hurts.
                speed = 7;
                float sway = MathF.Sin(clock * 0.8f + p.Id) * 0.012f;
                wantPelvis = new Vector3(0.025f + sway, 0.983f + breath * 0.3f, 0);
                wantNeck = new Vector3(sway * 0.5f, 1.565f + breath, 0.005f);
                left = new Vector3(-0.27f, 0.825f + breath, 0.03f);
                right = new Vector3(0.27f, 0.825f + breath, 0.045f);
                Both(new Hold(new Vector3(0.35f, -0.2f, -1), new Vector3(-0.7f, 0, -0.7f), 0.05f, 0.25f));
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
                shouting = kind == 1 || kind == 2 || kind == 6 || kind == 7;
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
                        left = new Vector3(0.03f, 1.36f, 0.262f + 0.045f * bulk);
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
                        left = new Vector3(-0.22f, 0.66f, 0.27f);
                        right = new Vector3(0.22f, 0.66f, 0.27f);
                        Both(new Hold(new Vector3(1, 0, -0.2f), new Vector3(-0.2f, -0.6f, -0.8f), -0.35f, 0.5f));
                        stance = 0.24f;
                        tilt = -0.35f;
                        break;
                    case 2:     // Hands on the head.
                        wantNeck = new Vector3(0, 1.54f + breath, -0.02f);
                        left = new Vector3(-0.13f, 1.91f, -0.01f);
                        right = new Vector3(0.13f, 1.91f, -0.01f);
                        Both(new Hold(new Vector3(1, -0.05f, 0.25f), new Vector3(-0.6f, -0.8f, 0), 0.1f, 0.2f));
                        tilt = 0.05f;
                        break;
                    default:    // Hands on the hips.
                        left = new Vector3(-0.235f, 1.02f + breath, 0.07f);
                        right = new Vector3(0.235f, 1.02f + breath, 0.07f);
                        Both(new Hold(new Vector3(1, 0.1f, -0.35f), new Vector3(-1, -0.2f, 0), 0.5f, 0.5f));
                        wantPelvis.X += 0.02f;
                        tilt = -0.2f;
                        break;
                }
            }

            switch (p.Pose)
            {
                case Pose.Block:
                    speed = 15;
                    wantPelvis = new Vector3(0, 0.98f, -0.03f);
                    wantNeck = new Vector3(0, 1.55f, 0.02f);
                    // Straight up in front of the face, then over the net at the top of the jump.
                    float over = Smooth(1 - p.VerticalSpeed / 2.2f) * Smooth(1 + (p.VerticalSpeed + 1.2f) / 1.5f);
                    left = new Vector3(-0.17f, 2.37f - 0.04f * over, 0.18f + 0.2f * over);
                    right = new Vector3(0.17f, 2.37f - 0.04f * over, 0.18f + 0.2f * over);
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

            // Feet. The gait moves them when the player is on the sand and no other movement needs them.
            var v = p.Velocity;
            float along = Vector2.Dot(v, facing), across = Vector2.Dot(v, new Vector2(facing.Y, -facing.X));
            Vector3 going = new Vector3(across, 0, along);
            if (dt > 0) push += ((going - goingBefore) / dt - push) * Blend(10, dt);
            goingBefore = going;
            float running = Math.Min(1, v.Length() / 3f);
            stance *= Style.Width;
            Vector3 wantFootL = new Vector3(-stance + 0.07f * running, 0, 0.03f * (1 - running));
            Vector3 wantFootR = new Vector3(stance - 0.07f * running, 0, -0.05f * (1 - running));
            float wantToeL = 0, wantToeR = 0;
            Vector3 leftSpeed = Vector3.Zero, rightSpeed = Vector3.Zero;
            if (p.Airborne)
            {
                // Legs trail after take-off, then come forward to land.
                float rising = Math.Clamp(p.VerticalSpeed / 3f, -1, 1);
                wantFootL = new Vector3(-0.15f, 0.1f + 0.06f * rising, -0.12f - 0.16f * rising);
                wantFootR = new Vector3(0.15f, 0.06f, -0.04f - 0.1f * rising);
                if (p.Pose == Pose.Block)
                {
                    // A blocker goes straight up and down, with long legs.
                    wantFootL = new Vector3(-0.14f, -0.09f + 0.03f * rising, -0.05f - 0.07f * rising);
                    wantFootR = new Vector3(0.15f, -0.1f, -0.02f - 0.07f * rising);
                }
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
            else if (p.Pose == Pose.Ready) SwingArms();

            void SwingArms()
            {
                // Small steps keep the hands ready. Walks swing them loosely, and runs pump them with the elbows bent.
                bool playing = mood == Mood.Playing;
                if (mood == Mood.Happy || mood == Mood.Sad) return;
                float free = guarding ? 0 : gait.Moving * (playing ? Smooth((v.Length() - 1.6f) / 1.8f) : 1), run = gait.Running;
                // Leaning into the run, and against a sudden start or stop.
                Vector3 lean = going * (0.02f * Style.Lean) + push * 0.0045f;
                if (lean.Length() > 0.2f) lean *= 0.2f / lean.Length();
                wantNeck += lean;
                wantPelvis -= push * 0.0012f;
                wantPelvis.Y += playing ? (0.045f + 0.015f * gait.Natural) * run : (-0.02f + 0.027f * gait.Natural) * gait.Moving;
                wantNeck.Y += playing ? (0.05f + 0.015f * gait.Natural) * run : (-0.02f + 0.027f * gait.Natural) * gait.Moving;
                if (free < 0.01f) return;
                Vector3 HandAt(float phase, int side)
                {
                    // 1 is all the way in front and -1 all the way back.
                    float s = MathF.Cos(2 * MathF.PI * phase) * Style.ArmSwing * Math.Clamp(along / Math.Max(v.Length(), 0.3f) + 0.25f, 0.3f, 1), wide = Style.ArmWidth;
                    var walk = new Vector3((0.27f * wide - 0.03f * s) * side, 0.83f + 0.04f * s * s + 0.03f * s, 0.07f + 0.2f * s);
                    var sprint = new Vector3((Math.Max(0.25f * wide, 0.255f) - 0.06f * Math.Max(s, 0) + 0.02f * Math.Max(-s, 0)) * side, 1.10f + 0.17f * s, 0.20f + 0.26f * s);
                    // A big chest pushes the arms out.
                    Vector3 made = Vector3.Lerp(walk, sprint + new Vector3(0.055f * side, 0, 0.03f) * bulk, run);
                    if (gait.Natural <= 0) return made;
                    // Going forwards, the arms swing the way real ones do. They hang from the shoulders, so they go where the neck goes.
                    phase += 0.5f;
                    float swing = Style.ArmSwing, middle = 0.1f, level = -0.7f + 0.2f * run;
                    var real = new Vector3((Math.Max(Strides.HandOut.At(phase, run) * wide + 0.045f * run, 0.215f * run) + 0.05f * bulk) * side,
                        level + (Strides.HandUp.At(phase, run) - level) * swing, middle + (Strides.HandFront.At(phase, run) - middle) * swing);
                    real += wantNeck + new Vector3(0, 0, 0.03f * bulk);
                    return Vector3.Lerp(made, real, gait.Natural);
                }
                const float moment = 0.004f;
                float now = gait.Phase, later = now + moment * gait.Rate;
                left = Vector3.Lerp(left, HandAt(now + 0.5f, -1), free);
                right = Vector3.Lerp(right, HandAt(now, 1), free);
                leftSpeed = (HandAt(later + 0.5f, -1) - HandAt(now + 0.5f, -1)) * (free / moment);
                rightSpeed = (HandAt(later, 1) - HandAt(now, 1)) * (free / moment);
                var loose = new Hold(new Vector3(0.3f, -0.25f, -1), new Vector3(-0.7f, 0, -0.7f), 0.05f, 0.25f);
                var pumping = new Hold(new Vector3(0.3f, -0.55f, -1), new Vector3(-1, 0, 0.1f), 0, 0.95f);
                Hold swinging = Hold.Mix(loose, pumping, run);
                wantHoldL = Hold.Mix(wantHoldL, Elbowed(now), free);
                wantHoldR = Hold.Mix(wantHoldR, Elbowed(now + 0.5f), free);

                Hold Elbowed(float phase)
                {
                    Hold h = swinging;
                    h.Elbow = Vector3.Lerp(h.Elbow, new Vector3(Strides.ElbowOut.At(phase, run), Strides.ElbowUp.At(phase, run), Strides.ElbowFront.At(phase, run)), gait.Natural);
                    return h;
                }
            }

            Shape Now() => new Shape
            {
                Pelvis = wantPelvis, Neck = wantNeck, Left = left, Right = right, HoldL = wantHoldL, HoldR = wantHoldR, Twist = wantTwist,
                FootL = wantFootL, FootR = wantFootR, ToeL = wantToeL, ToeR = wantToeR
            };
            Shape shape = Now(), shapeSpeed = default;
            (shapeSpeed.Left, shapeSpeed.Right) = (leftSpeed, rightSpeed);
            bool walking = !p.Airborne && p.Pose != Pose.Dive;
            float footSpeed = 42;
            speed *= 1.7f;      // a smooth start costs a little time, so chase harder to arrive at the same moment
            landed += dt;
            if (landed < 0.3f) speed = Math.Min(speed, 11);
            bool tossing = p.Pose == Pose.ServeLoad || p.Pose == Pose.ServeReady, under = p.Serve == ServeKind.Sky;
            // A jump serve is a hit with a toss before it.
            bool jumpServe = p.Serve == ServeKind.Jump && (p.Pose == Pose.ServeLoad || p.Pose == Pose.Serve);
            Motion motion = p.Pose == Pose.AttackLoad || p.Pose == Pose.Swing || jumpServe ? Swings.Hit
                : tossing ? under ? Swings.LowToss : Swings.Toss
                : p.Pose == Pose.Serve ? under ? Swings.Under : Swings.Serve : null;
            if (motion != null && motion != Swings.Hit && !(p.Pose == Pose.ServeReady && v.Length() > 0.15f)) walking = false;
            if (motion != null)
            {
                const float moment = 0.004f;
                float time = p.Pose == Pose.ServeReady ? 0 : p.PoseTimer - behind + 0.012f;   // a touch early, for the body to keep up
                float jump = jumpServe ? Match.ServeAirTime(p) : p.JumpSeconds, letGo = 0;
                if (jumpServe && p.Pose == Pose.ServeLoad)
                {
                    letGo = Match.TossLetGo(p);
                    time -= Match.ServeContact(ServeKind.Jump);
                }
                float Clock(float seconds) => motion == Swings.Hit ? Beat(seconds, jump) : seconds;
                Shape Moment(float seconds)
                {
                    Shape s = motion.At(Clock(seconds));
                    if (letGo <= 0) return s;
                    float since = seconds + Match.ServeContact(ServeKind.Jump);
                    return Shape.Mix(Swings.Toss.At(since * 0.9f), s, Smooth((since - letGo) / 0.18f));
                }
                Shape legs = shape;
                shape = Moment(time);
                shapeSpeed = (Moment(time + moment) - shape) * (1 / moment);
                if (motion == Swings.Hit)
                {
                    // The legs run up by themselves, then the last step plants for the jump.
                    float beat = Clock(time), own = p.Airborne ? 1 : beat < -1 ? Smooth((beat + 1.5f) / 0.3f) : 0;
                    if (own > 0) walking = false;
                    shape.FootL = Vector3.Lerp(legs.FootL, shape.FootL, own);
                    shape.FootR = Vector3.Lerp(legs.FootR, shape.FootR, own);
                    shape.ToeL = legs.ToeL + (shape.ToeL - legs.ToeL) * own;
                    shape.ToeR = legs.ToeR + (shape.ToeR - legs.ToeR) * own;
                    shapeSpeed.FootL *= own;
                    shapeSpeed.FootR *= own;
                }
                if (!tossing || jumpServe)
                {
                    // Steer the hand to where the ball is. After the hit it carries on along the same line.
                    if (time <= 0)
                    {
                        reach = near + (under && !jumpServe && p.Pose == Pose.Serve ? new Vector3(0, -0.13f, -0.03f) : new Vector3(0, -0.02f, -0.1f)) - motion.At(0).Right;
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
            if (motion == null) TakeBall(p, near, running, behind, dt, ref shape, ref shapeSpeed, ref speed);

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
            Vector3 handBefore = body.Left, rightBefore = body.Right;
            Chase(ref body, ref bodySpeed, shape, shapeSpeed, speed, dt);
            Chase(ref footL, ref footSpeedL, shape.FootL, shapeSpeed.FootL, footSpeed, dt);
            Chase(ref footR, ref footSpeedR, shape.FootR, shapeSpeed.FootR, footSpeed, dt);
            (body.FootL, body.FootR, bodySpeed.FootL, bodySpeed.FootR) = (footL, footR, footSpeedL, footSpeedR);
            if (walking) Walk(v, shape, dt);
            onFoot = walking;
            if (p.Pose == Pose.ServeReady || p.Pose == Pose.ServeLoad && p.PoseTimer - behind < Match.TossLetGo(p))
            {
                // The ball lies in the left hand until the toss lets go of it.
                body.Left = near - new Vector3(0, 0.12f, 0);
                if (dt > 0) bodySpeed.Left = p.Pose == Pose.ServeReady ? Vector3.Zero : (body.Left - handBefore) / dt;
            }
            if (motion == null)
            {
                TouchBall(near, handBefore, dt);
                // Arms are heavy: however late the ball or the dive comes, they need a moment to get going.
                body.Left = Heavy(handBefore, body.Left, handSpeedL, dt);
                body.Right = Heavy(rightBefore, body.Right, handSpeedR, dt);
            }
            if (dt > 0) (handSpeedL, handSpeedR) = ((body.Left - handBefore) / dt, (body.Right - rightBefore) / dt);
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
            gaze = tilt.HasValue ? Vector3.UnitZ : new Vector3(aside, toBall.Y, ahead);
            fromTilt = tilt.HasValue;
            moodNow = mood;

            Solve(p, dt);
        }

        /// <summary>How far a running player turns away from the ball to run forwards. The head still watches it.</summary>
        static float TurnToRun(Player p, float ballYaw, Mood mood)
        {
            float speed = p.Velocity.Length();
            if (speed < 0.3f) return 0;
            float off = MathF.IEEERemainder(MathF.Atan2(p.Velocity.X, p.Velocity.Y) - ballYaw, 2 * MathF.PI), far = Math.Abs(off);
            float amount = mood == Mood.Playing ? Smooth((speed - 1.9f) / 1.6f) : Smooth((speed - 0.3f) / 0.6f);
            // Back up facing the ball, unless it's a sprint.
            if (mood == Mood.Playing) amount *= 1 - Smooth((far - 1.9f) / 0.7f) * (1 - Smooth((speed - 4) / 1.2f));
            // Square up to the ball in time to play it.
            if (IsReceiving(p)) amount *= p.Receive.Clock >= 0 ? 0 : Smooth((-p.Receive.Clock - 0.4f) / 0.2f);
            return Math.Sign(off) * Math.Min(far, mood == Mood.Playing ? 1.5f : 3.2f) * amount;
        }

        readonly Gait gait = new Gait();
        bool onFoot;                    // whether the gait had the feet a moment ago
        Vector3 goingBefore, push;      // how the player is moving and speeding up, as they see it
        float footYawL, footYawR;       // how far each foot points away from where the body faces
        PlayerStats styleOf;
        /// <summary>How this player walks and runs.</summary>
        public MoveStyle Style { get; private set; } = new MoveStyle();
        public Gait Steps => gait;

        /// <summary>Lets the gait place the feet. The pose only says where they would be when standing still.</summary>
        void Walk(Vector2 velocity, Shape shape, float dt)
        {
            Vector2 facing = Facing, side = new Vector2(facing.Y, -facing.X), middle = new Vector2(place.X, place.Z);
            Vector2 Out(Vector3 foot) => middle + (side * foot.X + facing * foot.Z) * scale;
            Vector3 In(Gait.Foot foot)
            {
                Vector2 at = foot.At - middle;
                return new Vector3(Vector2.Dot(at, side), foot.Height, Vector2.Dot(at, facing)) / scale;
            }
            Vector3 beforeL = body.FootL, beforeR = body.FootR;
            // Someone who was moved to a new spot starts with their feet under them.
            if (onFoot && Vector2.Distance(gait.Left.At, middle) > 1.6f * scale) (onFoot, body) = (false, With(body, shape));
            if (!onFoot) gait.Start(Out(body.FootL), body.FootL.Y * scale, body.ToeL, Out(body.FootR), body.FootR.Y * scale, body.ToeR, yaw);
            gait.Step(velocity, facing, Out(shape.FootL), Out(shape.FootR), yaw, scale, Style, dt);
            body.FootL = In(gait.Left);
            body.FootR = In(gait.Right);
            body.ToeL = gait.Left.Pitch + shape.ToeL * (gait.Left.Planted ? 1 : 0.5f);
            body.ToeR = gait.Right.Pitch + shape.ToeR * (gait.Right.Planted ? 1 : 0.5f);
            footYawL = Math.Clamp(MathF.IEEERemainder(gait.Left.Yaw - yaw, 2 * MathF.PI), -0.7f, 0.7f);
            footYawR = Math.Clamp(MathF.IEEERemainder(gait.Right.Yaw - yaw, 2 * MathF.PI), -0.7f, 0.7f);
            if (dt <= 0) return;
            Vector3 Limit(Vector3 speed) => speed.Length() > 6 ? speed * (6 / speed.Length()) : speed;
            bodySpeed.FootL = Limit((body.FootL - beforeL) / dt);
            bodySpeed.FootR = Limit((body.FootR - beforeR) / dt);

            Shape With(Shape b, Shape feet)
            {
                (b.FootL, b.FootR, b.ToeL, b.ToeR) = (feet.FootL, feet.FootR, 0, 0);
                return b;
            }
        }

        static bool IsReceiving(Player p) =>
            p.Receive.Active && !p.Airborne && (p.Pose == Pose.Ready || p.Pose == Pose.PassArmed || p.Pose == Pose.SetArmed);

        // The pass or set being made. These stay as they were for a moment after it's over, to fade it out.
        float taking, takingSpeed;      // how much of the body it has, from 0 to 1
        float takeClock, takeHold, warned;       // warned: how long the player has seen this ball coming
        bool overhead;
        Vector3 takeSpot, sent;         // where the ball is touched and which way it goes, as the player sees them
        float holding;                  // how firmly the hands follow the ball right now
        float power;                    // 0 for a floating ball, up to 1 for a hard-driven one

        /// <summary>Mixes in a bump or a set, moved to where the ball is coming down.</summary>
        void TakeBall(Player p, Vector3 near, float running, float behind, float dt, ref Shape shape, ref Shape shapeSpeed, ref float speed)
        {
            Receive receive = p.Receive;
            bool on = IsReceiving(p);
            Vector2 facing = Facing;
            Vector3 Local(Vector3 v) => new Vector3(v.X * facing.Y - v.Z * facing.X, v.Y, v.Z * facing.Y + v.X * facing.X);
            warned = on ? warned + dt : 0;
            if (on)
            {
                takeClock = receive.Clock - behind;
                takeHold = receive.HoldSeconds;
                overhead = receive.Overhead;
                power = Math.Clamp((receive.Incoming - 10) / 10, 0, 1);
                if (takeClock <= 0) takeSpot = Local(receive.Spot - place) / scale;
                sent = takeHold > 0 ? Vector3.Normalize(Local(receive.Sent)) : Vector3.UnitY;
            }
            else takeClock += dt;
            float amount = !on ? 0 : takeClock < 0 ? Smooth((takeClock + 0.7f) / 0.3f) : Smooth((0.74f - takeClock) / 0.3f);
            // Someone who has to go straight away finishes the move while running.
            if (takeClock > 0.15f) amount *= 1 - 0.8f * running * Smooth((takeClock - 0.15f) / 0.2f);
            // With little warning, like after a block touch, everything happens faster.
            Chase(ref taking, ref takingSpeed, amount, on && takeClock > -0.25f && takeClock < 0 ? 45 : 26, dt);
            if (taking < 0.002f) return;

            Motion motion = overhead ? Receives.Set : Receives.Bump;
            const float moment = 0.004f, early = 0.012f;
            Shape take = Placed(takeClock + early), takeSpeed = (Placed(takeClock + early + moment) - take) * (1 / moment);

            Shape Placed(float time)
            {
                Shape s = motion.At(time);
                // There's no time to lift a hard-driven ball. The arms stay down and give with it.
                if (!overhead && time > 0) s = Shape.Mix(s, motion.At(0), 0.65f * power * Smooth((0.5f - time) / 0.2f));

                float close = time < 0 ? Smooth((time + 0.45f) / 0.35f) : Smooth(1 - (time - takeHold) / 0.4f);
                Vector3 off = takeSpot - (overhead ? Receives.SetSpot : Receives.BumpSpot);
                off = new Vector3(Math.Clamp(off.X, -0.55f, 0.55f), Math.Clamp(off.Y, -0.5f, 0.25f), Math.Clamp(off.Z, -0.35f, 0.35f)) * close;
                float low = Math.Min(off.Y, 0);
                if (overhead)
                {
                    // Get underneath it.
                    s.Pelvis += new Vector3(off.X * 0.45f, low * 0.5f, off.Z * 0.45f);
                    s.Neck += new Vector3(off.X * 0.75f, low * 0.75f, off.Z * 0.75f);
                }
                else
                {
                    // Reach to the side with the shoulders turned and a wide foot, and sink for a low one.
                    s.Pelvis += new Vector3(off.X * 0.4f, low * 0.4f, off.Z * 0.75f);
                    s.Neck += new Vector3(off.X * 0.6f, low * 0.55f, off.Z * 0.95f);
                    s.Twist += off.X * 0.5f;
                    if (off.X > 0) s.FootR.X += off.X * 0.55f;
                    else s.FootL.X += off.X * 0.55f;
                }
                s.Left += off;
                s.Right += off;
                float meet = time < 0 ? Smooth((time + 0.1f) / 0.1f) : Smooth(1 - (time - takeHold) / 0.12f);
                (Vector3 left, Vector3 right) = HandsFor(takeSpot, s.Neck);
                s.Left = Vector3.Lerp(s.Left, left, meet);
                s.Right = Vector3.Lerp(s.Right, right, meet);

                // Follow the ball out toward the target. A back set arches the back instead.
                float follow = time < 0 ? 0 : Smooth(time / 0.2f) * Smooth((0.65f - time) / 0.3f) * (overhead ? 1 : 1 - 0.7f * power);
                var outward = new Vector3(sent.X, 0, sent.Z) * follow;
                s.Left += outward * (overhead ? 0.3f : 0.12f);
                s.Right += outward * (overhead ? 0.3f : 0.12f);
                s.Neck += outward * 0.12f;
                s.Pelvis += outward * 0.05f;
                return s;
            }

            // The legs keep running until the player gets there.
            float planted = 1 - running;
            Shape legs = shape;
            shape = Shape.Mix(shape, take, taking);
            shapeSpeed = Shape.Mix(shapeSpeed, takeSpeed, taking);
            shape.FootL = Vector3.Lerp(legs.FootL, shape.FootL, planted);
            shape.FootR = Vector3.Lerp(legs.FootR, shape.FootR, planted);
            shape.ToeL = legs.ToeL + (shape.ToeL - legs.ToeL) * planted;
            shape.ToeR = legs.ToeR + (shape.ToeR - legs.ToeR) * planted;
            shapeSpeed.FootL *= planted;
            shapeSpeed.FootR *= planted;
            speed += (42 - speed) * taking * Smooth((takeClock + 0.6f) / 0.4f);
        }

        /// <summary>From the middle of the joined hands to the right one, which is a little lower.</summary>
        static readonly Vector3 Together = new Vector3(0.016f, -0.014f, 0.006f);

        /// <summary>Where the hands go to hold a ball for a set, or to have it land on the forearms for a bump.</summary>
        (Vector3 left, Vector3 right) HandsFor(Vector3 ball, Vector3 neck)
        {
            if (overhead) return (ball + new Vector3(-0.115f, -0.04f, -0.05f), ball + new Vector3(0.115f, -0.04f, -0.05f));
            // A straight line from the shoulders that passes just under the ball.
            Vector3 shoulders = neck - new Vector3(0, 0.05f, 0), to = Vector3.Normalize(ball - shoulders);
            Vector3 above = Vector3.Normalize(Vector3.UnitY - to * to.Y);
            Vector3 hands = shoulders + Vector3.Normalize(ball - above * 0.125f - shoulders) * (armLength - 0.02f);
            return (hands - Together, hands + Together);
        }

        /// <summary>While the ball is on the arms or in the hands, they go exactly where it goes.</summary>
        Vector3 handSpeedL, handSpeedR;

        static Vector3 Heavy(Vector3 from, Vector3 to, Vector3 speed, float dt)
        {
            if (dt <= 0) return to;
            const float most = 5, fastest = 11;
            Vector3 next = (to - from) / dt;
            if (next.Length() > fastest) next *= fastest / next.Length();
            Vector3 change = next - speed;
            if (change.Length() > most) next = speed + change * (most / change.Length());
            return from + next * dt;
        }

        void TouchBall(Vector3 near, Vector3 leftBefore, float dt)
        {
            const float ahead = 0.11f;
            if (taking < 0.3f || takeClock < -ahead || takeClock > takeHold)
            {
                holding = 0;
                return;
            }
            (Vector3 left, Vector3 right) = HandsFor(takeClock < 0 ? takeSpot : near, body.Neck);
            float hold = Smooth(1 + takeClock / ahead) * Smooth((taking - 0.3f) / 0.4f) * Smooth(warned / 0.2f);
            // A ball out of reach isn't chased.
            hold *= Smooth((0.6f - Vector3.Distance(right, body.Right)) / 0.25f);
            // Even in a hurry, arms don't snap into place.
            hold = holding = Math.Min(hold, holding + 14 * dt);
            body.Left = Vector3.Lerp(body.Left, left, hold);
            body.Right = Vector3.Lerp(body.Right, right, hold);
            if (dt <= 0 || takeClock <= 0) return;
            // The hands leave with some of the ball's speed.
            Vector3 speed = (body.Left - leftBefore) / dt;
            if (speed.Length() > 4) speed *= 4 / speed.Length();
            bodySpeed.Left = Vector3.Lerp(bodySpeed.Left, speed, hold);
            bodySpeed.Right = Vector3.Lerp(bodySpeed.Right, speed, hold);
        }

        void Solve(Player p, float dt)
        {
            // Every step moves the hips: they turn with the front leg, drop on the side of the lifted one and rise twice.
            // The shoulders turn the other way.
            float onSand = onFoot ? 1 : 0;
            steps += (onSand * gait.Moving - steps) * Blend(12, dt);
            float run = gait.Running, turned = 2 * MathF.PI * gait.Phase, over = turned - MathF.PI * gait.Contact;
            float ahead = Math.Clamp(goingBefore.Z / Math.Max(goingBefore.Length(), 0.3f), -1, 1) * steps, busy = 1 - 0.7f * taking;
            float hipTurn = MathF.Cos(turned) * (0.1f + 0.1f * run) * Style.Hips * ahead * busy;
            float hipDrop = MathF.Cos(over) * (0.05f + 0.02f * run) * Style.Hips * steps * busy;
            float shoulders = -MathF.Cos(turned) * (0.09f + 0.13f * run) * Style.Shoulders * ahead * busy;
            var shift = new Vector3(-MathF.Cos(over) * (0.022f - 0.01f * run) * Style.Hips * steps * busy,
                MathF.Cos(2 * over) * (0.016f - 0.04f * run * Style.Bounce) * steps * busy, 0);
            Vector3 neckShift = new Vector3(shift.X * 0.3f, shift.Y, 0);
            float chestDrop = 0, real = gait.Natural, part = steps * busy;
            if (real * part > 0)
            {
                // The curves start as the left foot lands, and their sides are toward it.
                float phase = gait.Phase, bob = Strides.Bob.At(phase, run) * (1 + (Style.Bounce - 1) * run), sway = -Strides.Sway.At(phase, run) * Style.Hips;
                hipTurn += (Strides.HipTurn.At(phase, run) * Style.Hips * part - hipTurn) * real;
                hipDrop += (Strides.HipDrop.At(phase, run) * Style.Hips * part - hipDrop) * real;
                shoulders += (Strides.ChestTurn.At(phase, run) * Style.Shoulders * part - shoulders) * real;
                chestDrop = Strides.ChestDrop.At(phase, run) * Style.Shoulders * part * real;
                var recorded = new Vector3(sway, bob, Strides.Surge.At(phase, run)) * part;
                shift = Vector3.Lerp(shift, recorded, real);
                neckShift = Vector3.Lerp(neckShift, recorded + new Vector3(-Strides.NeckSway.At(phase, run), 0, Strides.NeckNod.At(phase, run)) * part, real);
            }
            Vector3 pelvis = body.Pelvis + shift, neck = body.Neck + neckShift;
            Vector3 up = Vector3.Normalize(neck - pelvis);
            Quaternion chest = Facing3(up, Vector3.UnitZ) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, body.Twist + shoulders)
                * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -chestDrop);
            // Hips tilt only part of the way with the back, and turn only part of the way with the shoulders.
            Vector3 hipUp = Vector3.Normalize(Vector3.Lerp(Vector3.UnitY, up, up.Y < 0.5f ? 1 : 0.55f));
            Quaternion hips = Facing3(hipUp, Vector3.UnitZ) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, body.Twist * 0.35f + hipTurn)
                * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -hipDrop);

            Put(Bone.Pelvis, pelvis * scale, hips);
            Attach(Bone.Spine, Bone.Pelvis, Quaternion.Slerp(hips, chest, 0.5f));
            Attach(Bone.Chest, Bone.Spine, chest);
            Quaternion level = Quaternion.CreateFromAxisAngle(Vector3.UnitY, look.X) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -look.Y);
            Attach(Bone.Neck, Bone.Chest, Quaternion.Slerp(chest, level, 0.4f));
            Quaternion head = Quaternion.Slerp(chest, level, 0.9f);
            Attach(Bone.Head, Bone.Neck, head);
            Face.Update(p, moodNow, shouting, gait.Running * steps, fromTilt ? Vector3.UnitZ : Vector3.Transform(gaze, Quaternion.Conjugate(head)), Still, dt);
            Quaternion eyes = head * Quaternion.CreateFromAxisAngle(Vector3.UnitY, Face.Eyes.X) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -Face.Eyes.Y);
            Attach(Bone.EyeL, Bone.Head, eyes);
            Attach(Bone.EyeR, Bone.Head, eyes);

            if (!onFoot)
            {
                footYawL -= footYawL * Blend(12, dt);
                footYawR -= footYawR * Blend(12, dt);
            }
            Leg(Bone.ThighL, body.FootL * scale, body.ToeL, footYawL, -1);
            Leg(Bone.ThighR, body.FootR * scale, body.ToeR, footYawR, 1);

            elbowStep = dt > 0 ? 14 * dt : 7;
            // Arms come after the legs, so that hanging hands can stay out of them.
            Vector3 left = body.Left * scale, right = body.Right * scale;
            Arm(Bone.ClavicleL, Bone.ShoulderL, left, body.HoldL, ref rollL, -1, chest, dt);
            Arm(Bone.ClavicleR, Bone.ShoulderR, right, body.HoldR, ref rollR, 1, chest, dt);
            elbowStep = 0;
            // Swings and passes know where the hands go.
            idle += ((p.Pose == Pose.Ready && !p.Airborne ? 1 : 0) - idle) * Blend(p.Pose == Pose.Ready ? 9 : 25, dt);
            float outL = 0, outR = 0;
            for (int pass = 0; pass < 3 && idle > 0.02f; pass++)
            {
                float moreL = Blocked(-1) * idle, moreR = Blocked(1) * idle;
                (outL, outR) = (outL + moreL, outR + moreR);
                if (moreL > 0) Arm(Bone.ClavicleL, Bone.ShoulderL, left - new Vector3(outL, 0, 0), body.HoldL, ref rollL, -1, chest, 0);
                if (moreR > 0) Arm(Bone.ClavicleR, Bone.ShoulderR, right + new Vector3(outR, 0, 0), body.HoldR, ref rollR, 1, chest, 0);
            }
            // The leg pushes the hand aside, it doesn't kick it.
            if (dt > 0)
            {
                Push(ref asideL, ref asideSpeedL, outL, dt);
                Push(ref asideR, ref asideSpeedR, outR, dt);
                if (asideL != outL) Arm(Bone.ClavicleL, Bone.ShoulderL, left - new Vector3(asideL, 0, 0), body.HoldL, ref rollL, -1, chest, 0);
                if (asideR != outR) Arm(Bone.ClavicleR, Bone.ShoulderR, right + new Vector3(asideR, 0, 0), body.HoldR, ref rollR, 1, chest, 0);
            }
            else (asideL, asideR, asideSpeedL, asideSpeedR) = (outL, outR, 0, 0);
            Clasp(chest, dt);
            Face.Flex(FaceMove.FlexL, Straight(Bone.UpperArmL));
            Face.Flex(FaceMove.FlexR, Straight(Bone.UpperArmR));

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

        float asideL, asideR, asideSpeedL, asideSpeedR;

        static void Push(ref float value, ref float speed, float want, float dt)
        {
            const float most = 4, fastest = 6;
            speed = Math.Clamp(Math.Clamp((want - value) / dt, speed - most, speed + most), -fastest, fastest);
            value += speed * dt;
        }

        /// <summary>How far a hand has to move sideways to be out of the hip and thigh next to it, in metres.</summary>
        float Blocked(int side)
        {
            if (Hips.X <= 0) return 0;
            Vector3 hip = this[side < 0 ? Bone.ThighL : Bone.ThighR], knee = this[side < 0 ? Bone.ShinL : Bone.ShinR];
            // Knees pulled up, like in a jump or a crouch, are somewhere else.
            float tall = hip.Y - knee.Y, upright = Smooth((tall / Vector3.Distance(hip, knee) - 0.5f) / 0.15f), most = 0;
            if (upright <= 0) return 0;
            const float thick = 0.034f;     // half a finger, and a little air
            Bone index = side < 0 ? Bone.IndexL : Bone.IndexR, middle = side < 0 ? Bone.FingersL : Bone.FingersR, last = side < 0 ? Bone.TipsL : Bone.TipsR;
            Bone palm = side < 0 ? Bone.HandL : Bone.HandR, thumb = side < 0 ? Bone.ThumbL : Bone.ThumbR;
            // Bones end before the skin does, so look at the ends of the fingers too.
            Vector3 End(Bone from, Bone bone, float length) => this[bone] + Vector3.Transform(Vector3.Normalize(Rest(bone) - Rest(from)), Rotations[(int)bone]) * (length * scale);
            Out(this[palm]);
            Out(this[thumb]);
            Out(End(palm, thumb, 0.06f));
            Out(this[middle]);
            Out(this[last]);
            Out(End(middle, last, 0.035f));
            for (Bone i = index; i < index + 6; i += 2)
            {
                Out(this[i]);
                Out(this[i + 1]);
                Out(End(i, i + 1, 0.03f));
            }
            return most * upright;

            void Out(Vector3 p)
            {
                float down = (hip.Y - p.Y) / tall, near = Smooth((down + 0.62f) / 0.2f) * Smooth((0.85f - down) / 0.2f);
                Vector3 leg = hip + (knee - hip) * down;
                // A thigh that leans forward is longer from front to back.
                float across = (p.Z - leg.Z) * (tall / Vector3.Distance(hip, knee)) / (Hips.Y + thick);
                if (near <= 0 || Math.Abs(across) >= 1) return;
                float edge = leg.X * side + (Hips.X + thick) * MathF.Cbrt(1 - Math.Abs(across * across * across));
                most = Math.Max(most, (edge - p.X * side) * near);
            }
        }

        /// <summary>How far the wrist is from the shoulder, compared to an arm held straight.</summary>
        float Straight(Bone upper) => Vector3.Distance(this[upper], this[upper + 2])
            / (Vector3.Distance(Rest(upper), Rest(upper + 1)) + Vector3.Distance(Rest(upper + 1), Rest(upper + 2)));

        void Put(Bone bone, Vector3 position, Quaternion rotation)
        {
            Positions[(int)bone] = position;
            Rotations[(int)bone] = rotation;
        }

        /// <summary>Puts a bone where its parent carries it.</summary>
        void Attach(Bone bone, Bone parent, Quaternion rotation) =>
            Put(bone, this[parent] + Vector3.Transform(Rest(bone) - Rest(parent), Rotations[(int)parent]), rotation);

        float joined;                   // how far the hands are together

        /// <summary>
        /// Bent wrists and arms that stop just short leave a gap between hands that should be joined,
        /// so see where they ended up and aim both at the point in between.
        /// </summary>
        void Clasp(Quaternion chest, float dt)
        {
            float join = Smooth((0.2f - Vector3.Distance(body.Left, body.Right)) / 0.14f);
            // Hands find each other and let go gradually.
            if (dt > 0) join = Math.Clamp(join, joined - 8 * dt, joined + 14 * dt);
            joined = join;
            if (join <= 0) return;
            // Hands that a leg pushed aside keep that while they come together.
            Vector3 left = body.Left * scale - new Vector3(asideL * (1 - join), 0, 0), right = body.Right * scale + new Vector3(asideR * (1 - join), 0, 0);
            for (int pass = 0; pass < 3; pass++)
            {
                Vector3 l = this[Bone.FingersL], r = this[Bone.FingersR], middle = (l + r) / 2;
                left += (middle - Joint * scale - l) * join;
                right += (middle + Joint * scale - r) * join;
                Arm(Bone.ClavicleL, Bone.ShoulderL, left, body.HoldL, ref rollL, -1, chest, 0);
                Arm(Bone.ClavicleR, Bone.ShoulderR, right, body.HoldR, ref rollR, 1, chest, 0);
            }
        }

        /// <summary>From the middle of the joined hands to the knuckles of the right one.</summary>
        static readonly Vector3 Joint = new Vector3(0.027f, -0.012f, 0.004f);

        Vector3 elbowL, elbowR;
        float elbowStep;                // how far elbows may still turn in this step, in radians

        /// <summary>Where an elbow points, on its way from one side of the arm to another.</summary>
        static Vector3 Swing(Vector3 from, Vector3 to, Vector3 arm, float most)
        {
            from -= arm * Vector3.Dot(from, arm);
            Vector3 flat = to - arm * Vector3.Dot(to, arm);
            if (from.Length() < 0.05f) return to;
            from = Vector3.Normalize(from);
            // With the elbow nearly in line with the arm there is no clear side, so it hardly turns.
            float clear = Smooth(flat.Length() / Math.Max(to.Length(), 0.001f) / 0.4f);
            float angle = MathF.Atan2(Vector3.Dot(arm, Vector3.Cross(from, flat)), Vector3.Dot(from, flat));
            most *= clear;
            return Vector3.Transform(from, Quaternion.CreateFromAxisAngle(arm, Math.Clamp(angle, -most, most)));
        }

        void Arm(Bone clavicle, Bone extra, Vector3 hand, Hold hold, ref float roll, int side, Quaternion chest, float dt)
        {
            Bone upper = clavicle + 1, fore = clavicle + 2, palm = clavicle + 3, fingers = clavicle + 4;
            Bone shoulder = extra, wrist = extra + 1, tips = extra + 2;
            // The shoulder rises as the hand goes overhead, and comes forward as the hand reaches forward.
            Attach(clavicle, Bone.Chest, chest);
            Attach(upper, clavicle, chest);
            // Hands go around the shoulder, in front of it, and not through it.
            float inside = 1 - Vector3.Distance(hand, this[upper]) / (0.26f * scale);
            if (inside > 0) hand += Vector3.Transform(new Vector3(0, 0, 0.3f * scale * inside * inside), chest);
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
            // An elbow swings around to its new side. Without this it would flip there when the hand passes the shoulder.
            ref Vector3 elbowSide = ref side < 0 ? ref elbowL : ref elbowR;
            pole = Swing(elbowSide, pole, Vector3.Normalize(hand - this[upper]), elbowStep);
            Bend(this[upper], hand, upperLength, foreLength + palmLength, pole, out Vector3 elbow, out Vector3 end, out Vector3 point);
            elbowSide = point;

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

        void Leg(Bone thigh, Vector3 foot, float toe, float yaw, int side)
        {
            Bone shin = thigh + 1, ankleBone = thigh + 2;
            Attach(thigh, Bone.Pelvis, Quaternion.Identity);
            yaw += Style.ToeOut * side;
            // A foot tips over its ball when the heel comes up, and over the heel when the toes do.
            float tip = (toe > 0 ? 0.13f : -0.05f) * scale, cos = MathF.Cos(toe), sin = MathF.Sin(toe);
            float forward = tip * (1 - cos) + ankle * sin, rise = tip * sin + ankle * cos;
            foot += new Vector3(MathF.Sin(yaw) * forward, rise, MathF.Cos(yaw) * forward);
            Bend(this[thigh], foot, Vector3.Distance(Rest(thigh), Rest(shin)), Vector3.Distance(Rest(shin), Rest(ankleBone)),
                new Vector3(0.1f * side + 0.7f * yaw, 0, 1), out Vector3 knee, out Vector3 end, out Vector3 point);
            Vector3 front = Vector3.UnitZ;
            Rotations[(int)thigh] = Turn(Rest(shin) - Rest(thigh), front, knee - this[thigh], point);
            Put(shin, knee, Turn(Rest(ankleBone) - Rest(shin), front, end - knee, point));
            // The toes point down as the heel lifts.
            Put(ankleBone, end, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, toe));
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
