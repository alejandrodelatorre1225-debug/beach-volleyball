using System;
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
        /// <summary>Before a serve: 1 picks the next kind of serve this player can do, and -1 the one before.</summary>
        public int NextServe;
    }

    public enum Pose { Ready, PassArmed, SetArmed, AttackLoad, Swing, Block, Dive, ServeReady, ServeLoad, Serve }

    /// <summary>One pass or set, so the body can get ready for it, take the ball and follow through.</summary>
    public class Receive
    {
        const float Nothing = -9;

        /// <summary>Seconds since the ball was touched. Negative before that.</summary>
        public float Clock { get; internal set; } = Nothing;
        /// <summary>True for a set with the hands above the head, and false for a bump on the forearms.</summary>
        public bool Overhead { get; internal set; }
        /// <summary>Where the ball is touched.</summary>
        public Vector3 Spot { get; internal set; }
        /// <summary>Which way the player turns for it, along the court.</summary>
        public Vector2 Facing { get; internal set; }
        /// <summary>How long the ball stays on the arms or in the hands.</summary>
        public float HoldSeconds { get; internal set; }
        /// <summary>How fast the ball comes in, and how it leaves.</summary>
        public float Incoming { get; internal set; }
        public Vector3 Sent { get; internal set; }

        public bool Active => Clock > Nothing;
        /// <summary>True once the ball has been touched.</summary>
        internal bool Done;

        internal void Clear()
        {
            Clock = Nothing;
            Done = false;
        }
    }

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
        /// <summary>The pass or set this player is about to make, is making or has just made.</summary>
        public readonly Receive Receive = new Receive();

        /// <summary>The serve this player picked. They keep it until they pick another.</summary>
        public ServeKind Serve { get; internal set; }

        /// <summary>True while this player waits at the net to block, with the ball on the other side.</summary>
        public bool Guarding { get; internal set; }
        /// <summary>From 0 to 1 as the hit they might block gets close.</summary>
        public float GuardLoad { get; internal set; }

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
        /// <summary>True while sliding through a dive, when the player can still dig the ball.</summary>
        public bool IsDiving => DiveTime > 0;
        /// <summary>The way the last dive went. The player lies along it until they get up.</summary>
        public Vector2 DiveWay { get; internal set; } = Vector2.UnitY;
        public bool Lying => Pose == Pose.Dive;

        /// <summary>The part of this player's body that is nearest to a spot on the sand. Someone lying down reaches from their feet to their head.</summary>
        public Vector2 Nearest(Vector2 spot)
        {
            var middle = new Vector2(Position.X, Position.Z);
            return Lying ? middle + DiveWay * Math.Clamp(Vector2.Dot(spot - middle, DiveWay), -0.6f, 1.0f) : middle;
        }

        /// <summary>How far apart two players' bodies are, and the way from the first to the second.</summary>
        public static Vector2 Between(Player a, Player b)
        {
            Vector2 middle = new Vector2(b.Position.X, b.Position.Z), near = a.Nearest(middle);
            return b.Nearest(near) - near;
        }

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
