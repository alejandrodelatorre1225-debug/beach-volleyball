using System.Numerics;

namespace Volleyball.Core
{
    /// <summary>What a person or the computer is pressing for one player on one tick.</summary>
    public struct PlayerInput
    {
        /// <summary>X is court left/right, Y is court length. Both are in world directions, from -1 to 1.</summary>
        public Vector2 Move;
        /// <summary>Shot aim. X is world left/right. Y is depth: -1 is short and 1 is deep.</summary>
        public Vector2 Aim;
        public bool PassPressed;
        /// <summary>Hold to load up a hit or serve, and release to swing.</summary>
        public bool AttackHeld;
        /// <summary>Dives the way the stick points, or toward the ball if it is centered.</summary>
        public bool DivePressed;
        /// <summary>Makes a set low and fast. With the aim to one side, it goes out to that sideline.</summary>
        public bool QuickSet;
        public HitKind Hit;
    }

    public enum Pose { Ready, PassArmed, SetArmed, AttackLoad, Swing, Block, Dive, ServeReady, ServeLoad, Serve }

    public class Player
    {
        public readonly int Id;
        public readonly int Team;
        public readonly PlayerStats Stats;

        public Vector3 Position;          // Y is height above the sand
        public Vector2 Velocity;          // X, Z
        public float VerticalSpeed;
        public Pose Pose;
        public float Recovery;            // seconds before this player can act or run again
        /// <summary>Seconds in this pose. In a hit or a serve it counts from the moment the ball is touched, so it's negative before that.</summary>
        public float PoseTimer;
        /// <summary>How long before the hit this player leaves the sand.</summary>
        public float JumpSeconds { get; internal set; }
        /// <summary>From 0 to 1 as a ball that this player should pass or set comes close.</summary>
        public float Expecting { get; internal set; }
        public bool ExpectingSet { get; internal set; }

        internal bool PassArmed;
        internal float PassPressTime;
        internal bool AttackLoading;
        internal bool AttackReleased;
        internal float AttackReleaseTime;
        internal HitKind Hit;
        internal bool QuickSet;
        internal float DiveTime;
        internal bool WasAttackHeld;
        internal bool BlockUsed;
        internal Vector3 PositionBefore;

        public bool Airborne => Position.Y > 0.001f || VerticalSpeed > 0;
        public bool IsLoadingAttack => AttackLoading;
        public bool IsWaitingToPass => PassArmed;
        /// <summary>True while sliding through a dive, when the player can still dig the ball.</summary>
        public bool IsDiving => DiveTime > 0;

        public Player(int id, int team, PlayerStats stats)
        {
            Id = id;
            Team = team;
            Stats = stats;
        }

        /// <summary>Where the player was a moment ago, up to one step of the match.</summary>
        public Vector3 At(float secondsAgo) => Match.Between(PositionBefore, Position, secondsAgo);

        internal void ClearActions()
        {
            DiveTime = 0;
            PassArmed = AttackLoading = AttackReleased = BlockUsed = false;
            if (Pose != Pose.Dive) Pose = Pose.Ready;
        }
    }
}
