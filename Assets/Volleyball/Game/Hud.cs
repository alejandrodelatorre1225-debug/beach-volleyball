using UnityEngine;
using Volleyball.Core;
using Pose = Volleyball.Core.Pose;
using Touch = Volleyball.Core.Touch;

namespace Volleyball.Game
{
    /// <summary>Score, timing meter, shot grades and the controls reminder.</summary>
    public class Hud
    {
        const float MeterSeconds = 0.8f;    // how far ahead the timing meter starts

        readonly Match match;
        readonly HumanTeam human;
        readonly Camera camera;
        GUIStyle score, label, popup, hint;
        TouchEvent lastTouch;
        float lastTouchAt = -10;

        public Hud(Match match, HumanTeam human, Camera camera)
        {
            this.match = match;
            this.human = human;
            this.camera = camera;
            match.Touched += e =>
            {
                if (e.Player.Team != 0) return;
                lastTouch = e;
                lastTouchAt = Time.time;
            };
        }

        public void Draw(bool keyboard)
        {
            if (score == null) MakeStyles();
            float unit = Screen.height / 720f;
            score.fontSize = (int)(30 * unit);
            label.fontSize = (int)(18 * unit);
            popup.fontSize = (int)(26 * unit);
            hint.fontSize = (int)(15 * unit);

            DrawScore(unit);
            DrawMeter(unit);
            DrawGrade(unit);

            string help = keyboard
                ? "WASD move and aim   |   J pass / set   |   Shift + J quick set   |   Space dive   |   K near net: block   |   Q switch   |   T one / both players   |   R restart\nHold and release K: hard hit or serve   |   Hold and release L: roll shot, or cut shot with A / D   |   Tap L: poke"
                : "Left stick move and aim   |   A / Cross pass, set   |   RB / R1 + A / Cross quick set   |   Y / Triangle dive   |   X / Square near net: block   |   LB / L1 switch   |   D-pad up: one / both players\nHold and release X / Square: hard hit or serve   |   Hold and release B / Circle: roll shot, or cut shot with stick sideways   |   Tap B / Circle: poke";
            Shadowed(new Rect(0, Screen.height - 54 * unit, Screen.width, 48 * unit), help, hint, Color.white);
        }

        void DrawScore(float unit)
        {
            var box = new Rect(Screen.width / 2f - 170 * unit, 14 * unit, 340 * unit, 48 * unit);
            Fill(box, new Color(0.04f, 0.07f, 0.13f, 0.8f));
            Fill(new Rect(box.x, box.y, 6 * unit, box.height), GameColors.Home);
            Fill(new Rect(box.xMax - 6 * unit, box.y, 6 * unit, box.height), GameColors.Away);
            Shadowed(box, $"YOU   {match.Score[0]}  -  {match.Score[1]}   CPU", score, Color.white);

            string message = null;
            if (match.Phase == Phase.PointOver)
                message = (match.PointWinner == 0 ? "Your point" : "CPU point") + (match.PointReason == PointReason.Out ? " (out)" : "");
            else if (match.Phase == Phase.Serving)
                message = match.ServingTeam == 0 ? "Your serve" : "CPU serve";
            Shadowed(new Rect(16 * unit, 14 * unit, 420 * unit, 26 * unit),
                human.TeammatePlays ? "Playing one: CPU teammate helps" : "Playing both", hint, Color.white);
            if (message != null)
                Shadowed(new Rect(0, box.yMax + 6 * unit, Screen.width, 30 * unit), message, label, Color.white);
        }

        /// <summary>Fills toward the green zone. Press pass, or release a hit, when the bar is in the green.</summary>
        void DrawMeter(float unit)
        {
            Player p = human.Active;
            float fill, sweet, window;
            if (match.Phase == Phase.Serving && match.Server == p && p.Pose == Pose.ServeLoad)
            {
                fill = match.ServeMeter / 1.1f;
                sweet = Match.ServeSweetSpot / 1.1f;
                window = Timing.PerfectWindow * 0.7f * PlayerStats.WindowScale(p.Stats.Accuracy) / Match.ServeMeterSeconds / 1.1f;
            }
            else if (match.CanTouch(p) && match.BallComingTo(0))
            {
                bool hitting = p.IsLoadingAttack;
                float left = hitting ? match.TimeToAttack(p) : match.TimeToPass(p);
                if (float.IsNaN(left) || left > MeterSeconds || left < -0.25f) return;
                int skill = hitting ? p.Stats.Accuracy : match.Touches[0] == 1 ? p.Stats.Setting : p.Stats.Passing;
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
            Vector3 at = camera.WorldToScreenPoint(new Vector3(p.X, p.Y + 2.4f, p.Z));
            color.a = Mathf.Clamp01((1.1f - age) * 3);
            Shadowed(new Rect(at.x - 200 * unit, Screen.height - at.y - (30 + 40 * age) * unit, 400 * unit, 40 * unit), text, popup, color);
        }

        void MakeStyles()
        {
            score = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            label = new GUIStyle(score);
            popup = new GUIStyle(score);
            hint = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
        }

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
        public static readonly Color Home = new Color(0.12f, 0.45f, 0.95f);
        public static readonly Color Away = new Color(0.93f, 0.28f, 0.2f);
    }
}
