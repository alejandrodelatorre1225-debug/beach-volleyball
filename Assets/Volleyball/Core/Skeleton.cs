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
        ThighL, ShinL, FootL, ThighR, ShinR, FootR
    }

    /// <summary>
    /// Animates a player in code. Each pose says where the hips, chest, hands and feet should be, the body
    /// moves smoothly toward it, and the arms and legs bend to reach. Bone lengths come from the player's model.
    /// Local space is X right, Y up, Z forward. Poses are written for a 1.92 m player and scaled.
    /// </summary>
    public class Skeleton
    {
        public const int Count = 21;
        const float PoseHeight = 1.92f;

        /// <summary>World position of each bone's start.</summary>
        public readonly Vector3[] Positions = new Vector3[Count];
        /// <summary>World turn of each bone from the way it points in the model file.</summary>
        public readonly Quaternion[] Rotations = new Quaternion[Count];

        readonly Vector3[] rest;
        readonly float scale;
        readonly float ankle;

        // Where the body is now. It chases the pose.
        Vector3 pelvis = new Vector3(0, 0.9f, 0), neck = new Vector3(0, 1.46f, 0.1f);
        Vector3 handL = new Vector3(-0.3f, 1f, 0.35f), handR = new Vector3(0.3f, 1f, 0.35f);
        Vector3 footL = new Vector3(-0.2f, 0, 0), footR = new Vector3(0.2f, 0, 0);
        Vector2 facing;
        Vector2 look;               // head turn and tilt, radians
        float stride, clock;
        float elbowsOut = 0.6f, twist, wristL, wristR, curl = 0.35f, toeL, toeR;

        public Vector2 Facing => facing;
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
            }
            return bones;
        }

        Vector3 Rest(Bone bone) => rest[(int)bone];

        public void Update(Player p, Vector3 ball, float dt, Mood mood = Mood.Playing)
        {
            float net = -Court.Side(p.Team);
            var want = new Vector2(ball.X - p.Position.X, ball.Z - p.Position.Z);
            bool faceNet = p.Pose == Pose.AttackLoad || p.Pose == Pose.Swing || p.Pose == Pose.Block || p.Pose == Pose.ServeLoad;
            if (faceNet || want.Length() < 0.5f) want = new Vector2(0, net);
            if (p.Pose == Pose.Dive && p.Velocity.Length() > 0.5f) want = p.Velocity;
            if (facing == Vector2.Zero) facing = new Vector2(0, net);
            facing += (Vector2.Normalize(want) - facing) * Blend(10, dt);
            facing = facing.Length() < 0.05f ? new Vector2(0, net) : Vector2.Normalize(facing);
            clock += dt;

            // A ready stance: knees bent, weight forward, hands in front.
            float breath = MathF.Sin(clock * 2.4f + p.Id * 1.7f) * 0.008f;
            Vector3 wantPelvis = new Vector3(0, 0.88f + breath, -0.05f), wantNeck = new Vector3(0, 1.42f + breath, 0.13f);
            Vector3 left = new Vector3(-0.17f, 1.06f + breath, 0.47f), right = new Vector3(0.17f, 1.02f + breath, 0.49f);
            float speed = 14, wantTwist = 0, wantWristL = 0, wantWristR = 0, wantCurl = 0.45f, stance = 0.23f, wantElbowsOut = p.Pose == Pose.Ready ? 0.22f : 0.6f;
            if (p.Pose == Pose.Ready && mood != Mood.Playing)
            {
                // Between rallies: stand up straight, throw the arms up, or drop the head.
                speed = 7;
                wantPelvis = new Vector3(0.02f, 0.96f + breath, 0);
                wantNeck = new Vector3(0, 1.54f + breath, 0.01f);
                left = new Vector3(-0.29f, 0.86f + breath, 0.07f);
                right = new Vector3(0.29f, 0.86f + breath, 0.07f);
                stance = 0.16f;
                if (mood == Mood.Happy)
                {
                    float pump = MathF.Sin(clock * 9 + p.Id * 2) * 0.07f;
                    left = new Vector3(-0.33f, 1.98f + pump, 0.12f);
                    right = new Vector3(0.33f, 1.98f - pump, 0.12f);
                    wantCurl = 1.1f;
                    wantElbowsOut = 0.6f;
                }
                else if (mood == Mood.Sad)
                {
                    wantPelvis = new Vector3(0, 0.93f + breath, -0.05f);
                    wantNeck = new Vector3(0, 1.47f + breath, 0.13f);
                }
            }
            switch (p.Pose)
            {
                case Pose.PassArmed:
                    wantPelvis = new Vector3(0, 0.74f, -0.14f);
                    wantNeck = new Vector3(0, 1.24f, 0.17f);
                    left = new Vector3(-0.035f, 0.86f, 0.66f);
                    right = new Vector3(0.035f, 0.86f, 0.66f);
                    wantWristL = wantWristR = -0.5f;
                    wantCurl = 0.8f;
                    stance = 0.3f;
                    break;
                case Pose.SetArmed:
                    wantPelvis = new Vector3(0, 0.9f, 0);
                    wantNeck = new Vector3(0, 1.5f, -0.01f);
                    left = new Vector3(-0.12f, 1.98f, 0.17f);
                    right = new Vector3(0.12f, 1.98f, 0.17f);
                    wantWristL = wantWristR = -0.6f;
                    wantCurl = 0.3f;
                    break;
                case Pose.AttackLoad:
                    if (p.Airborne)
                    {
                        wantPelvis = new Vector3(0, 0.98f, 0.07f);
                        wantNeck = new Vector3(0, 1.54f, -0.06f);
                        left = new Vector3(-0.16f, 2.08f, 0.3f);
                        right = new Vector3(0.36f, 1.78f, -0.26f);
                        wantTwist = 0.6f;
                        wantWristR = -0.4f;
                        wantCurl = 0.15f;
                    }
                    else
                    {
                        wantPelvis = new Vector3(0, 0.78f, -0.06f);
                        wantNeck = new Vector3(0, 1.28f, 0.2f);
                        left = new Vector3(-0.32f, 0.9f, -0.42f);
                        right = new Vector3(0.32f, 0.9f, -0.42f);
                    }
                    break;
                case Pose.ServeLoad:
                    wantPelvis = new Vector3(0, 0.94f, 0);
                    wantNeck = new Vector3(0, 1.52f, -0.05f);
                    left = new Vector3(-0.1f, 1.95f, 0.32f);
                    right = new Vector3(0.38f, 1.7f, -0.28f);
                    wantTwist = 0.5f;
                    wantCurl = 0.15f;
                    break;
                case Pose.Swing:
                    speed = 30;
                    wantPelvis = new Vector3(0, 0.95f, -0.05f);
                    wantNeck = new Vector3(0, 1.48f, 0.17f);
                    left = new Vector3(-0.34f, 1.0f, 0.24f);
                    bool contact = p.PoseTimer < 0.09f;
                    right = contact ? new Vector3(0.16f, 2.3f, 0.22f) : new Vector3(-0.02f, 1.08f, 0.45f);
                    wantTwist = contact ? -0.1f : -0.5f;
                    wantWristR = contact ? 0.1f : 0.7f;
                    wantCurl = 0.1f;
                    break;
                case Pose.Block:
                    speed = 22;
                    wantPelvis = new Vector3(0, 0.98f, -0.03f);
                    wantNeck = new Vector3(0, 1.55f, 0.02f);
                    left = new Vector3(-0.17f, 2.36f, 0.2f);
                    right = new Vector3(0.17f, 2.36f, 0.2f);
                    wantWristL = wantWristR = 0.35f;
                    wantCurl = 0.05f;
                    break;
                case Pose.Dive:
                    speed = 18;
                    wantPelvis = new Vector3(0, 0.24f, 0.15f);
                    wantNeck = new Vector3(0, 0.36f, 0.72f);
                    left = new Vector3(-0.06f, 0.16f, 1.42f);
                    right = new Vector3(0.06f, 0.16f, 1.42f);
                    break;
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
                left = Vector3.Lerp(left, new Vector3(-0.27f, 1.08f + 0.1f * -swing, 0.12f - 0.3f * swing), running);
                right = Vector3.Lerp(right, new Vector3(0.27f, 1.08f + 0.1f * swing, 0.12f + 0.3f * swing), running);
                wantTwist = -0.18f * swing * running * Math.Sign(along);
                wantCurl = 0.8f;
            }

            float b = Blend(speed, dt);
            pelvis += (wantPelvis - pelvis) * b;
            neck += (wantNeck - neck) * b;
            handL += (left - handL) * b;
            handR += (right - handR) * b;
            twist += (wantTwist - twist) * b;
            wristL += (wantWristL - wristL) * b;
            wristR += (wantWristR - wristR) * b;
            curl += (wantCurl - curl) * b;
            elbowsOut += (wantElbowsOut - elbowsOut) * b;
            float f = Blend(25, dt);
            footL += (wantFootL - footL) * f;
            footR += (wantFootR - footR) * f;
            toeL += (wantToeL - toeL) * f;
            toeR += (wantToeR - toeR) * f;

            // Eyes on the ball.
            Vector3 toBall = ball - (p.Position + new Vector3(0, neck.Y * scale + 0.15f, 0));
            float ahead = toBall.Z * facing.Y + toBall.X * facing.X, aside = toBall.X * facing.Y - toBall.Z * facing.X;
            float flat = MathF.Sqrt(ahead * ahead + aside * aside);
            var wantLook = flat < 0.3f && toBall.Y < 0.3f ? Vector2.Zero : new Vector2(
                Math.Clamp(MathF.Atan2(aside, Math.Max(ahead, 0.05f)), -1.1f, 1.1f),
                Math.Clamp(MathF.Atan2(toBall.Y, flat), -0.6f, 0.8f));
            if (mood == Mood.Sad) wantLook = new Vector2(0, -0.5f);
            look += (wantLook - look) * Blend(9, dt);

            Solve(p);
        }

        void Solve(Player p)
        {
            Vector3 up = Vector3.Normalize(neck - pelvis);
            Quaternion chest = Facing3(up, Vector3.UnitZ) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, twist);
            // Hips tilt only part of the way with the back, and turn only part of the way with the shoulders.
            Vector3 hipUp = Vector3.Normalize(Vector3.Lerp(Vector3.UnitY, up, up.Y < 0.5f ? 1 : 0.55f));
            Quaternion hips = Facing3(hipUp, Vector3.UnitZ) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, twist * 0.35f);

            Put(Bone.Pelvis, pelvis * scale, hips);
            Attach(Bone.Spine, Bone.Pelvis, Quaternion.Slerp(hips, chest, 0.5f));
            Attach(Bone.Chest, Bone.Spine, chest);
            Quaternion level = Quaternion.CreateFromAxisAngle(Vector3.UnitY, look.X) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -look.Y);
            Attach(Bone.Neck, Bone.Chest, Quaternion.Slerp(chest, level, 0.4f));
            Attach(Bone.Head, Bone.Neck, Quaternion.Slerp(chest, level, 0.9f));

            Arm(Bone.ClavicleL, handL * scale, wristL, -1, chest);
            Arm(Bone.ClavicleR, handR * scale, wristR, 1, chest);
            Leg(Bone.ThighL, footL * scale, toeL, -1);
            Leg(Bone.ThighR, footR * scale, toeR, 1);

            // Getting up from a dive can push a knee into the sand, so lift the body just enough.
            float sink = Math.Max(0, 0.06f * scale - Math.Min(this[Bone.ShinL].Y, this[Bone.ShinR].Y));
            for (int i = 0; i < Count; i++) Positions[i].Y += sink;

            // Turn the whole body the way the player faces and put it on the court.
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(facing.X, facing.Y));
            for (int i = 0; i < Count; i++)
            {
                Positions[i] = p.Position + Vector3.Transform(Positions[i], turn);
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

        void Arm(Bone clavicle, Vector3 hand, float wrist, int side, Quaternion chest)
        {
            Bone upper = clavicle + 1, fore = clavicle + 2, palm = clavicle + 3, fingers = clavicle + 4;
            // The shoulder rises as the hand goes overhead.
            Attach(clavicle, Bone.Chest, chest);
            Attach(upper, clavicle, chest);
            Vector3 reach = Vector3.Normalize(hand - this[upper]);
            float raise = Math.Clamp(Vector3.Dot(reach, Vector3.Transform(Vector3.UnitY, chest)), 0, 1) * 0.45f;
            Rotations[(int)clavicle] = chest * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, raise * side);
            Attach(upper, clavicle, chest);

            float upperLength = Vector3.Distance(Rest(upper), Rest(fore));
            float foreLength = Vector3.Distance(Rest(fore), Rest(palm)), palmLength = Vector3.Distance(Rest(palm), Rest(fingers));
            // Elbows point out and down. Lying flat they only point out, so they don't dig into the sand.
            var pole = pelvis.Y < 0.5f ? new Vector3(side, 0.3f, 0) : new Vector3(elbowsOut * side, -0.6f, -0.3f);
            Bend(this[upper], hand, upperLength, foreLength + palmLength, pole, out Vector3 elbow, out Vector3 end, out Vector3 point);

            Vector3 back = -Vector3.UnitZ;
            Quaternion upperTurn = Turn(Rest(fore) - Rest(upper), back, elbow - this[upper], point);
            Quaternion foreTurn = Turn(Rest(palm) - Rest(fore), back, end - elbow, point);
            Rotations[(int)upper] = upperTurn;
            Put(fore, elbow, foreTurn);
            // The wrist and fingers bend around the axis that runs across the palm.
            Vector3 across = Vector3.Normalize(Vector3.Cross(Rest(palm) - Rest(fore), new Vector3(0, -1, 0)));
            Quaternion palmTurn = foreTurn * Quaternion.CreateFromAxisAngle(across, wrist);
            Attach(palm, fore, palmTurn);
            Attach(fingers, palm, palmTurn * Quaternion.CreateFromAxisAngle(across, curl));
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

        static float Blend(float speed, float dt) => 1 - MathF.Exp(-speed * dt);
    }
}
