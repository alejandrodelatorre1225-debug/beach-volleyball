using System;
using System.Numerics;

namespace Volleyball.Core
{
    /// <summary>
    /// Plays one player using the same inputs a person has. It also moves a person's teammate into position,
    /// and helps a person run to the ball.
    /// </summary>
    public class ComputerPlayer
    {
        readonly Match match;
        readonly Player me;
        readonly Random random;
        /// <summary>1 is sharp and 0 is sloppy. Below 0 is sloppier still.</summary>
        public float Skill = 0.6f;

        int plannedTouch = -1;
        float timingError;
        float reaction;
        Vector2 aim;
        HitKind hit;
        bool quickSet;
        bool attackPlan;
        float serveWait;
        ServeKind serve;
        float blockGuess;
        bool fooledByQuickSet;

        /// <summary>Set this to always use one serve, if the player can.</summary>
        public ServeKind? OnlyServe;
        /// <summary>Set this for a serve timing of its own: how many seconds off it usually is. Left empty, it follows Skill.</summary>
        public float? ServeSpread;

        /// <summary>Set this to choose who plays at the net on defense. Left empty, the better blocker does.</summary>
        public bool? AtNet;
        bool Blocks => AtNet ?? IsBlocker(me);

        public Player Player => me;

        public ComputerPlayer(Match match, Player player, int seed)
        {
            this.match = match;
            me = player;
            random = new Random(seed);
        }

        public PlayerInput Think()
        {
            if (match.Phase == Phase.Serving) return ThinkServe();
            serveWait = 0;
            var input = new PlayerInput();
            if (match.Phase != Phase.Rally) return input;

            if (plannedTouch != match.TouchCount) Plan();
            if (match.Time - match.LastTouchTime < reaction) return input;

            input.Move = PositionMove();
            input.Aim = aim;
            input.Hit = hit;
            input.QuickSet = quickSet;

            if (match.BallComingTo(me.Team))
            {
                if (ShouldPlayBall(me) && !IsGoingOut()) PlayBall(ref input);
            }
            else
            {
                TryBlock(ref input);
            }
            return input;
        }

        /// <summary>Where this player should run right now, as a stick direction.</summary>
        public Vector2 PositionMove()
        {
            Vector2 spot = Destination();
            bool mine = match.BallComingTo(me.Team) ? ShouldPlayBall(me) : Blocks;
            if (!mine) return MakeRoom(spot);
            Vector2 to = new Vector2(spot.X - me.Position.X, spot.Y - me.Position.Z);
            float distance = to.Length();
            if (distance < 0.08f) return Vector2.Zero;
            // Ease off over the last stretch so the player stops on the spot.
            return to / distance * Math.Min(1f, distance / 0.6f);
        }

        /// <summary>Runs to a spot, but leaves the teammate room and goes around them instead of through them.</summary>
        Vector2 MakeRoom(Vector2 spot)
        {
            const float room = 1.4f;
            Player mate = match.Teammate(me);
            Vector2 here = new Vector2(me.Position.X, me.Position.Z), there = mate.Nearest(here);
            // Where the teammate is about to play the ball also needs to stay free.
            if (match.BallComingTo(me.Team) && ShouldPlayBall(mate)) spot = Clear(spot, InterceptSpot(mate), room);
            Vector2 to = Clear(spot, there, room) - here;
            float distance = to.Length();
            Vector2 move = distance < 0.08f ? Vector2.Zero : to / distance * Math.Min(1f, distance / 0.6f);

            Vector2 away = here - there;
            float gap = away.Length();
            if (gap > room || gap < 0.01f) return move;
            away /= gap;
            float close = 1 - gap / room, into = -Vector2.Dot(move, away);
            if (into > 0)
            {
                // Turn the part that runs at the teammate into a step around them, on the side that is already nearer.
                var around = new Vector2(-away.Y, away.X);
                float turn = Vector2.Dot(move, around) >= 0 ? 1 : -1;
                move += (away + around * turn) * into * Math.Min(1, close * 2);
            }
            move += away * close * 0.8f;
            return move.Length() > 1 ? Vector2.Normalize(move) : move;
        }

        /// <summary>Moves a spot straight away from a point until it is far enough from it.</summary>
        static Vector2 Clear(Vector2 spot, Vector2 from, float room)
        {
            Vector2 away = spot - from;
            float distance = away.Length();
            if (distance >= room) return spot;
            return from + (distance > 0.05f ? away / distance : new Vector2(spot.X >= 0 ? -1 : 1, 0)) * room;
        }

        /// <summary>True if this player, not the teammate, should take the next touch.</summary>
        public bool ShouldPlayBall(Player p)
        {
            Player mate = match.Teammate(p);
            if (!match.CanTouch(p)) return false;
            if (!match.CanTouch(mate)) return true;
            Vector2 spot = InterceptSpot(p);
            float mine = DistanceTo(p, spot) / p.Stats.MaxSpeed + p.Recovery;
            float theirs = DistanceTo(mate, spot) / mate.Stats.MaxSpeed + mate.Recovery;
            return mine < theirs || (mine == theirs && p.Id < mate.Id);
        }

        void Plan()
        {
            plannedTouch = match.TouchCount;
            timingError = Gaussian() * (0.03f + 0.13f * (1 - Skill));
            bool ownTouch = match.LastTouchTeam == me.Team;
            reaction = ownTouch ? 0.08f : 0.12f + 0.16f * (1 - Skill) + 0.05f * (float)random.NextDouble();
            aim = PickOpenSpot();
            hit = PickHit();
            quickSet = PickQuickSet();
            fooledByQuickSet = match.LastTouch == Touch.Set && match.Ball.ApexHeight < 4.4f && random.NextDouble() < 0.7 - 0.4 * Skill;
            if (match.Touches[me.Team] == 1)
            {
                // Set to the side the hitter is already on. A centered aim follows the hitter.
                bool shoot = quickSet && random.NextDouble() < 0.5;
                aim = new Vector2(shoot ? Math.Sign(match.Teammate(me).Position.X + 0.01f) : 0, 0);
            }
            blockGuess = Gaussian() * (0.25f + 0.6f * (1 - Skill));
            attackPlan = match.Touches[me.Team] >= 2
                || (match.Touches[me.Team] == 1 && random.NextDouble() < 0.04);
        }

        PlayerInput ThinkServe()
        {
            var input = new PlayerInput();
            plannedTouch = -1;
            if (match.Server != me) return input;
            if (serveWait == 0)
            {
                timingError = Gaussian() * (ServeSpread ?? 0.02f + 0.08f * (1 - Skill));
                aim = new Vector2(Range(-0.8f, 0.8f), Range(-0.2f, 0.7f));
                // Sharp players go for more, but not every time.
                double pick = random.NextDouble();
                serve = Skill > 0.5f && pick < 0.45 && me.Stats.Can(ServeKind.Jump) ? ServeKind.Jump
                    : Skill > 0.5f && pick > 0.9 && me.Stats.Can(ServeKind.Sky) ? ServeKind.Sky : ServeKind.Standing;
                if (OnlyServe.HasValue && me.Stats.Can(OnlyServe.Value)) serve = OnlyServe.Value;
            }
            input.NextServe = me.Pose == Pose.ServeReady && me.Serve != serve ? 1 : 0;
            serveWait += Match.TickSeconds;
            input.Aim = aim;
            float releaseAt = Match.ServeSweetSpot + timingError / Match.MeterSeconds(me.Serve);
            input.AttackHeld = serveWait > 1f && match.ServeMeter < releaseAt;
            return input;
        }

        void PlayBall(ref PlayerInput input)
        {
            Vector2 spot = InterceptSpot(me);
            float attackTime = match.TimeToAttack(me);
            bool canHit = attackPlan
                && match.Ball.ApexHeight > Court.NetTop + 0.3f
                && !float.IsNaN(attackTime)
                && Math.Abs(match.Ball.At(Math.Max(0, attackTime)).Z) < 4.5f;

            if (me.IsLoadingAttack || (canHit && attackTime > 0.1f))
            {
                input.AttackHeld = attackTime < 0.9f && attackTime > -timingError;
                return;
            }

            float time = match.TimeToPass(me);
            if (attackPlan && match.Touches[me.Team] < 2) attackPlan = false;
            if (float.IsNaN(time)) return;
            if (NeedsDive()) { input.DivePressed = true; return; }
            bool close = DistanceTo(me, spot) < 1f + me.Stats.MaxSpeed * Math.Max(0, time);
            input.PassPressed = close && time <= Math.Max(0.02f, -timingError);
        }

        /// <summary>True when running won't get there but a dive will.</summary>
        bool NeedsDive()
        {
            // One dive is enough. Two would land on top of each other.
            if (match.Teammate(me).IsDiving) return false;
            float floor = match.Ball.TimeToFallTo(0.4f);
            if (float.IsNaN(floor) || floor <= 0.05f || floor > 0.38f) return false;
            Vector3 at = match.Ball.At(floor);
            float distance = DistanceTo(me, new Vector2(at.X, at.Z));
            // A sloppy player misjudges whether it's reachable.
            float reach = me.Stats.DiveDistance + 0.75f + timingError * 2f;
            return distance > 0.9f + me.Stats.MaxSpeed * floor * 0.5f && distance < reach;
        }

        HitKind PickHit()
        {
            double roll = random.NextDouble();
            float touch = me.Stats.Accuracy / 99f, power = me.Stats.Power / 99f;
            double cut = 0.02 + 0.1 * touch, poke = 0.05, rolled = 0.22 - 0.12 * power;
            if (roll < cut) return HitKind.Cut;
            if (roll < cut + poke) return HitKind.Poke;
            return roll < cut + poke + rolled ? HitKind.Roll : HitKind.Hard;
        }

        /// <summary>Good setters speed up the offense, but only off a clean pass.</summary>
        bool PickQuickSet()
        {
            bool cleanPass = match.LastTouch == Touch.Pass && Math.Abs(match.Ball.At(Math.Max(0, Safe(match.TimeToPass(me)))).Z) < 3.5f;
            return cleanPass && random.NextDouble() < 0.05 + 0.35 * me.Stats.Setting / 99f;
        }

        static float Safe(float t) => float.IsNaN(t) ? 0 : t;

        void TryBlock(ref PlayerInput input)
        {
            if (fooledByQuickSet || !Blocks || Math.Abs(me.Position.Z) > 1.5f) return;
            foreach (Player p in match.Players)
            {
                if (p.Team == me.Team || !p.IsLoadingAttack) continue;
                float t = match.TimeToAttack(p);
                input.AttackHeld = t < 0.22f + timingError && t > -0.1f;
            }
        }

        Vector2 Destination()
        {
            float side = Court.Side(me.Team);
            if (match.BallComingTo(me.Team))
            {
                if (ShouldPlayBall(me)) return InterceptSpot(me);
                // After passing, get ready to hit. After setting, cover next to the hitter.
                if (match.Touches[me.Team] >= 2)
                {
                    // On their own side of the hitter's run-up, never across it.
                    Player hitter = match.Teammate(me);
                    float lane = InterceptSpot(hitter).X, way = me.Position.X >= Math.Min(lane, hitter.Position.X) + Math.Abs(lane - hitter.Position.X) * 0.5f ? 1 : -1;
                    if (Math.Abs(lane + way * 1.9f) > 3.7f) way = -way;
                    return new Vector2(lane + way * 1.9f, side * 3.5f);
                }
                if (match.Touches[me.Team] == 1)
                    return new Vector2(me.Position.X >= 0 ? 2.3f : -2.3f, side * 3.6f);
                return new Vector2(me.Id % 2 == 0 ? -1.5f : 1.5f, side * 3.2f);
            }

            bool theyAttack = match.Touches[1 - me.Team] >= 1;
            Vector2 threat = ThreatSpot();
            if (Blocks)
                return theyAttack
                    ? new Vector2(Math.Clamp(threat.X * 0.95f + blockGuess, -3.6f, 3.6f), side * 0.6f)
                    : new Vector2(0, side * 2f);
            // The defender takes the side of the court the block leaves open.
            return new Vector2(Math.Clamp(-threat.X * 0.35f, -2f, 2f), side * 5.2f);
        }

        /// <summary>The better blocker plays at the net on defense.</summary>
        public bool IsBlocker(Player p)
        {
            Player mate = match.Teammate(p);
            int difference = p.Stats.Blocking + p.Stats.Jump - mate.Stats.Blocking - mate.Stats.Jump;
            return difference > 0 || (difference == 0 && p.Id < mate.Id);
        }

        Vector2 ThreatSpot()
        {
            float t = match.Ball.TimeToFallTo(3f);
            Vector3 at = float.IsNaN(t) || t < 0 ? match.Ball.Position : match.Ball.At(t);
            return new Vector2(at.X, at.Z);
        }

        /// <summary>Where to stand to play the ball next.</summary>
        Vector2 InterceptSpot(Player p)
        {
            float side = Court.Side(p.Team);
            float t;
            // Behind the ball, so it comes down in front: far enough for the forearms, or over the forehead for a set.
            float back = match.Touches[p.Team] == 0 ? 0.65f : 0.2f;
            if (match.Touches[p.Team] == 2)
            {
                // Wait a short run-up behind the hit until it's time to go.
                t = match.TimeToAttack(p);
                back = !float.IsNaN(t) && t > 0.8f ? 2f : 0.35f;
                if (float.IsNaN(t) || t < 0) t = match.TimeToPass(p);
            }
            else
            {
                t = match.TimeToPass(p);
            }
            Vector3 at = match.Ball.At(float.IsNaN(t) ? 0 : Math.Max(0, t));
            // A passer or setter stands behind the ball the way they're turned.
            if (match.Touches[p.Team] < 2 && p.Receive.Active) return new Vector2(at.X, at.Z) - p.Receive.Facing * back;
            return new Vector2(at.X, at.Z + side * back);
        }

        bool IsGoingOut()
        {
            if (match.LastTouchTeam == me.Team) return false;
            float t = match.Ball.TimeToFallTo(Ball.Radius);
            if (float.IsNaN(t)) return false;
            Vector3 at = match.Ball.At(t);
            return Math.Abs(at.X) > Court.HalfWidth + 0.35f || Math.Abs(at.Z) > Court.HalfLength + 0.35f;
        }

        Vector2 PickOpenSpot()
        {
            Vector2 best = Vector2.Zero;
            float bestOpen = -1;
            for (int i = 0; i < 4; i++)
            {
                var candidate = new Vector2(Range(-0.9f, 0.9f), Range(-0.6f, 0.75f));
                Vector3 spot = Match.AimPoint(me.Team, candidate);
                float open = float.MaxValue;
                for (int j = 0; j < 2; j++)
                    open = Math.Min(open, DistanceTo(match.TeamPlayer(1 - me.Team, j), new Vector2(spot.X, spot.Z)));
                if (open <= bestOpen) continue;
                bestOpen = open;
                best = candidate;
            }
            return best;
        }

        static float DistanceTo(Player p, Vector2 spot) =>
            Vector2.Distance(new Vector2(p.Position.X, p.Position.Z), spot);

        float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        float Gaussian()
        {
            double u = 1 - random.NextDouble(), v = random.NextDouble();
            return (float)(Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v));
        }
    }
}
