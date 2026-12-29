using System;
using System.Collections.Generic;
using System.Numerics;

namespace Volleyball.Core
{
    public enum Phase { Serving, Rally, PointOver, MatchOver }
    public enum Touch { Serve, Pass, Set, FreeBall, Spike, SoftShot, Block }
    public enum PointReason { LandedIn, Out }

    public struct TouchEvent
    {
        public Touch Touch;
        /// <summary>Name of the move, such as "Quick set".</summary>
        public string Move;
        public Grade Grade;
        public Player Player;
        /// <summary>Seconds from the ideal moment. Negative is early.</summary>
        public float Error;
    }

    /// <summary>
    /// The rules and physics of a 2v2 beach rally. It does not use Unity, so it can be tested on its own.
    /// Call Step with one input per player at a fixed rate.
    /// </summary>
    public class Match
    {
        public const float TickSeconds = 1f / 120f;
        public const float ServeMeterSeconds = 1.0f;
        public const float ServeSweetSpot = 0.8f;
        /// <summary>From letting go of the serve button to touching the ball.</summary>
        public const float ServeSwingSeconds = 0.16f;
        const float ServeTop = 0.76f;           // when the toss is at its highest
        const float PoseHeight = 1.92f;
        const float PassHeight = 0.9f;
        const float SetTarget = 2.1f;           // how high a pass comes down for the setter
        const float SetHoldSeconds = 0.11f;     // how long the fingers cushion the ball
        const float PassHoldSeconds = 0.035f;
        const float FollowThroughSeconds = 0.75f;
        const float ArmReach = 0.95f;
        const float DiveArmReach = 0.85f;
        const float DiveSeconds = 0.4f;
        const float DiveHeight = 0.6f;
        const float HardHitSpeed = 14f;
        const float HitReach = 1.05f;
        const float PassArmSeconds = 0.55f;
        const float LateHitSeconds = 0.18f;

        public readonly Player[] Players;
        public readonly Ball Ball = new Ball();
        public readonly int[] Score = new int[2];
        public Phase Phase { get; private set; }
        public float Time { get; private set; }
        public int ServingTeam { get; private set; }
        public Player Server { get; private set; }
        public int[] Touches { get; } = new int[2];
        public Player LastToucher { get; private set; }
        public Touch LastTouch { get; private set; }
        public int LastTouchTeam { get; private set; }
        public float LastTouchTime { get; private set; }
        /// <summary>Goes up on every touch, so other code can tell when the ball changed direction.</summary>
        public int TouchCount { get; private set; }
        public int PointWinner { get; private set; }
        public PointReason PointReason { get; private set; }
        public float ServeMeter { get; private set; }
        public int RallyTouches { get; private set; }

        public event Action<TouchEvent> Touched;
        public event Action PointEnded;
        public event Action MatchEnded;

        public int PointsToWin { get; }
        /// <summary>The team that has won, or -1 while the match is still going.</summary>
        public int Winner { get; private set; } = -1;
        /// <summary>True when the next point can win the match for either team.</summary>
        public bool MatchPoint => PointsToWin > 0 && Winner < 0 && (WinsWith(0, 1) || WinsWith(1, 1));

        readonly Random random;
        readonly int[] nextServer = new int[2];
        float phaseTimer;
        bool crossedOutside;
        Vector3 ballBefore;
        Grade serveGrade;
        float serveError;
        Vector2 serveAim;
        bool serveReleased;
        float serveTrouble;             // how much harder this serve is to pass than a plain one
        Vector3 serveFrom;              // where the server stood when the toss began
        float held, holdFor;            // the moment the ball rests on someone's arms or hands
        Vector3 holdSpot, holdIn;

        /// <param name="stats">Four players: two for team 0, then two for team 1.</param>
        /// <param name="pointsToWin">Points a team needs, with a lead of two. 0 plays forever.</param>
        public Match(IReadOnlyList<PlayerStats> stats, int seed, int pointsToWin = 0)
        {
            PointsToWin = pointsToWin;
            if (stats.Count != 4) throw new ArgumentException("A 2v2 match needs four players.", nameof(stats));
            random = new Random(seed);
            Players = new Player[4];
            for (int i = 0; i < 4; i++) Players[i] = new Player(i, i / 2, stats[i]);
            StartServe(0);
        }

        public Player Teammate(Player p) => Players[p.Id ^ 1];
        public Player TeamPlayer(int team, int index) => Players[team * 2 + index];

        /// <summary>A player can't touch the ball twice in a row, except right after a block.</summary>
        public bool CanTouch(Player p) =>
            Phase == Phase.Rally && Touches[p.Team] < 3 && (LastToucher != p || LastTouch == Touch.Block);

        /// <summary>True if the ball will come down on this team's side.</summary>
        public bool BallComingTo(int team)
        {
            if (Phase != Phase.Rally) return false;
            float t = Ball.TimeToFallTo(PassHeight);
            float z = float.IsNaN(t) || t < 0 ? Ball.Position.Z : Ball.At(t).Z;
            return Court.TeamAt(z) == team;
        }

        public float PassContactHeight(Player p) => Touches[p.Team] == 1 ? SetHeight(p) : PassHeight;

        /// <summary>A setter takes the ball just in front of the forehead.</summary>
        static float SetHeight(Player p) => p.Stats.HeightMeters * 1.04f;

        /// <summary>Seconds until the best moment to press pass. Negative once it has gone by.</summary>
        public float TimeToPass(Player p)
        {
            float t = Ball.TimeToFallTo(PassContactHeight(p));
            // A low ball never reaches setting height, so it is played as a pass.
            return float.IsNaN(t) ? Ball.TimeToFallTo(PassHeight) : t;
        }

        /// <summary>Height where this player would hit the current ball.</summary>
        public float AttackHeight(Player p) =>
            Math.Max(1.7f, Math.Min(p.Stats.SpikeHeight, Ball.ApexHeight - 0.05f));

        /// <summary>Seconds until the best moment to release a hit.</summary>
        public float TimeToAttack(Player p)
        {
            // Once the ball is below the jump, judge against the full height so a late swing still counts as late.
            float full = Ball.TimeToFallTo(p.Stats.SpikeHeight);
            return float.IsNaN(full) ? Ball.TimeToFallTo(AttackHeight(p)) : full;
        }

        /// <summary>Where the ball was a moment ago, up to one step of the match.</summary>
        public Vector3 BallAt(float secondsAgo) => Between(ballBefore, Ball.Position, secondsAgo);

        internal static Vector3 Between(Vector3 before, Vector3 now, float secondsAgo)
        {
            // Someone who was moved to a new spot doesn't slide there.
            if (secondsAgo <= 0 || Vector3.DistanceSquared(before, now) > 0.5f) return now;
            return Vector3.Lerp(now, before, Math.Min(1, secondsAgo / TickSeconds));
        }

        public void Step(PlayerInput[] inputs)
        {
            ballBefore = Ball.Position;
            foreach (Player p in Players) p.PositionBefore = p.Position;
            const float dt = TickSeconds;
            Time += dt;
            phaseTimer += dt;

            foreach (Player p in Players) Move(p, inputs[p.Id], dt);
            if (Phase != Phase.Serving)
                for (int team = 0; team < 2; team++) KeepApart(TeamPlayer(team, 0), TeamPlayer(team, 1), dt);

            switch (Phase)
            {
                case Phase.Serving:
                    StepServe(inputs[Server.Id], dt);
                    break;
                case Phase.Rally:
                    foreach (Player p in Players)
                    {
                        if (Phase != Phase.Rally) break;
                        Act(p, inputs[p.Id]);
                    }
                    MoveBall(dt);
                    break;
                case Phase.PointOver:
                    if (Ball.Position.Y > Ball.Radius) Ball.Step(dt);
                    if (Ball.Position.Y < Ball.Radius) Ball.Position.Y = Ball.Radius;
                    if (phaseTimer <= 2.2f) break;
                    if (Winner < 0)
                    {
                        StartServe(PointWinner);
                        break;
                    }
                    Phase = Phase.MatchOver;
                    MatchEnded?.Invoke();
                    break;
            }

            foreach (Player p in Players)
            {
                p.WasAttackHeld = inputs[p.Id].AttackHeld;
                Expect(p, inputs[p.Id], dt);
                Guard(p);
            }
        }

        /// <summary>Works out if this player is waiting at the net to block. During a serve that's the server's teammate.</summary>
        void Guard(Player p)
        {
            bool theirs = Phase == Phase.Serving ? p.Team == Server.Team && p != Server
                : Phase == Phase.Rally && LastTouch != Touch.Block && !BallComingTo(p.Team);
            // A little further once they're there, so that a small step back doesn't drop the hands.
            p.Guarding = theirs && p.Pose == Pose.Ready && !p.Airborne && p.Recovery <= 0 && Math.Abs(p.Position.Z) < (p.Guarding ? 2.3f : 1.9f);
            p.GuardLoad = 0;
            if (!p.Guarding || Phase != Phase.Rally) return;
            for (int i = 0; i < 2; i++)
            {
                Player hitter = TeamPlayer(1 - p.Team, i);
                float t = TimeToAttack(hitter);
                // A ball that stays too low to hit never gets a time.
                if (hitter.AttackLoading && !float.IsNaN(t)) p.GuardLoad = Math.Clamp(1.2f - t / 0.6f, 0, 1);
            }
        }

        /// <summary>Works out if this player is about to pass or set, so they can turn, get low and have their arms ready in time.</summary>
        void Expect(Player p, PlayerInput input, float dt)
        {
            Receive receive = p.Receive;
            if (receive.Done)
            {
                receive.Clock += dt;
                if (receive.Clock > FollowThroughSeconds) receive.Clear();
                return;
            }
            const float ahead = 0.75f;
            bool before = receive.Active;
            float t = TimeToPass(p);
            bool mine = p.PassArmed || p.Pose == Pose.Ready && Touches[p.Team] < 2;
            if (!mine || p.Airborne || !CanTouch(p) || !BallComingTo(p.Team) || float.IsNaN(t) || t > ahead || t < -0.15f && !p.PassArmed)
            {
                receive.Clear();
                return;
            }
            Vector3 spot = Ball.At(Math.Max(t, 0));
            float DistanceOf(Player who)
            {
                float x = spot.X - who.Position.X - who.Velocity.X * t * 0.85f, z = spot.Z - who.Position.Z - who.Velocity.Y * t * 0.85f;
                return MathF.Sqrt(x * x + z * z);
            }
            // Whoever is closer takes it. Once someone has started, they only stop if it's clearly not theirs.
            float mineBy = DistanceOf(p), slack = before ? 0.4f : 0;
            if (!p.PassArmed && (mineBy > 1.5f + slack || CanTouch(Teammate(p)) && DistanceOf(Teammate(p)) + slack < mineBy))
            {
                receive.Clear();
                return;
            }
            receive.Clock = Math.Min(-t, -0.012f);
            receive.Spot = spot;
            receive.Incoming = Ball.Velocity.Length();
            receive.HoldSeconds = 0;
            // A pass that's too low to set is bumped.
            float down = Touches[p.Team] == 1 ? Ball.TimeToFallTo(SetHeight(p)) : float.NaN;
            receive.Overhead = !float.IsNaN(down) && down > -0.12f;
            // The feet are set by the last moment. A set that goes the other way is then played over the head, backwards.
            if (!before || t > 0.2f) receive.Facing = FacingFor(p, spot, receive.Overhead, input);
        }

        /// <summary>Setters square up to the hitter. Passers face the ball, opened up toward the setter.</summary>
        Vector2 FacingFor(Player p, Vector3 spot, bool overhead, PlayerInput input)
        {
            float side = Court.Side(p.Team);
            var net = new Vector2(0, -side);
            Vector2 Toward(float x, float z)
            {
                var to = new Vector2(x - spot.X, z - spot.Z);
                return to.Length() < 0.9f ? net : Vector2.Normalize(to);
            }
            Vector2 facing;
            if (overhead)
            {
                float x = Math.Abs(input.Aim.X) > 0.3f ? input.Aim.X * 3 : Math.Clamp(Teammate(p).Position.X, -3f, 3f);
                facing = Toward(x, side) + net * 0.45f;
            }
            else
            {
                var from = new Vector2(-Ball.Velocity.X, -Ball.Velocity.Z);
                from = from.Length() < 1 ? net : Vector2.Normalize(from);
                facing = from + Toward(Math.Clamp(spot.X * 0.35f, -1.5f, 1.5f), side * 2.2f) * 0.7f;
            }
            return facing.Length() < 0.3f ? net : Vector2.Normalize(facing);
        }

        // ---------------------------------------------------------------- serving

        void StartServe(int team)
        {
            if (Time > 0 && team != ServingTeam) nextServer[team] ^= 1;
            ServingTeam = team;
            Phase = Phase.Serving;
            phaseTimer = 0;
            ServeMeter = 0;
            RallyTouches = 0;
            crossedOutside = false;
            holdFor = 0;
            Touches[0] = Touches[1] = 0;
            LastToucher = null;
            Server = TeamPlayer(team, nextServer[team]);

            foreach (Player p in Players)
            {
                p.ClearActions();
                p.Receive.Clear();
                p.Pose = Pose.Ready;
                p.Recovery = 0;
                p.Velocity = Vector2.Zero;
                p.VerticalSpeed = 0;
                p.Position = ServeSpot(p, Server);
            }
            Server.Pose = Pose.ServeReady;
            HoldBall();
        }

        /// <summary>Where a player stands for a serve.</summary>
        static Vector3 ServeSpot(Player p, Player server)
        {
            float side = Court.Side(p.Team);
            if (p == server) return new Vector3(1.5f, 0, side * (Court.HalfLength + (p.Serve == ServeKind.Jump ? RunFrom : 0.5f)));
            return p.Team == server.Team ? new Vector3(0, 0, side * 1.5f) : new Vector3(p.Id % 2 == 0 ? -2f : 2f, 0, side * 5f);
        }

        /// <summary>After a point, everyone takes a moment and then walks back for the next serve.</summary>
        Vector2 WalkBack(Player p)
        {
            if (Winner >= 0 || phaseTimer < 0.9f) return Vector2.Zero;
            Player server = TeamPlayer(PointWinner, nextServer[PointWinner] ^ (PointWinner == ServingTeam ? 0 : 1));
            Vector3 to = ServeSpot(p, server) - p.Position;
            return LimitLength(new Vector2(to.X, to.Z) * 2, 1.7f);
        }

        void HoldBall()
        {
            Ball.Position = TossAt(Server, 0);
            Ball.Velocity = Vector3.Zero;
        }

        /// <summary>How long the meter takes to fill. A jump serve has a run-up to fit in.</summary>
        public static float MeterSeconds(ServeKind serve) => serve == ServeKind.Jump ? 1.35f : serve == ServeKind.Sky ? 0.9f : ServeMeterSeconds;

        /// <summary>From pressing the button to touching the ball, when the timing is right.</summary>
        internal static float ServeContact(ServeKind serve) => ServeSweetSpot * MeterSeconds(serve) + ServeSwingSeconds;

        /// <summary>How much of the usual timing window each serve gives.</summary>
        public static float ServeWindow(Player p) =>
            (p.Serve == ServeKind.Jump ? 0.62f : p.Serve == ServeKind.Sky ? 0.2625f : 0.7f) * PlayerStats.WindowScale(p.Stats.Accuracy);

        /// <summary>When the toss is at its highest.</summary>
        static float TopTime(Player p) => p.Serve == ServeKind.Sky ? 0.66f : ServeTop;

        /// <summary>How high above the sand the server hits the ball: arm straight, up on the toes. A skyball is hit from below, at the waist.</summary>
        static float ServeHeight(Player p) => p.Serve == ServeKind.Sky ? 1.0f * p.Stats.HeightMeters / PoseHeight
            : p.Stats.StandingReach + 0.02f + (p.Serve == ServeKind.Jump ? ServeJump(p) : 0);

        /// <summary>When the toss leaves the left hand, in seconds after the button goes down. Taller players let go later.</summary>
        internal static float TossLetGo(Player p) => p.Serve == ServeKind.Jump ? 0.42f :
            TopTime(p) - MathF.Sqrt(2 * (TossTop(p) - LetGoHeight(p)) / Ball.Gravity);

        static float LetGoHeight(Player p) => (p.Serve == ServeKind.Sky ? 1.02f : 1.78f) * p.Stats.HeightMeters / PoseHeight;

        /// <summary>The top of the toss. Letting go of the button at the best moment meets the ball just as it falls to the right height.</summary>
        static float TossTop(Player p)
        {
            float fall = ServeContact(p.Serve) - TopTime(p);
            return ServeHeight(p) + 0.5f * Ball.Gravity * fall * fall;
        }

        const float JumpTrouble = 1.1f, SkyTrouble = 2.4f;
        /// <summary>How much harder than gravity the strongest servers' topspin pulls the ball down, on top of gravity.</summary>
        const float JumpSpin = 0.6f, StandingSpin = 0.35f;
        /// <summary>A skyball only pays off for someone who times it well: anything short of perfect is wilder. One that lands in stays hard to pass unless the timing was bad.</summary>
        const float SkyMiss = 1.35f, SkyOkay = 0.4f;

        // A jump serve: a few steps, a jump from behind the line, and the ball is hit at the top.
        const float RunFrom = 2.1f, JumpFrom = 0.35f, RunStarts = 0.3f, Glide = 2.1f;

        static float ServeJump(Player p) => p.Stats.JumpHeight * 0.75f;
        internal static float ServeAirTime(Player p) => MathF.Sqrt(2 * ServeJump(p) / Ball.Gravity);
        static float TakeOff(Player p) => ServeContact(ServeKind.Jump) - ServeAirTime(p);

        /// <summary>How far the run-up has come. It builds up speed at first and is steady after that.</summary>
        static float RunUp(Player p, float time)
        {
            const float building = 0.4f;
            float u = Math.Clamp((time - RunStarts) / (TakeOff(p) - RunStarts), 0, 1);
            float gone = u < building ? u * u / (2 * building) : u - building / 2;
            return (RunFrom - JumpFrom) * gone / (1 - building / 2);
        }

        /// <summary>Where the ball is during the toss: carried up by the left hand, then flying by itself.</summary>
        Vector3 TossAt(Player p, float time)
        {
            float size = p.Stats.HeightMeters / PoseHeight, letGo = TossLetGo(p), start = (p.Serve == ServeKind.Sky ? 0.92f : 1.12f) * size, end = LetGoHeight(p);
            float contact = ServeContact(p.Serve), flight = contact - letGo, forward = -Court.Side(p.Team);
            // How fast the ball leaves the hand to be at the right height when it's hit.
            float up = p.Serve == ServeKind.Jump ? (ServeHeight(p) - end) / flight + 0.5f * Ball.Gravity * flight : Ball.Gravity * (TopTime(p) - letGo);
            float height;
            if (time < letGo)
            {
                // Dips first, then leaves the hand at the speed that carries it to the top.
                float t = time / letGo, rise = up * letGo;
                height = start + (end - start) * t * t * (3 - 2 * t) + rise * t * t * (t - 1);
            }
            else
            {
                float t = time - letGo;
                height = end + up * t - 0.5f * Ball.Gravity * t * t;
            }
            float across = Math.Clamp((time - letGo) / flight, 0, 1);
            float x = (-0.09f + (p.Serve == ServeKind.Sky ? 0.22f : 0.27f) * across) * size, ahead = (0.43f - 0.05f * across) * size;
            Vector3 feet = p.Position;
            if (p.Serve == ServeKind.Jump && time > letGo)
            {
                // Thrown forward to where the jump will be.
                float from = RunUp(p, letGo), to = RunFrom - JumpFrom + Glide * ServeAirTime(p);
                feet = serveFrom + new Vector3(0, 0, (from + (to - from) * across) * forward);
            }
            feet.Y = 0;
            return feet + new Vector3(x * forward, height, ahead * forward);
        }

        /// <summary>Moves the server along the run-up, and jumps.</summary>
        void RunToServe(Player p, float dt)
        {
            float forward = -Court.Side(p.Team), time = p.PoseTimer;
            if (p.Airborne) return;
            p.Velocity = new Vector2(0, (RunUp(p, time) - RunUp(p, time - dt)) / dt * forward);
            p.Position = serveFrom + new Vector3(0, 0, RunUp(p, time) * forward);
            if (time < TakeOff(p)) return;
            p.JumpSeconds = ServeAirTime(p);
            p.VerticalSpeed = Ball.Gravity * p.JumpSeconds;
            p.Velocity = new Vector2(0, Glide * forward);
        }

        /// <summary>Goes round the serves this player can do, one way or the other.</summary>
        void PickServe(Player p, int way)
        {
            do p.Serve = (ServeKind)(((int)p.Serve + (way > 0 ? 1 : 2)) % 3);
            while (!p.Stats.Can(p.Serve));
        }

        void StepServe(PlayerInput input, float dt)
        {
            if (Server.Pose == Pose.Serve)
            {
                SwingAtServe();
                return;
            }
            if (Server.Pose != Pose.ServeLoad)
            {
                if (input.NextServe != 0) PickServe(Server, input.NextServe);
                HoldBall();
                bool there = Vector3.Distance(Server.Position, ServeSpot(Server, Server)) < 0.06f;
                if (input.AttackHeld && phaseTimer > 0.3f && there)
                {
                    Server.Pose = Pose.ServeLoad;
                    Server.PoseTimer = 0;
                    ServeMeter = 0;
                    serveReleased = false;
                    serveFrom = Server.Position;
                }
                return;
            }

            float seconds = MeterSeconds(Server.Serve);
            // A toss that's left too long waits a little below the best height.
            Ball.Position = TossAt(Server, Server.PoseTimer);
            if (Server.PoseTimer > TopTime(Server)) Ball.Position.Y = Math.Max(Ball.Position.Y, ServeHeight(Server) - 0.3f);
            if (!serveReleased)
            {
                ServeMeter += dt / seconds;
                if (input.AttackHeld && ServeMeter < 1.1f) return;
                // Letting go starts the swing. The timing is judged now, and the ball leaves when the hand reaches it.
                serveReleased = true;
                serveError = (ServeMeter - ServeSweetSpot) * seconds;
                // The meter is steady and easy to read, so serves use a tighter window than hits.
                serveGrade = Timing.Judge(serveError, ServeWindow(Server));
                serveAim = input.Aim;
            }
            if (Server.Serve == ServeKind.Jump)
            {
                // The jump has its own rhythm, so the swing always comes at the top of it.
                if (Server.PoseTimer < ServeContact(ServeKind.Jump)) return;
                Server.Pose = Pose.Serve;
                Server.PoseTimer = 0;
                LaunchServe();
                return;
            }
            Server.Pose = Pose.Serve;
            Server.PoseTimer = -ServeSwingSeconds;
        }

        void SwingAtServe()
        {
            float toss = ServeMeter * MeterSeconds(Server.Serve), ready = Math.Clamp(1 + Server.PoseTimer / ServeSwingSeconds, 0, 1);
            // An early or late swing still meets the ball, at a height the arm can reach.
            Vector3 meet = TossAt(Server, ServeContact(Server.Serve));
            meet.Y = Math.Clamp(TossAt(Server, toss + ServeSwingSeconds).Y, meet.Y - 0.3f, meet.Y + 0.1f);
            Vector3 flying = TossAt(Server, toss + ready * ServeSwingSeconds);
            if (toss > TopTime(Server)) flying.Y = Math.Max(flying.Y, ServeHeight(Server) - 0.3f);
            Ball.Position = Vector3.Lerp(flying, meet, ready * ready * (3 - 2 * ready));
            if (Server.PoseTimer >= 0) LaunchServe();
        }

        void LaunchServe()
        {
            PlayerStats stats = Server.Stats;
            float scatter = stats.HitScatter * Timing.ScatterFactor(serveGrade), speed = stats.ServeSpeed * Timing.PowerFactor(serveGrade);
            Vector3 aim = AimPoint(Server.Team, serveAim);
            // Clearing the net limits how fast a serve can be. Topspin makes it dip sooner, so powerful servers can hit harder and still land it in.
            float pull = Ball.Gravity * (1 + stats.Topspin * (Server.Serve == ServeKind.Jump ? JumpSpin : StandingSpin) * Timing.PowerFactor(serveGrade));
            if (Server.Serve == ServeKind.Sky)
            {
                // As high as a house, and it comes straight down.
                float apex = 10.5f + 2.5f * stats.Power / 99f - (serveGrade == Grade.Bad ? 3 : 0);
                Ball.Velocity = Ball.LaunchWithApex(Ball.Position, Scatter(aim, scatter * (serveGrade == Grade.Perfect ? 2.3f : 2.3f * SkyMiss)), apex);
            }
            else if (Server.Serve == ServeKind.Jump)
            {
                // Swinging this hard at the wrong moment goes wild, so shaky timing is better off with a standing serve.
                (float wild, float net) = serveGrade == Grade.Bad ? (2.4f, 2.2f) : serveGrade == Grade.Okay ? (2.1f, 1.8f) : (1.45f, 1.2f);
                Ball.Spin(Ball.LaunchOverNet(Ball.Position, Scatter(aim, scatter * wild), speed * 1.28f, 0.10f + net * NetError(serveGrade, stats), pull), pull);
            }
            else
                Ball.Spin(Ball.LaunchOverNet(Ball.Position, Scatter(aim, scatter), speed, 0.2f + NetError(serveGrade, stats), pull), pull);
            // Topspin makes a jump serve dip, and a skyball drops out of the sun. Only a well-timed one does it properly.
            float clean = serveGrade == Grade.Perfect ? 1 : serveGrade == Grade.Good ? 0.55f : serveGrade == Grade.Okay ? (Server.Serve == ServeKind.Sky ? SkyOkay : 0.15f) : 0;
            serveTrouble = clean * (Server.Serve == ServeKind.Jump ? JumpTrouble : Server.Serve == ServeKind.Sky ? SkyTrouble : 0);
            Phase = Phase.Rally;
            phaseTimer = 0;
            RecordTouch(Server, Touch.Serve, ServeName(Server.Serve), serveGrade, serveError);
            Touches[Server.Team] = 3;   // the serving team may not play its own serve
            Server.Recovery = 0.25f;
        }

        public static string ServeName(ServeKind serve) => serve == ServeKind.Jump ? "Jump serve" : serve == ServeKind.Sky ? "Skyball" : "Serve";

        // ---------------------------------------------------------------- players

        void Move(Player p, PlayerInput input, float dt)
        {
            p.PoseTimer += dt;
            if (p.Recovery > 0)
            {
                p.Recovery -= dt;
                if (p.Recovery <= 0 && !p.Airborne) p.Pose = Pose.Ready;
            }

            if (p.Airborne)
            {
                p.Position.Y += p.VerticalSpeed * dt - 0.5f * Ball.Gravity * dt * dt;
                p.VerticalSpeed -= Ball.Gravity * dt;
                if (p.Position.Y <= 0)
                {
                    p.Position.Y = 0;
                    p.VerticalSpeed = 0;
                    p.Pose = Pose.Ready;
                    p.BlockUsed = false;
                    p.Recovery = Math.Max(p.Recovery, 0.12f);
                }
            }

            bool servingStill = Phase == Phase.Serving && p == Server;
            Vector2 wish = input.Move;
            if (wish.LengthSquared() > 1) wish = Vector2.Normalize(wish);
            wish *= p.Stats.MaxSpeed;
            float accel = p.Stats.Acceleration;

            if (p.DiveTime > 0)
            {
                p.DiveTime -= dt;
                wish = p.Velocity;
            }
            else if (p.AttackLoading)
            {
                // The approach steers itself under the ball. The stick aims the hit instead.
                float t = TimeToAttack(p);
                if (!float.IsNaN(t) && t > 0)
                {
                    Vector3 spot = Ball.At(t);
                    spot.Z += Court.Side(p.Team) * 0.35f;
                    Vector2 to = new Vector2(spot.X - p.Position.X, spot.Z - p.Position.Z);
                    wish = LimitLength(to / Math.Max(t, 0.05f), p.Stats.MaxSpeed);
                }
                if (p.Airborne) accel *= 0.35f;
            }
            else if (p.Airborne)
            {
                wish = p.Velocity;
            }
            else if (servingStill)
            {
                // Picking a jump serve means a few steps back for the run-up.
                Vector3 to = ServeSpot(p, p) - p.Position;
                wish = p.Pose == Pose.ServeReady ? LimitLength(new Vector2(to.X, to.Z) * 6, 2.6f) : Vector2.Zero;
            }
            else if (p.Recovery > 0)
            {
                wish = Vector2.Zero;
            }
            else if (p.PassArmed)
            {
                wish *= 0.6f;
            }
            else if (Phase == Phase.PointOver)
            {
                wish = WalkBack(p);
                accel = 7;
            }

            // A dive at the net stops before the head goes under it, unless it started closer than that.
            float net = 0.3f;
            if (p.Lying) net = Math.Max(net, Math.Min(Math.Abs(p.Position.Z), 1.1f * -Court.Side(p.Team) * p.DiveWay.Y));

            p.Velocity += LimitLength(wish - p.Velocity, accel * dt);
            p.Position.X += p.Velocity.X * dt;
            p.Position.Z += p.Velocity.Y * dt;
            if (servingStill && p.Serve == ServeKind.Jump && p.Pose == Pose.ServeLoad) RunToServe(p, dt);

            float limitX = Court.HalfWidth + Court.FreeZone;
            float limitZ = Court.HalfLength + Court.FreeZone;
            p.Position.X = Math.Clamp(p.Position.X, -limitX, limitX);
            p.Position.Z = p.Team == 0
                ? Math.Clamp(p.Position.Z, -limitZ, -net)
                : Math.Clamp(p.Position.Z, net, limitZ);
        }

        /// <summary>The closest teammates' middles come to each other, in metres.</summary>
        public const float BodyWidth = 0.7f;

        /// <summary>Teammates can't stand inside each other. Whoever is busy with the ball keeps their line and the other gives way.</summary>
        void KeepApart(Player a, Player b, float dt)
        {
            Vector2 between = Player.Between(a, b);
            float distance = between.Length();
            if (distance >= BodyWidth) return;
            between = distance > 0.01f ? between / distance : Vector2.UnitX;
            float busyA = Busy(a), busyB = Busy(b), share = busyB / (busyA + busyB);
            // Quick enough to stop a run, and still a step to the side instead of a jump.
            // A teammate who dives or comes down from a jump can't steer, so the other one hops out of the way.
            bool hop = a.IsDiving || b.IsDiving || a.Airborne || b.Airborne;
            float push = Math.Min(BodyWidth - distance, (hop ? 7f : 4.5f) * dt);
            Shift(a, -between, push * share);
            Shift(b, between, push * (1 - share));
        }

        /// <summary>How much a player's line matters: a lot in the air, in a dive or about to play the ball. Someone lying down can't move at all.</summary>
        float Busy(Player p) =>
            p.Lying ? 60 : p.Airborne || p.AttackLoading || p.PassArmed || p.Receive.Active ? 20 : p.Recovery > 0 ? 4 : 1;

        void Shift(Player p, Vector2 way, float by)
        {
            p.Position.X += way.X * by;
            p.Position.Z = p.Team == 0 ? Math.Min(p.Position.Z + way.Y * by, -0.3f) : Math.Max(p.Position.Z + way.Y * by, 0.3f);
            // Don't keep running into the other player.
            float into = Vector2.Dot(p.Velocity, way);
            if (into < 0 && Busy(p) < 20) p.Velocity -= way * into * 0.25f;
        }

        void Act(Player p, PlayerInput input)
        {
            bool attackPressed = input.AttackHeld && !p.WasAttackHeld;
            bool busy = p.Recovery > 0;

            if (p.DiveTime > 0) { StepDive(p, input); return; }
            if (p.AttackLoading) { StepAttack(p, input); return; }
            if (input.DivePressed && !busy && !p.Airborne) { StartDive(p, input); return; }
            if (p.PassArmed) { StepPass(p, input); return; }
            if (busy || p.Airborne) return;

            bool ours = BallComingTo(p.Team);
            if (input.PassPressed && CanTouch(p) && ours)
            {
                p.PassArmed = true;
                p.PassPressTime = Time;
                p.QuickSet = false;
                p.Pose = Touches[p.Team] == 1 ? Pose.SetArmed : Pose.PassArmed;
                p.PoseTimer = 0;
                StepPass(p, input);
            }
            else if (attackPressed && ours && CanTouch(p))
            {
                p.AttackLoading = true;
                p.AttackReleased = false;
                p.Pose = Pose.AttackLoad;
                SetSwingClock(p, TimeToAttack(p));
            }
            else if (attackPressed && Math.Abs(p.Position.Z) < 1.6f)
            {
                p.Pose = Pose.Block;
                p.PoseTimer = 0;
                p.BlockUsed = false;
                p.VerticalSpeed = MathF.Sqrt(2 * Ball.Gravity * p.Stats.JumpHeight * 0.85f);
            }
        }

        void StepPass(Player p, PlayerInput input)
        {
            if (!CanTouch(p) || Court.TeamAt(Ball.Position.Z) != p.Team && !BallComingTo(p.Team)) { p.ClearActions(); return; }

            p.QuickSet |= input.QuickSet;
            float timeLeft = TimeToPass(p);
            bool ready = !float.IsNaN(timeLeft) && timeLeft <= 0 && Court.TeamAt(Ball.Position.Z) == p.Team;
            float dx = Ball.Position.X - p.Position.X, dz = Ball.Position.Z - p.Position.Z;
            float distance = MathF.Sqrt(dx * dx + dz * dz);

            if (ready && Ball.Position.Y > 0.15f && distance <= ArmReach)
            {
                float idealTime = Time + timeLeft;
                float error = p.PassPressTime - idealTime;
                bool setting = Touches[p.Team] == 1;
                PlayPass(p, input, Timing.Judge(error, PassWindow(p, input)), error, false);
                return;
            }
            if (Time - p.PassPressTime > PassArmSeconds)
            {
                p.ClearActions();
                p.Recovery = 0.2f;
            }
        }

        /// <summary>How big the timing window is for this player's next pass or set. A quick set and a tough serve make it smaller.</summary>
        public float PassWindow(Player p, PlayerInput input)
        {
            bool setting = Touches[p.Team] == 1;
            float window = PlayerStats.WindowScale(setting ? p.Stats.Setting : p.Stats.Passing);
            if (setting) window *= Moves.Get(ChooseSet(p, input)).Window;
            if (LastTouch == Touch.Serve) window /= 1 + 0.35f * serveTrouble;
            return window;
        }

        /// <summary>How big the timing window is for this kind of hit.</summary>
        public static float HitWindow(Player p, HitKind hit) => Moves.Get(hit).Window * PlayerStats.WindowScale(p.Stats.Accuracy);

        static SetKind ChooseSet(Player p, PlayerInput input)
        {
            if (!input.QuickSet && !(p.PassArmed && p.QuickSet)) return SetKind.High;
            return Math.Abs(input.Aim.X) > 0.5f ? SetKind.Shoot : SetKind.Quick;
        }

        void StartDive(Player p, PlayerInput input)
        {
            Vector2 direction = input.Move;
            if (direction.Length() < 0.2f)
            {
                float t = Ball.TimeToFallTo(DiveHeight);
                Vector3 at = Ball.At(float.IsNaN(t) ? 0 : Math.Max(0, t));
                direction = new Vector2(at.X - p.Position.X, at.Z - p.Position.Z);
            }
            if (direction.Length() < 0.05f) direction = new Vector2(0, -Court.Side(p.Team));
            p.ClearActions();
            p.DiveWay = Vector2.Normalize(direction);
            p.Velocity = p.DiveWay * (p.Stats.DiveDistance / DiveSeconds);
            p.DiveTime = DiveSeconds;
            p.Recovery = DiveSeconds + 0.6f;
            p.Pose = Pose.Dive;
            p.PoseTimer = 0;
        }

        void StepDive(Player p, PlayerInput input)
        {
            if (!CanTouch(p) || Court.TeamAt(Ball.Position.Z) != p.Team) return;
            if (Ball.Position.Y > DiveHeight || Ball.Velocity.Y > 0) return;
            float dx = Ball.Position.X - p.Position.X, dz = Ball.Position.Z - p.Position.Z;
            float distance = MathF.Sqrt(dx * dx + dz * dz);
            if (distance > DiveArmReach) return;
            // A dive is judged on how close it gets, because there is no time to line anything up.
            Grade grade = distance < DiveArmReach * 0.6f ? Grade.Good : Grade.Okay;
            PlayPass(p, input, grade, 0, true);
        }

        void PlayPass(Player p, PlayerInput input, Grade grade, float error, bool dive)
        {
            int touchNumber = Touches[p.Team] + 1;
            bool setting = touchNumber == 2;
            float incoming = Ball.Velocity.Length();
            // A hard hit is tough to control, even with good timing.
            if (incoming > HardHitSpeed && grade != Grade.Perfect) grade = Timing.Worse(grade);

            float side = Court.Side(p.Team);
            float scatter = Timing.ScatterFactor(grade) * (setting ? p.Stats.SetScatter : p.Stats.PassScatter);
            if (!setting) scatter *= 0.7f + Math.Max(0, incoming - 9f) * p.Stats.HardHitPenalty;
            if (LastTouch == Touch.Serve) scatter *= 1 + serveTrouble;

            Touch touch;
            string name;
            Vector3 target;
            float apex;
            if (touchNumber == 3)
            {
                touch = Touch.FreeBall;
                name = "Free ball";
                target = AimPoint(p.Team, input.Aim);
                apex = 4.6f;
            }
            else if (setting)
            {
                touch = Touch.Set;
                SetKind kind = dive ? SetKind.High : ChooseSet(p, input);
                SetMove move = Moves.Get(kind);
                name = move.Name;
                float x;
                if (kind == SetKind.Shoot) x = Math.Sign(input.Aim.X) * 3.3f;
                else if (kind == SetKind.Quick) x = Math.Clamp(p.Position.X + input.Aim.X * 1.5f, -2.5f, 2.5f);
                else if (Math.Abs(input.Aim.X) > 0.3f) x = input.Aim.X * 3f;
                else x = Math.Clamp(Teammate(p).Position.X, -3f, 3f);
                target = new Vector3(x, 2.6f, side * move.NetDistance);
                apex = move.Apex;
                scatter *= move.Scatter;
            }
            else
            {
                touch = Touch.Pass;
                name = "Pass";
                target = new Vector3(Math.Clamp(p.Position.X * 0.35f, -1.5f, 1.5f), SetTarget, side * 2.2f);
                apex = grade == Grade.Bad ? 3.6f : 4.8f;
            }

            Vector3 before = Ball.Velocity;
            Ball.Position.Y = Math.Max(Ball.Position.Y, 0.3f);
            Ball.Velocity = Ball.LaunchWithApex(Ball.Position, Scatter(target, scatter), apex);
            p.PassArmed = false;
            if (!dive)
            {
                Receive receive = p.Receive;
                receive.Overhead = setting && Ball.Position.Y > SetHeight(p) - 0.45f;
                receive.Done = true;
                receive.Clock = 0;
                receive.Spot = Ball.Position;
                receive.Incoming = before.Length();
                receive.Sent = Ball.Velocity;
                receive.HoldSeconds = receive.Overhead ? SetHoldSeconds : PassHoldSeconds;
                holdFor = receive.HoldSeconds;
                held = 0;
                holdSpot = Ball.Position;
                holdIn = before;
            }
            RecordTouch(p, touch, dive ? "Dive" : name, grade, error);
            if (dive) return;       // already sliding
            p.PoseTimer = 0;
            // Setters hold their finish a little before they go on.
            p.Recovery = p.Receive.Overhead ? 0.3f : 0.2f;
        }

        void StepAttack(Player p, PlayerInput input)
        {
            if (!CanTouch(p) || !BallComingTo(p.Team)) { p.ClearActions(); return; }

            // Remember the shot type, so letting go of the button to swing doesn't change it.
            if (input.AttackHeld) p.Hit = input.Hit;

            float t = TimeToAttack(p);
            if (float.IsNaN(t)) { p.ClearActions(); return; }

            if (!p.AttackReleased && !input.AttackHeld)
            {
                if (t > 0.35f)
                {
                    p.ClearActions();   // let go before the jump: call off the hit
                    return;
                }
                p.AttackReleased = true;
                p.AttackReleaseTime = Time;
            }

            // Jump so the top of the jump meets the ball.
            float jump = JumpFor(p), takeoffSpeed = MathF.Sqrt(2 * Ball.Gravity * jump);
            SetSwingClock(p, t);
            if (!p.Airborne && jump > 0.05f && t <= takeoffSpeed / Ball.Gravity && t > 0)
                p.VerticalSpeed = takeoffSpeed;

            bool swing = p.AttackReleased || t < -LateHitSeconds;
            if (!swing || t > 0) return;

            float idealTime = Time + t;
            float error = (p.AttackReleased ? p.AttackReleaseTime : Time) - idealTime;
            float dx = Ball.Position.X - p.Position.X, dz = Ball.Position.Z - p.Position.Z;
            // Reaching over the net for a ball that hasn't come across yet isn't allowed.
            bool across = -Ball.Position.Z * Court.Side(p.Team) > 0.15f;
            if (across || dx * dx + dz * dz > HitReach * HitReach || Ball.Position.Y < 1.2f)
            {
                p.AttackLoading = false;
                Swing(p, 0.35f);        // swing and miss
                return;
            }
            PlayAttack(p, input, error);
        }

        float JumpFor(Player p) => Math.Max(0, AttackHeight(p) - p.Stats.StandingReach + 0.1f);

        /// <summary>Lets the arm start its swing before the ball arrives. If the button is let go late, the arm waits just short of the ball.</summary>
        void SetSwingClock(Player p, float timeLeft)
        {
            p.PoseTimer = float.IsNaN(timeLeft) ? -1 : Math.Min(-timeLeft, p.AttackReleased ? 0 : -0.02f);
            if (p.Airborne) return;
            float jump = JumpFor(p);
            p.JumpSeconds = jump > 0.05f ? MathF.Sqrt(2 * jump / Ball.Gravity) : 0;
        }

        void PlayAttack(Player p, PlayerInput input, float error)
        {
            HitMove move = Moves.Get(p.Hit);
            Grade grade = move.AutoTimed
                ? Grade.Good
                : Timing.Judge(error, HitWindow(p, p.Hit));
            float scatter = p.Stats.HitScatter * Timing.ScatterFactor(grade) * move.Scatter;
            Vector3 target = Scatter(HitTarget(p, p.Hit, input.Aim), scatter);
            float speed = move.Speed > 0 ? move.Speed : p.Stats.SpikeSpeed * Timing.PowerFactor(grade);
            float clearance = move.Clearance + NetError(grade, p.Stats);
            Ball.Velocity = Ball.LaunchOverNet(Ball.Position, target, speed, clearance);
            p.AttackLoading = false;
            RecordTouch(p, p.Hit == HitKind.Hard ? Touch.Spike : Touch.SoftShot, move.Name, grade, error);
            Swing(p, 0.2f);
        }

        void Swing(Player p, float recovery)
        {
            p.Pose = Pose.Swing;
            p.PoseTimer = 0;
            p.Recovery = recovery;
        }

        // ---------------------------------------------------------------- ball

        void MoveBall(float dt)
        {
            if (holdFor > 0)
            {
                RestBall(dt);
                return;
            }
            Vector3 before = Ball.Position;
            Ball.Step(dt);
            if (before.Z < 0 != Ball.Position.Z < 0) CrossNet(before);
            if (Phase == Phase.Rally && Ball.Position.Y <= Ball.Radius) Land();
        }

        /// <summary>
        /// The ball sinks into the hands and comes back out on its new path. Its velocity is already the one it leaves with,
        /// so everyone can start moving for the next touch.
        /// </summary>
        void RestBall(float dt)
        {
            held += dt;
            if (held >= holdFor)
            {
                holdFor = 0;
                Ball.Position = holdSpot;
                return;
            }
            float t = held / holdFor;
            const float give = 5f;
            Ball.Position = holdSpot + holdFor * (LimitLength(holdIn, give) * (t * (1 - t) * (1 - t)) + LimitLength(Ball.Velocity, give) * (t * t * (t - 1)));
        }

        static Vector3 LimitLength(Vector3 v, float max) => v.Length() > max ? v * (max / v.Length()) : v;

        void CrossNet(Vector3 before)
        {
            float f = before.Z / (before.Z - Ball.Position.Z);
            Vector3 at = Vector3.Lerp(before, Ball.Position, f);

            if (TryBlock(at)) return;

            bool insideNet = Math.Abs(at.X) < Court.HalfWidth + 0.3f;
            if (insideNet && at.Y < Court.NetTop + Ball.Radius * 0.5f && at.Y > Court.NetBottom)
            {
                float side = before.Z < 0 ? -1f : 1f;
                Ball.Position = new Vector3(at.X, at.Y, side * 0.12f);
                Ball.Velocity = new Vector3(Ball.Velocity.X * 0.3f, Ball.Velocity.Y * 0.2f, side * 0.7f);
                return;
            }
            // Under the net, or around the antennas, counts as out.
            if (Math.Abs(at.X) > Court.HalfWidth || at.Y <= Court.NetBottom) crossedOutside = true;
        }

        bool TryBlock(Vector3 at)
        {
            if (LastTouch == Touch.Serve || LastTouch == Touch.Block) return false;
            int team = 1 - LastTouchTeam;
            for (int i = 0; i < 2; i++)
            {
                Player p = TeamPlayer(team, i);
                if (p.Pose != Pose.Block || !p.Airborne || p.BlockUsed || Math.Abs(p.Position.Z) > 1.2f) continue;
                if (at.Y > p.Stats.StandingReach + p.Position.Y + 0.12f) continue;
                float offset = Math.Abs(at.X - p.Position.X);
                if (offset > p.Stats.BlockHalfWidth) continue;

                p.BlockUsed = true;
                float lift = p.Position.Y / (p.Stats.JumpHeight * 0.85f);
                float centered = 1 - offset / p.Stats.BlockHalfWidth;
                float over = Math.Clamp((p.Stats.StandingReach + p.Position.Y + 0.12f - at.Y) / 0.5f, 0, 1);
                float quality = 0.25f * lift + 0.25f * centered + 0.25f * over + 0.35f * p.Stats.BlockStrength
                    - 0.03f * (Ball.Velocity.Length() - 17f);
                float mySide = Court.Side(team);
                Grade grade = quality > 0.75f ? Grade.Perfect : quality > 0.55f ? Grade.Good : Grade.Okay;
                Touches[0] = Touches[1] = 0;
                if (grade == Grade.Perfect)
                {
                    Ball.Position = new Vector3(at.X, at.Y, -mySide * 0.15f);
                    Ball.Velocity = new Vector3(Range(-1.5f, 1.5f), -3f, -mySide * Range(3f, 6f));
                }
                else
                {
                    Ball.Position = new Vector3(at.X, at.Y, mySide * 0.15f);
                    Ball.Velocity = new Vector3(Range(-2f, 2f), Range(3.5f, 6f), mySide * Range(1.5f, 4.5f));
                }
                RecordTouch(p, Touch.Block, "Block", grade, 0);
                // A beach block counts as a touch, but only if the ball stays on the blocker's side.
                if (grade == Grade.Perfect) Touches[team] = 0;
                return true;
            }
            return false;
        }

        void Land()
        {
            Ball.Position.Y = Ball.Radius;
            bool good = Court.IsIn(Ball.Position) && !crossedOutside;
            PointReason = good ? PointReason.LandedIn : PointReason.Out;
            PointWinner = good ? 1 - Court.TeamAt(Ball.Position.Z) : 1 - LastTouchTeam;
            Score[PointWinner]++;
            if (PointsToWin > 0 && WinsWith(PointWinner, 0)) Winner = PointWinner;
            Ball.Velocity = Vector3.Zero;
            Phase = Phase.PointOver;
            phaseTimer = 0;
            foreach (Player p in Players) p.ClearActions();
            PointEnded?.Invoke();
        }

        bool WinsWith(int team, int extra) =>
            Score[team] + extra >= PointsToWin && Score[team] + extra - Score[1 - team] >= 2;

        void RecordTouch(Player p, Touch touch, string move, Grade grade, float error)
        {
            Touches[p.Team]++;
            Touches[1 - p.Team] = 0;
            crossedOutside = false;     // it was still played, so the rally goes on
            LastToucher = p;
            LastTouch = touch;
            LastTouchTeam = p.Team;
            LastTouchTime = Time;
            TouchCount++;
            RallyTouches++;
            Touched?.Invoke(new TouchEvent { Touch = touch, Move = move, Grade = grade, Player = p, Error = error });
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Turns an aim direction into a landing spot on the other side.</summary>
        public static Vector3 AimPoint(int team, Vector2 aim)
        {
            float x = Math.Clamp(aim.X, -1, 1) * 3.3f;
            float depth = 5f + Math.Clamp(aim.Y, -1, 1) * 2.3f;
            return new Vector3(x, Ball.Radius, -Court.Side(team) * depth);
        }

        /// <summary>Where a perfectly timed hit would land.</summary>
        public static Vector3 HitTarget(Player p, HitKind kind, Vector2 aim)
        {
            HitMove move = Moves.Get(kind);
            float x = Math.Clamp(aim.X, -1, 1) * 3.3f;
            if (kind == HitKind.Cut) x = aim.X < 0 ? -3.4f : 3.4f;
            if (kind == HitKind.Poke) x = Math.Clamp(p.Position.X + aim.X * 2f, -3.4f, 3.4f);
            float depth = move.Depth + Math.Clamp(aim.Y, -1, 1) * move.DepthRange;
            return new Vector3(x, Ball.Radius, -Court.Side(p.Team) * depth);
        }

        /// <summary>Puts the match in the middle of a rally, so a test can check one play.</summary>
        internal void SetUpRally(Vector3 ball, Vector3 velocity, int team, int touches, Player lastToucher)
        {
            Phase = Phase.Rally;
            Ball.Position = ball;
            Ball.Velocity = velocity;
            holdFor = 0;
            Touches[team] = touches;
            Touches[1 - team] = 0;
            LastToucher = lastToucher;
            LastTouch = Touch.Pass;
            LastTouchTeam = lastToucher.Team;
            LastTouchTime = Time;
            TouchCount++;
            foreach (Player p in Players)
            {
                p.ClearActions();
                p.Receive.Clear();
            }
        }

        /// <summary>A mistimed hit loses height at the net, so it can catch the tape.</summary>
        float NetError(Grade grade, PlayerStats stats)
        {
            float size = stats.HitScatter / 1.2f;
            switch (grade)
            {
                case Grade.Perfect: return 0f;
                case Grade.Good: return Range(-0.12f, 0.2f) * size;
                case Grade.Okay: return Range(-0.35f, 0.45f) * size;
                default: return Range(-0.8f, 0.9f) * size;
            }
        }

        Vector3 Scatter(Vector3 target, float radius)
        {
            target.X += Gaussian() * radius * 0.6f;
            target.Z += Gaussian() * radius * 0.6f;
            return target;
        }

        float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        float Gaussian()
        {
            double u = 1 - random.NextDouble(), v = random.NextDouble();
            return (float)(Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v));
        }

        static Vector2 LimitLength(Vector2 v, float max)
        {
            float length = v.Length();
            return length > max ? v * (max / length) : v;
        }
    }
}
