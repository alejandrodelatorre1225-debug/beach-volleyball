using UnityEngine;
using Volleyball.Core;
using Volleyball.Screens;
using Pose = Volleyball.Core.Pose;
using Touch = Volleyball.Core.Touch;

namespace Volleyball.Game
{
    /// <summary>Score, timing meter and shot grades.</summary>
    public class Hud
    {
        const float PauseHintSeconds = 8f;
        const float MeterSeconds = 0.8f;    // how far ahead the timing meter starts

        readonly Match match;
        readonly MatchSetup setup;
        readonly HumanTeam[] people;
        readonly Camera camera;
        GUIStyle score, label, popup, hint;
        TouchEvent lastTouch;
        float lastTouchAt = -10;
        readonly float startedAt = Time.time;

        public Hud(Match match, MatchSetup setup, HumanTeam[] people, Camera camera)
        {
            this.match = match;
            this.setup = setup;
            this.people = people;
            this.camera = camera;
            match.Touched += e =>
            {
                if (setup.Mode != GameMode.Versus && e.Player.Team != 0) return;
                lastTouch = e;
                lastTouchAt = Time.time;
            };
        }

        public void Draw(Device device)
        {
            if (score == null) MakeStyles();
            // Sized to the window, and smaller in a narrow one so the corners stay clear of the score.
            float unit = Mathf.Min(Screen.height / 720f, Screen.width / 1100f);
            score.fontSize = (int)(30 * unit);
            label.fontSize = (int)(18 * unit);
            popup.fontSize = (int)(22 * unit);
            hint.fontSize = (int)(17 * unit);

            DrawScore(unit);
            foreach (HumanTeam person in people) DrawMeter(unit, person);
            DrawServes(unit, device);
            DrawHighBall(unit);
            DrawGrade(unit);

            // A short reminder at the start of a match, then the screen stays clear.
            float left = PauseHintSeconds - (Time.time - startedAt);
            if (left <= 0) return;
            string help = device == Device.Keyboard ? "Esc: pause, controls and camera"
                : device == Device.Xbox ? "Menu button: pause, controls and camera"
                : device == Device.PlayStation ? "Options button: pause, controls and camera" : "Pause button: pause, controls and camera";
            hint.alignment = TextAnchor.MiddleRight;
            Shadowed(new Rect(Screen.width - 416 * unit, 14 * unit, 400 * unit, 26 * unit), help, hint, new Color(1, 1, 1, Mathf.Clamp01(left)));
            hint.alignment = TextAnchor.MiddleLeft;
        }

        string Whose(int team) => setup.Mode == GameMode.Versus ? team == 0 ? "Blue" : "Red" : team == 0 ? "Your" : "CPU";

        void DrawScore(float unit)
        {
            // Both names get the width of the longer one, so the score stays in the middle.
            float name = Mathf.Max(WidthOf(setup.HomeName, score), WidthOf(setup.AwayName, score)) + 40 * unit;
            float points = WidthOf("88  -  88", score) + 8 * unit;
            var box = new Rect(Screen.width / 2f - name - points / 2, 14 * unit, name * 2 + points, 48 * unit);
            Fill(box, new Color(0.04f, 0.07f, 0.13f, 0.8f));
            Fill(new Rect(box.x, box.y, 6 * unit, box.height), GameColors.Home);
            Fill(new Rect(box.xMax - 6 * unit, box.y, 6 * unit, box.height), GameColors.Away);
            Shadowed(new Rect(box.x, box.y, name, box.height), setup.HomeName, score, Color.white);
            Shadowed(new Rect(box.x + name, box.y, points, box.height), $"{match.Score[0]}  -  {match.Score[1]}", score, Color.white);
            Shadowed(new Rect(box.xMax - name, box.y, name, box.height), setup.AwayName, score, Color.white);

            string message = null;
            if (match.Phase == Phase.PointOver)
                message = Whose(match.PointWinner) + (match.Winner >= 0 ? " match" : " point") + (match.PointReason == PointReason.Out ? " (out)" : "");
            else if (match.Phase == Phase.Serving)
                message = Whose(match.ServingTeam) + " serve" + (match.MatchPoint ? "   MATCH POINT" : "");
            string note = setup.Mode != GameMode.Solo ? $"First to {match.PointsToWin}"
                : people[0].TeammatePlays ? "You play one, CPU plays the other" : "You play both";
            var tag = new Rect(16 * unit, 14 * unit, WidthOf(note, hint) + 28 * unit, 34 * unit);
            Fill(tag, new Color(0.04f, 0.07f, 0.13f, 0.8f));
            Fill(new Rect(tag.x, tag.y, 4 * unit, tag.height), GameColors.FirstPerson);
            Shadowed(new Rect(tag.x + 14 * unit, tag.y, tag.width, tag.height), note, hint, Color.white);
            if (message != null)
                Shadowed(new Rect(0, box.yMax + 6 * unit, Screen.width, 30 * unit), message, label, Color.white);
        }

        /// <summary>Fills toward the green zone. Press pass, or release a hit, when the bar is in the green.</summary>
        void DrawMeter(float unit, HumanTeam human)
        {
            Player p = human.Active;
            float fill, sweet, window;
            if (match.Phase == Phase.Serving && match.Server == p && p.Pose == Pose.ServeLoad)
            {
                fill = match.ServeMeter / 1.1f;
                sweet = Match.ServeSweetSpot / 1.1f;
                window = Timing.PerfectWindow * Match.ServeWindow(p) / Match.MeterSeconds(p.Serve) / 1.1f;
            }
            else if (match.CanTouch(p) && match.BallComingTo(p.Team))
            {
                bool hitting = p.IsLoadingAttack;
                float left = hitting ? match.TimeToAttack(p) : match.TimeToPass(p);
                if (float.IsNaN(left) || left > MeterSeconds || left < -0.25f) return;
                int skill = hitting ? p.Stats.Accuracy : match.Touches[p.Team] == 1 ? p.Stats.Setting : p.Stats.Passing;
                sweet = 0.8f;
                fill = sweet * (1 - left / MeterSeconds);
                window = Timing.PerfectWindow * PlayerStats.WindowScale(skill) / MeterSeconds * sweet;
            }
            else
            {
                return;
            }

            Vector3 at = camera.WorldToScreenPoint(new Vector3(p.Position.X, p.Position.Y + 1.2f, p.Position.Z));
            float height = 110 * unit, width = 14 * unit;
            var bar = new Rect(at.x + 46 * unit, Screen.height - at.y - height / 2, width, height);
            Fill(new Rect(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6), new Color(0, 0, 0, 0.7f));
            fill = Mathf.Clamp01(fill);
            bool green = Mathf.Abs(fill - sweet) <= window;
            Fill(new Rect(bar.x, bar.yMax - bar.height * fill, bar.width, bar.height * fill), green ? Color.white : new Color(1f, 0.75f, 0.2f));
            Fill(new Rect(bar.x - 4 * unit, bar.yMax - bar.height * (sweet + window), bar.width + 8 * unit, bar.height * window * 2),
                new Color(0.2f, 0.95f, 0.35f, 0.85f));
        }

        /// <summary>The serves this player can do, in the bottom right corner until the toss. Someone with only one has nothing to pick.</summary>
        void DrawServes(float unit, Device device)
        {
            HumanTeam person = null;
            foreach (HumanTeam p in people) if (p.PickingServe) person = p;
            if (person == null) return;

            Player server = person.Active;
            float gap = 8 * unit, height = 32 * unit, top = Screen.height - height - 18 * unit, x = Screen.width - 18 * unit;
            (string before, string after) = device == Device.Keyboard ? ("Q", "E") : device == Device.Xbox ? ("LB", "RB")
                : device == Device.PlayStation ? ("L1", "R1") : (null, "Switch");
            // From the right edge inwards: a button, the serves this player can do, and the other button.
            Key(after);
            for (int i = 2; i >= 0; i--)
            {
                var serve = (ServeKind)i;
                if (!server.Stats.Can(serve)) continue;
                string name = serve == ServeKind.Jump ? "Jump serve" : serve == ServeKind.Sky ? "Skyball" : "Standing";
                float width = WidthOf(name, label) + 30 * unit;
                var pill = new Rect(x - width, top, width, height);
                bool on = server.Serve == serve;
                Fill(pill, on ? new Color(1f, 0.79f, 0.2f, 0.95f) : new Color(0.04f, 0.07f, 0.13f, 0.8f));
                if (on)
                {
                    label.normal.textColor = new Color(0.04f, 0.07f, 0.13f);
                    GUI.Label(pill, name, label);
                }
                else Shadowed(pill, name, label, Color.white);
                x -= width + gap;
            }
            Key(before);

            void Key(string button)
            {
                if (button == null) return;
                float width = WidthOf(button, hint) + 12 * unit;
                hint.alignment = TextAnchor.MiddleCenter;
                Shadowed(new Rect(x - width, top, width, height), button, hint, Color.white);
                hint.alignment = TextAnchor.MiddleLeft;
                x -= width + gap;
            }
        }

        /// <summary>An arrow at the top of the screen while the ball is too high to see.</summary>
        void DrawHighBall(float unit)
        {
            if (match.Phase != Phase.Rally) return;
            var ball = match.Ball.Position;
            Vector3 at = camera.WorldToScreenPoint(new Vector3(ball.X, ball.Y, ball.Z));
            if (at.z < 0 || at.y < Screen.height + 6 * unit) return;
            float x = Mathf.Clamp(at.x, 60 * unit, Screen.width - 60 * unit), top = 104 * unit;
            for (int i = 0; i < 12; i++) Fill(new Rect(x - (i + 1) * unit, top + i * 1.4f * unit, (i + 1) * 2 * unit, 1.6f * unit), GameColors.FirstPerson);
            Shadowed(new Rect(x - 60 * unit, top + 18 * unit, 120 * unit, 26 * unit), $"{ball.Y:0} m", label, Color.white);
        }

        void DrawGrade(float unit)
        {
            float age = Time.time - lastTouchAt;
            if (age > 1.1f) return;
            Color color;
            switch (lastTouch.Grade)
            {
                case Grade.Perfect: color = new Color(0.3f, 1f, 0.45f); break;
                case Grade.Good: color = new Color(0.75f, 1f, 0.4f); break;
                case Grade.Okay: color = new Color(1f, 0.85f, 0.3f); break;
                default: color = new Color(1f, 0.4f, 0.35f); break;
            }
            string text = lastTouch.Grade.ToString().ToUpper();
            if (lastTouch.Touch == Touch.Block) text = lastTouch.Grade == Grade.Perfect ? "STUFF BLOCK" : "BLOCK TOUCH";
            else if (lastTouch.Error != 0 && lastTouch.Grade != Grade.Perfect) text += lastTouch.Error < 0 ? "  early" : "  late";

            if (lastTouch.Touch != Touch.Block) text = lastTouch.Move + "  " + text;

            var p = lastTouch.Player.Position;
            // On the sand under the player's feet, so it never covers the net, the ball or another player's face.
            Vector3 at = camera.WorldToScreenPoint(new Vector3(p.X, 0, p.Z));
            float fade = Mathf.Clamp01((1.1f - age) * 3);
            color.a = fade;
            float width = WidthOf(text, popup) + 28 * unit, height = 34 * unit;
            float left = Mathf.Clamp(at.x - width / 2, 8 * unit, Screen.width - width - 8 * unit);
            float top = Mathf.Min(Screen.height - at.y + 18 * unit, Screen.height - height - 8 * unit);
            var box = new Rect(left, top, width, height);
            Fill(box, new Color(0.04f, 0.07f, 0.13f, 0.75f * fade));
            Shadowed(box, text, popup, color);
        }

        void MakeStyles()
        {
            // Text stays on one line and is never cut off by its box.
            score = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            label = new GUIStyle(score);
            popup = new GUIStyle(score);
            hint = new GUIStyle(score) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Normal };
        }

        static float WidthOf(string text, GUIStyle style) => style.CalcSize(new GUIContent(text)).x;

        static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Shadowed(Rect rect, string text, GUIStyle style, Color color)
        {
            style.normal.textColor = new Color(0, 0, 0, color.a * 0.8f);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }
    }

    static class GameColors
    {
        public static readonly Color FirstPerson = new Color(1f, 0.85f, 0.1f);
        public static readonly Color SecondPerson = new Color(0.25f, 0.95f, 0.85f);
        public static readonly Color Home = new Color(0.12f, 0.45f, 0.95f);
        public static readonly Color Away = new Color(0.93f, 0.28f, 0.2f);
    }
}
