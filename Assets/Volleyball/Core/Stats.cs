using System;

namespace Volleyball.Core
{
    /// <summary>Ratings from 0 to 99, like a sports game. Every rating changes something in play.</summary>
    [Serializable]
    public class PlayerStats
    {
        public string Name = "Player";
        public float HeightMeters = 1.92f;
        /// <summary>From -1 (slim) to 1 (strong). Only changes how they move, not how well they play.</summary>
        public float Build;
        public bool Woman;
        public int Speed = 75;     // lateral movement
        public int Jump = 75;      // spike and block height
        public int Power = 75;     // hit and serve speed
        public int Accuracy = 75;  // how close hits and serves land to the aim point
        public int Passing = 75;   // control on the first touch
        public int Setting = 75;   // control on the second touch
        public int Defense = 75;   // dig reach
        public int Blocking = 75;  // block width and strength

        static float N(int rating) => Math.Clamp(rating, 0, 99) / 99f;
        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        public float MaxSpeed => Lerp(3f, 6.6f, N(Speed));
        public float Acceleration => Lerp(14f, 28f, N(Speed));
        public float JumpHeight => Lerp(0.45f, 1.1f, N(Jump));
        public float StandingReach => HeightMeters * 1.29f;
        public float SpikeHeight => StandingReach + JumpHeight - 0.1f;
        public float SpikeSpeed => Lerp(14f, 28f, N(Power));
        public float ServeSpeed => Lerp(12f, 19f, N(Power));
        /// <summary>How much spin a serve gets, from 0 to 1.</summary>
        public float Topspin => Math.Clamp((Power - 40) / 59f, 0, 1);
        public float HitScatter => Lerp(2.6f, 0.4f, N(Accuracy));
        public float PassScatter => Lerp(3.4f, 0.4f, N(Passing));
        public float SetScatter => Lerp(2.4f, 0.2f, N(Setting));
        /// <summary>How far a dive carries the player across the sand.</summary>
        public float DiveDistance => Lerp(0.5f, 1.8f, N(Defense));
        /// <summary>How much hard hits spoil a pass. Lower is better.</summary>
        public float HardHitPenalty => Lerp(0.3f, 0.1f, N(Defense));
        public float BlockHalfWidth => Lerp(0.25f, 0.5f, N(Blocking));
        public float BlockStrength => N(Blocking);

        /// <summary>A jump serve takes legs, and a skyball takes touch.</summary>
        public const int JumpServeNeeds = 75, SkyServeNeeds = 82;
        public bool Can(ServeKind serve) => serve == ServeKind.Standing || (serve == ServeKind.Jump ? Jump >= JumpServeNeeds : Accuracy >= SkyServeNeeds);

        /// <summary>Better skill gives a wider timing window.</summary>
        public static float WindowScale(int rating) => Lerp(0.75f, 1.3f, N(rating));
    }

    public enum ServeKind { Standing, Jump, Sky }

    public enum Grade { Perfect, Good, Okay, Bad }

    public static class Timing
    {
        public const float PerfectWindow = 0.05f;
        public const float GoodWindow = 0.11f;
        public const float OkayWindow = 0.2f;

        /// <param name="error">Seconds from the ideal moment. Negative is early.</param>
        public static Grade Judge(float error, float windowScale)
        {
            float e = Math.Abs(error) / windowScale;
            if (e <= PerfectWindow) return Grade.Perfect;
            if (e <= GoodWindow) return Grade.Good;
            return e <= OkayWindow ? Grade.Okay : Grade.Bad;
        }

        public static float ScatterFactor(Grade g)
        {
            switch (g)
            {
                case Grade.Perfect: return 0.35f;
                case Grade.Good: return 0.8f;
                case Grade.Okay: return 1.5f;
                default: return 2.6f;
            }
        }

        public static float PowerFactor(Grade g)
        {
            switch (g)
            {
                case Grade.Perfect: return 1f;
                case Grade.Good: return 0.92f;
                case Grade.Okay: return 0.8f;
                default: return 0.62f;
            }
        }

        public static Grade Worse(Grade g) => g == Grade.Bad ? Grade.Bad : g + 1;
    }
}
