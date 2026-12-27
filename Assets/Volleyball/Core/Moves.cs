using System;

namespace Volleyball.Core
{
    public enum SetKind { High, Quick, Shoot }
    public enum HitKind { Hard, Roll, Cut, Poke }

    /// <summary>One card per type of set. Change the numbers here to change how a set plays.</summary>
    [Serializable]
    public class SetMove
    {
        public string Name;
        /// <summary>Top of the ball's flight in meters. Lower is faster.</summary>
        public float Apex;
        /// <summary>How far from the net the ball comes down.</summary>
        public float NetDistance;
        /// <summary>Size of the timing window. Below 1 is harder.</summary>
        public float Window;
        /// <summary>How much a miss spreads. Above 1 is riskier.</summary>
        public float Scatter;
    }

    /// <summary>One card per type of hit.</summary>
    [Serializable]
    public class HitMove
    {
        public string Name;
        /// <summary>Ball speed in meters per second. 0 means the player's own hitting power sets it.</summary>
        public float Speed;
        /// <summary>Room the ball leaves above the net.</summary>
        public float Clearance;
        public float Window;
        public float Scatter;
        /// <summary>Landing distance past the net with the stick centered, and how much the stick changes it.</summary>
        public float Depth, DepthRange;
        /// <summary>Needs no timing, but can never be better than Good.</summary>
        public bool AutoTimed;
    }

    public static class Moves
    {
        static readonly SetMove[] Sets =
        {
            new SetMove { Name = "High set", Apex = 5.2f, NetDistance = 1.1f, Window = 1f, Scatter = 1f },
            new SetMove { Name = "Quick set", Apex = 4.0f, NetDistance = 0.9f, Window = 0.8f, Scatter = 0.9f },
            new SetMove { Name = "Shoot set", Apex = 4.0f, NetDistance = 1.0f, Window = 0.7f, Scatter = 1.2f },
        };

        static readonly HitMove[] Hits =
        {
            new HitMove { Name = "Hard hit", Speed = 0, Clearance = 0.1f, Window = 1f, Scatter = 1f, Depth = 5f, DepthRange = 2.3f },
            new HitMove { Name = "Roll shot", Speed = 9.5f, Clearance = 0.82f, Window = 1.1f, Scatter = 0.8f, Depth = 5.8f, DepthRange = 1.6f },
            new HitMove { Name = "Cut shot", Speed = 7f, Clearance = 0.35f, Window = 0.75f, Scatter = 1.1f, Depth = 2.7f, DepthRange = 0.6f },
            new HitMove { Name = "Poke", Speed = 7f, Clearance = 0.82f, Window = 1f, Scatter = 0.6f, Depth = 2.6f, DepthRange = 0.8f, AutoTimed = true },
        };

        public static SetMove Get(SetKind kind) => Sets[(int)kind];
        public static HitMove Get(HitKind kind) => Hits[(int)kind];
    }
}
