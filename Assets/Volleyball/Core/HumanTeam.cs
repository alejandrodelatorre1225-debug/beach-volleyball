using System;
using System.Numerics;

namespace Volleyball.Core
{
    /// <summary>One person's controller, already turned into court directions.</summary>
    public struct PadState
    {
        public Vector2 Stick;       // X is court right, Y is toward team 1's side, whichever way the camera looks
        public bool PassPressed;
        public bool AttackHeld;
        public bool Soft;
        public bool DivePressed;
        public bool Quick;
        public bool SwitchPressed;
        public bool ModePressed;
        public int NextServe;       // 1 or -1 to pick another serve
    }

    /// <summary>
    /// Lets one person play both teammates, or stay as one of them.
    /// Playing both: control jumps to whoever should play the ball next.
    /// Staying as one: the computer plays the teammate, including its passes, sets, hits and serves.
    /// With a friend on the same team, each person has their own HumanTeam and only drives one player.
    /// </summary>
    public class HumanTeam
    {
        const float StickDeadZone = 0.2f;
        const float TapSeconds = 0.2f;

        readonly Match match;
        readonly int team;
        readonly ComputerPlayer[] helpers = new ComputerPlayer[2];
        int seenTouch = -1;
        bool stayThisRally;
        bool wasServing;
        bool poking;
        float softHeld;
        bool wasDefending;
        int firstTouch;
        int movedOn = -1;       // the touch during which the person last moved by themselves

        public Player Active { get; private set; }
        /// <summary>True if the person chose to stay as one player for the whole match.</summary>
        public bool OnePlayer { get; set; }
        /// <summary>True while the computer is playing the teammate's touches.</summary>
        public bool TeammatePlays => only != null || OnePlayer || stayThisRally;
        /// <summary>True while the person is loading a hit or serve.</summary>
        public bool Aiming => Active.IsLoadingAttack || Active.Pose == Pose.ServeLoad;
        /// <summary>True while the person is about to serve and has more than one kind to choose from.</summary>
        public bool PickingServe => match.Phase == Phase.Serving && match.Server == Active && Active.Pose == Pose.ServeReady
            && (Active.Stats.Can(ServeKind.Jump) || Active.Stats.Can(ServeKind.Sky));
        /// <summary>Where a perfectly timed hit or serve would land.</summary>
        public Vector3 AimSpot { get; private set; }
        public HitKind Shot { get; private set; }
        /// <summary>The size of the timing window for the pass, set or hit the person is about to make, for the green zone.</summary>
        public float Window => Active.IsLoadingAttack ? Match.HitWindow(Active, Shot) : match.PassWindow(Active, pressed);
        PlayerInput pressed;
        /// <summary>How hard the player runs to the ball when the stick is let go. 0 turns the help off.</summary>
        public float RunAssist = 0.85f;

        readonly Player only;
        /// <summary>The person's own character. Set in a career, where playing as only one player always means this one.</summary>
        public Player Own;

        /// <param name="only">The one player this person controls, when a friend controls the other. Leave out to play both.</param>
        public HumanTeam(Match match, int team, int seed, Player only = null)
        {
            this.only = only;
            this.match = match;
            this.team = team;
            for (int i = 0; i < 2; i++) helpers[i] = new ComputerPlayer(match, match.TeamPlayer(team, i), seed + i);
            Active = only ?? match.TeamPlayer(team, 0);
        }

        /// <summary>Fills in the inputs for the players this person looks after.</summary>
        public void Apply(PadState pad, PlayerInput[] inputs)
        {
            // The same buttons that switch players pick the serve while there's one to pick.
            if (PickingServe) pad.SwitchPressed = false;
            else pad.NextServe = 0;
            if (only == null)
            {
                if (pad.ModePressed) OnePlayer = !OnePlayer;
                ChooseActive(pad.SwitchPressed);
                inputs[match.Teammate(Active).Id] = ThinkForMate();
            }
            inputs[Active.Id] = Drive(pad);
        }

        PlayerInput ThinkForMate()
        {
            Player mate = match.Teammate(Active);
            // A teammate who plays along takes whichever place the person leaves open: the net or the back.
            float fromNet = Math.Abs(Active.Position.Z);
            if (!TeammatePlays) helpers[mate.Id % 2].AtNet = null;
            else if (fromNet < 2.2f) helpers[mate.Id % 2].AtNet = false;
            else if (fromNet > 3f || helpers[mate.Id % 2].AtNet == null) helpers[mate.Id % 2].AtNet = true;
            PlayerInput help = helpers[mate.Id % 2].Think();
            // The teammate always blocks alone. Unless the person is staying as one player, they make every other play.
            bool ourBall = match.Phase != Phase.Rally || match.BallComingTo(team);
            if (ourBall && !TeammatePlays)
            {
                help.PassPressed = false;
                help.AttackHeld = false;
            }
            return help;
        }

        PlayerInput Drive(PadState pad)
        {
            bool stickUsed = pad.Stick.Length() > StickDeadZone;
            Vector2 stick = stickUsed ? pad.Stick : Vector2.Zero;
            bool aiming = Active.Pose == Pose.SetArmed;
            // A new turn on defense starts when the ball goes over.
            bool defending = !match.BallComingTo(team);
            if (defending && !wasDefending) firstTouch = match.TouchCount;
            wasDefending = defending;
            if (stickUsed && defending) movedOn = match.TouchCount;
            Vector2 move = stick;
            if ((!stickUsed || aiming) && match.Phase == Phase.Rally)
                move = HelpRun() * RunAssist;

            float forward = -Court.Side(team);
            var aim = new Vector2(stick.X, stick.Y * forward);
            bool attackHeld = ChooseShot(pad, aim);
            AimSpot = match.Phase == Phase.Serving ? Match.AimPoint(team, aim) : Match.HitTarget(Active, Shot, aim);
            return pressed = new PlayerInput
            {
                Move = move,
                Aim = aim,
                PassPressed = pad.PassPressed,
                AttackHeld = attackHeld,
                Hit = Shot,
                DivePressed = pad.DivePressed,
                QuickSet = pad.Quick,
                NextServe = pad.NextServe
            };
        }

        /// <summary>
        /// Runs for the person while the stick is let go. Someone who plays one player has no fixed job on defense:
        /// until they move, they wait on their own side of the court, and once they've moved they stay where they stopped.
        /// </summary>
        Vector2 HelpRun()
        {
            ComputerPlayer helper = helpers[Active.Id % 2];
            if (!TeammatePlays || match.BallComingTo(team)) return helper.PositionMove();
            if (movedOn >= firstTouch) return Vector2.Zero;
            float half = Active.Id % 2 == 0 ? -1.9f : 1.9f;
            var to = new Vector2(half - Active.Position.X, Court.Side(team) * 4f - Active.Position.Z);
            return to.Length() < 0.1f ? Vector2.Zero : to / Math.Max(0.6f, to.Length());
        }

        /// <summary>
        /// Works out the type of hit. Holding the soft button is a roll shot, or a cut shot with the stick to the side.
        /// Tapping it is a poke, which finishes by itself. Returns whether the hit is still being held.
        /// </summary>
        bool ChooseShot(PadState pad, Vector2 aim)
        {
            if (!Active.IsLoadingAttack) poking = false;
            bool tapped = !pad.AttackHeld && softHeld > 0 && softHeld < TapSeconds;
            if (tapped && Active.IsLoadingAttack) poking = true;
            softHeld = pad.AttackHeld && pad.Soft ? softHeld + Match.TickSeconds : 0;

            if (poking)
            {
                Shot = HitKind.Poke;
                return match.TimeToAttack(Active) > 0;
            }
            if (pad.AttackHeld)
                Shot = !pad.Soft ? HitKind.Hard : Math.Abs(aim.X) > 0.7f && aim.Y < 0.5f ? HitKind.Cut : HitKind.Roll;
            return pad.AttackHeld;
        }

        void ChooseActive(bool switchPressed)
        {
            bool serving = match.Phase == Phase.Serving;
            if (serving && !wasServing)
            {
                stayThisRally = false;
                seenTouch = -1;
                if (match.Server.Team == team && !OnePlayer) Active = match.Server;
            }
            wasServing = serving;
            // Once the ball is tossed, whoever threw it finishes the serve.
            if (serving && (Active.Pose == Pose.ServeLoad || Active.Pose == Pose.Serve)) return;

            if (OnePlayer && Own != null)
            {
                Active = Own;
                return;
            }
            if (switchPressed)
            {
                // Picking a player means the person wants to stay there, so the teammate covers the rest of the rally.
                Active = match.Teammate(Active);
                stayThisRally = true;
            }
            if (serving || TeammatePlays || seenTouch == match.TouchCount) return;

            seenTouch = match.TouchCount;
            Player first = match.TeamPlayer(team, 0), second = match.TeamPlayer(team, 1);
            if (match.BallComingTo(team))
                Active = helpers[0].ShouldPlayBall(first) ? first : second;
            else
                Active = helpers[0].IsBlocker(first) ? second : first;
        }
    }
}
