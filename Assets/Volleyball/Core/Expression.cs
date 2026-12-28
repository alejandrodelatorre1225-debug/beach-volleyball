using System;
using System.Numerics;

namespace Volleyball.Core
{
    /// <summary>What a face and the arms can do, in the order the model files use. See MOVES in Tools/Players/build_players.py.</summary>
    public enum FaceMove { Blink, Wide, BrowsUp, BrowsDown, Smile, Open, Grit, Frown, FlexL, FlexR }

    /// <summary>Works out what a player's face is doing: effort in a hit, joy after a point, and blinking in between.</summary>
    public class Expression
    {
        public const int Count = 10;

        /// <summary>How much of each FaceMove shows, from 0 to 1.</summary>
        public readonly float[] Amounts = new float[Count];
        /// <summary>Which way the eyes turn away from where the head points, in radians: to the side, and up.</summary>
        public Vector2 Eyes { get; private set; }

        readonly float[] want = new float[Count];
        float clock, blinkIn = 1.5f, blink = 1, glanceIn;
        Vector2 glance;
        uint seed;

        float Random()
        {
            if (seed == 0) seed = 2463534242;
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            return seed % 10007 / 10007f;
        }

        float this[FaceMove move] { set => want[(int)move] = value; }

        /// <param name="shouting">For a celebration that is more of a roar than a smile.</param>
        /// <param name="effort">How fast the player is running, from 0 to 1.</param>
        /// <param name="toBall">Where the eyes would like to look, seen from the head: X is right, Y up and Z ahead.</param>
        public void Update(Player p, Mood mood, bool shouting, float effort, Vector3 toBall, bool still, float dt)
        {
            if (seed == 0) seed = 7919u * (uint)(p.Id + 1) + 13;
            clock += dt;
            Array.Clear(want, 0, Count);
            bool busy = false;
            float breath = 0.5f + 0.5f * MathF.Sin(clock * 5);
            if (mood == Mood.Happy)
            {
                float shout = 0.5f + 0.5f * MathF.Sin(clock * 4.2f + p.Id * 2);
                if (shouting) (this[FaceMove.Open], this[FaceMove.BrowsDown], this[FaceMove.Grit]) = (0.35f + 0.5f * shout, 0.7f, 0.45f);
                else (this[FaceMove.Smile], this[FaceMove.Open], this[FaceMove.BrowsUp]) = (0.95f, 0.12f + 0.4f * shout * shout, 0.35f);
            }
            else if (mood == Mood.Sad) (this[FaceMove.Frown], this[FaceMove.BrowsUp], this[FaceMove.Open]) = (0.75f, 0.2f, 0.06f * breath);
            else if (mood == Mood.Relaxed) (this[FaceMove.Smile], this[FaceMove.BrowsUp]) = (0.22f, 0.08f);
            else
            {
                // Watching closely, and breathing through the mouth when running.
                (this[FaceMove.BrowsDown], this[FaceMove.Open]) = (0.2f + 0.15f * effort, effort * (0.10f + 0.14f * breath));
                switch (p.Pose)
                {
                    case Pose.AttackLoad:
                    case Pose.ServeLoad:
                        (this[FaceMove.BrowsDown], this[FaceMove.Wide], this[FaceMove.Open]) = (0.35f, 0.35f, 0.12f);
                        break;
                    case Pose.Swing:
                    case Pose.Serve:
                        busy = p.PoseTimer < 0.1f;
                        float hit = p.PoseTimer < 0.25f ? 1 : Math.Max(0, 1 - (p.PoseTimer - 0.25f) * 3);
                        (this[FaceMove.Grit], this[FaceMove.BrowsDown], this[FaceMove.Open]) = (0.85f * hit, 0.3f + 0.6f * hit, 0.14f * hit);
                        break;
                    case Pose.Dive:
                        (this[FaceMove.Open], this[FaceMove.Grit], this[FaceMove.BrowsDown]) = (0.3f, 0.6f, 0.6f);
                        break;
                    case Pose.Block:
                        (this[FaceMove.Grit], this[FaceMove.Wide], this[FaceMove.BrowsUp]) = (0.4f, 0.7f, 0.4f);
                        break;
                    default:
                        if (!p.Receive.Active) break;
                        busy = p.Receive.Clock > -0.25f && p.Receive.Clock < 0.1f;
                        if (p.Receive.Overhead) (this[FaceMove.BrowsUp], this[FaceMove.Open]) = (0.55f, 0.16f);
                        else (this[FaceMove.BrowsDown], this[FaceMove.Wide], this[FaceMove.Open]) = (0.45f, 0.3f, 0.1f);
                        break;
                }
            }

            // Eyes get to the ball before the head does, and are never perfectly still.
            glanceIn -= dt;
            if (glanceIn < 0)
            {
                glanceIn = 0.35f + 1.3f * Random();
                float far = mood == Mood.Playing ? 0.02f : 0.06f;
                glance = new Vector2(Random() - 0.5f, Random() - 0.5f) * 2 * far;
            }
            Vector2 look = still ? Vector2.Zero : glance;
            float flat = MathF.Sqrt(toBall.X * toBall.X + toBall.Z * toBall.Z);
            if (toBall.Z > 0.1f * flat && flat > 0.2f)
                look += new Vector2(Math.Clamp(MathF.Atan2(toBall.X, toBall.Z), -0.42f, 0.42f), Math.Clamp(MathF.Atan2(toBall.Y, flat), -0.32f, 0.28f));
            Eyes += (look - Eyes) * (1 - MathF.Exp(-32 * dt));

            blinkIn -= dt;
            if (blinkIn < 0 && !busy)
            {
                blinkIn = Random() < 0.12f ? 0.28f : 1.6f + 3.6f * Random();
                blink = 0;
            }
            blink = Math.Min(1, blink + dt / 0.19f);
            float shut = MathF.Sin(MathF.PI * MathF.Pow(blink, 0.7f));

            float toward = 1 - MathF.Exp(-(mood == Mood.Playing ? 16 : 8) * dt);
            for (int i = (int)FaceMove.Wide; i < (int)FaceMove.FlexL; i++) Amounts[i] += (want[i] - Amounts[i]) * toward;
            // The lids go with the eyes when they look down.
            Amounts[(int)FaceMove.Blink] = Math.Max(Math.Min(1, shut * 1.15f), Math.Max(0, -Eyes.Y) * 0.9f);
        }

        /// <summary>A bent arm bulges.</summary>
        /// <param name="reach">From the shoulder to the wrist, compared to a straight arm.</param>
        public void Flex(FaceMove arm, float reach) => Amounts[(int)arm] = Math.Clamp((0.93f - reach) / 0.45f, 0, 1);
    }
}
