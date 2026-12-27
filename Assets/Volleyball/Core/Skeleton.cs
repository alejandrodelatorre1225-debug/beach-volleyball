using System;
using System.Numerics;

namespace Volleyball.Core
{
    public enum Joint
    {
        Pelvis, Neck, Head,
        ShoulderL, ElbowL, HandL, ShoulderR, ElbowR, HandR,
        HipL, KneeL, FootL, HipR, KneeR, FootR
    }

    /// <summary>
    /// Works out joint positions for the stand-in players. Real animations replace this later.
    /// Local space is X right, Y up, Z forward.
    /// </summary>
    public class Skeleton
    {
        public readonly Vector3[] Joints = new Vector3[15];

        Vector3 pelvis = new Vector3(0, 0.92f, 0), neck = new Vector3(0, 1.48f, 0.08f);
        Vector3 handL = new Vector3(-0.3f, 1f, 0.35f), handR = new Vector3(0.3f, 1f, 0.35f);
        Vector3 footL = new Vector3(-0.18f, 0.08f, 0), footR = new Vector3(0.18f, 0.08f, 0);
        Vector2 facing;
        float stride;

        public Vector2 Facing => facing;

        public void Update(Player p, Vector3 ball, float dt)
        {
            float net = -Court.Side(p.Team);
            var want = new Vector2(ball.X - p.Position.X, ball.Z - p.Position.Z);
            bool faceNet = p.Pose == Pose.AttackLoad || p.Pose == Pose.Swing || p.Pose == Pose.Block || p.Pose == Pose.ServeLoad;
            if (faceNet || want.Length() < 0.5f) want = new Vector2(0, net);
            if (p.Pose == Pose.Dive && p.Velocity.Length() > 0.5f) want = p.Velocity;
            if (facing == Vector2.Zero) facing = new Vector2(0, net);
            facing += (Vector2.Normalize(want) - facing) * Blend(10, dt);
            facing = facing.Length() < 0.05f ? new Vector2(0, net) : Vector2.Normalize(facing);

            Vector3 wantPelvis = new Vector3(0, 0.92f, 0), wantNeck = new Vector3(0, 1.46f, 0.12f);
            Vector3 left = new Vector3(-0.3f, 1f, 0.35f), right = new Vector3(0.3f, 1f, 0.35f);
            float speed = 14;
            switch (p.Pose)
            {
                case Pose.PassArmed:
                    wantPelvis = new Vector3(0, 0.78f, -0.05f);
                    wantNeck = new Vector3(0, 1.3f, 0.2f);
                    left = new Vector3(-0.04f, 0.88f, 0.62f);
                    right = new Vector3(0.04f, 0.88f, 0.62f);
                    break;
                case Pose.SetArmed:
                    wantNeck = new Vector3(0, 1.5f, 0);
                    left = new Vector3(-0.13f, 2.05f, 0.18f);
                    right = new Vector3(0.13f, 2.05f, 0.18f);
                    break;
                case Pose.AttackLoad:
                    if (p.Airborne)
                    {
                        wantPelvis = new Vector3(0, 0.98f, 0.05f);
                        wantNeck = new Vector3(0, 1.54f, -0.05f);
                        left = new Vector3(-0.2f, 2.1f, 0.25f);
                        right = new Vector3(0.35f, 1.85f, -0.3f);
                    }
                    else
                    {
                        left = new Vector3(-0.3f, 0.95f, -0.4f);
                        right = new Vector3(0.3f, 0.95f, -0.4f);
                    }
                    break;
                case Pose.ServeLoad:
                    wantNeck = new Vector3(0, 1.52f, -0.03f);
                    left = new Vector3(-0.1f, 2f, 0.25f);
                    right = new Vector3(0.38f, 1.75f, -0.3f);
                    break;
                case Pose.Swing:
                    speed = 30;
                    wantNeck = new Vector3(0, 1.48f, 0.15f);
                    left = new Vector3(-0.3f, 1.15f, 0.2f);
                    right = p.PoseTimer < 0.09f ? new Vector3(0.18f, 2.3f, 0.2f) : new Vector3(0.05f, 1.15f, 0.5f);
                    break;
                case Pose.Block:
                    speed = 22;
                    wantPelvis = new Vector3(0, 0.98f, 0);
                    wantNeck = new Vector3(0, 1.55f, 0.03f);
                    left = new Vector3(-0.2f, 2.35f, 0.2f);
                    right = new Vector3(0.2f, 2.35f, 0.2f);
                    break;
                case Pose.Dive:
                    speed = 18;
                    wantPelvis = new Vector3(0, 0.32f, 0.2f);
                    wantNeck = new Vector3(0, 0.42f, 0.75f);
                    left = new Vector3(-0.06f, 0.3f, 1.4f);
                    right = new Vector3(0.06f, 0.3f, 1.4f);
                    break;
            }

            // Feet
            var v = new Vector2(p.Velocity.X, p.Velocity.Y);
            float running = Math.Min(1, v.Length() / 3f);
            stride += v.Length() * dt * 2.6f;
            float along = Vector2.Dot(v, facing), across = Vector2.Dot(v, new Vector2(facing.Y, -facing.X));
            Vector3 travel = v.Length() > 0.1f ? new Vector3(across, 0, along) / v.Length() : Vector3.Zero;
            float swing = MathF.Sin(stride), lift = MathF.Cos(stride);
            Vector3 stepL = travel * swing * 0.38f * running, stepR = -stepL;
            stepL.Y = Math.Max(0, lift) * 0.22f * running;
            stepR.Y = Math.Max(0, -lift) * 0.22f * running;
            Vector3 wantFootL = new Vector3(-0.2f, 0.08f, 0) + stepL, wantFootR = new Vector3(0.2f, 0.08f, 0) + stepR;
            if (p.Airborne)
            {
                wantFootL = new Vector3(-0.15f, 0.2f, -0.25f);
                wantFootR = new Vector3(0.15f, 0.12f, -0.12f);
            }
            else if (p.Pose == Pose.Dive)
            {
                wantFootL = new Vector3(-0.16f, 0.12f, -0.6f);
                wantFootR = new Vector3(0.16f, 0.12f, -0.6f);
            }
            else if (p.Pose == Pose.Ready && running > 0.3f)
            {
                left += new Vector3(0, 0.1f, -swing * 0.3f * running);
                right += new Vector3(0, 0.1f, swing * 0.3f * running);
            }

            float b = Blend(speed, dt);
            pelvis += (wantPelvis - pelvis) * b;
            neck += (wantNeck - neck) * b;
            handL += (left - handL) * b;
            handR += (right - handR) * b;
            float f = Blend(25, dt);
            footL += (wantFootL - footL) * f;
            footR += (wantFootR - footR) * f;

            Solve(p);
        }

        void Solve(Player p)
        {
            float scale = p.Stats.HeightMeters / 1.92f;
            Vector3 spine = Vector3.Normalize(neck - pelvis);
            Vector3 chest = neck - spine * 0.06f;
            Vector3 shoulderL = chest + new Vector3(-0.22f, 0, 0), shoulderR = chest + new Vector3(0.22f, 0, 0);
            Vector3 hipL = pelvis + new Vector3(-0.11f, 0, 0), hipR = pelvis + new Vector3(0.11f, 0, 0);

            Set(Joint.Pelvis, pelvis);
            Set(Joint.Neck, neck);
            Set(Joint.Head, neck + spine * 0.24f);
            Limb(Joint.ShoulderL, shoulderL, handL, 0.36f, 0.4f, new Vector3(-0.6f, -0.6f, -0.3f));
            Limb(Joint.ShoulderR, shoulderR, handR, 0.36f, 0.4f, new Vector3(0.6f, -0.6f, -0.3f));
            Limb(Joint.HipL, hipL, footL, 0.46f, 0.46f, new Vector3(-0.1f, 0, 1));
            Limb(Joint.HipR, hipR, footR, 0.46f, 0.46f, new Vector3(0.1f, 0, 1));

            var forward = new Vector3(facing.X, 0, facing.Y);
            var rightward = new Vector3(facing.Y, 0, -facing.X);
            for (int i = 0; i < Joints.Length; i++)
            {
                Vector3 local = Joints[i] * scale;
                Joints[i] = p.Position + rightward * local.X + new Vector3(0, local.Y, 0) + forward * local.Z;
            }
        }

        void Set(Joint j, Vector3 v) => Joints[(int)j] = v;

        /// <summary>Bends an arm or leg so its end reaches the target, with the middle joint toward the pole.</summary>
        void Limb(Joint first, Vector3 root, Vector3 end, float upper, float lower, Vector3 pole)
        {
            Vector3 to = end - root;
            float length = Math.Clamp(to.Length(), 0.05f, (upper + lower) * 0.999f);
            Vector3 direction = Vector3.Normalize(to);
            end = root + direction * length;
            float along = (upper * upper - lower * lower + length * length) / (2 * length);
            float sideways = MathF.Sqrt(Math.Max(0, upper * upper - along * along));
            Vector3 bend = pole - direction * Vector3.Dot(pole, direction);
            bend = bend.Length() < 0.001f ? Vector3.UnitZ : Vector3.Normalize(bend);
            Set(first, root);
            Set(first + 1, root + direction * along + bend * sideways);
            Set(first + 2, end);
        }

        static float Blend(float speed, float dt) => 1 - MathF.Exp(-speed * dt);
    }
}
