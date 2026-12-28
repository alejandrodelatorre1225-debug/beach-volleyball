namespace Volleyball.Screens
{
    public enum Device { Keyboard, Xbox, PlayStation, Phone }

    /// <summary>One line on the controls list. Text in [brackets] is drawn as a button.</summary>
    public class ControlRow
    {
        public readonly string Action, Note;
        readonly string keyboard, xbox, playStation, phone;

        public ControlRow(string action, string note, string keyboard, string xbox, string playStation, string phone)
        {
            Action = action;
            Note = note;
            this.keyboard = keyboard;
            this.xbox = xbox;
            this.playStation = playStation;
            this.phone = phone;
        }

        public string Buttons(Device device) =>
            device == Device.Keyboard ? keyboard : device == Device.Xbox ? xbox : device == Device.PlayStation ? playStation : phone;
    }

    public class ControlGroup
    {
        public string Title;
        public ControlRow[] Rows;
    }

    /// <summary>Every control in the game. The pause screen is drawn from this list.</summary>
    public static class ControlList
    {
        public static readonly ControlGroup[] Groups =
        {
            new ControlGroup
            {
                Title = "Move",
                Rows = new[]
                {
                    new ControlRow("Move and aim", "Let go to run to the ball", "[W] [A] [S] [D]", "[Left stick]", "[Left stick]", "[Left thumb]"),
                    new ControlRow("Switch player", "The computer plays your teammate", "[Q]", "[LB]", "[L1]", "[Switch]"),
                }
            },
            new ControlGroup
            {
                Title = "Pass and set",
                Rows = new[]
                {
                    new ControlRow("Pass or set", "Press in the green", "[J]", "[A]", "[Cross]", "[Pass]"),
                    new ControlRow("Quick set", "Low and fast", "[Shift] + [J]", "[RB] + [A]", "[R1] + [Cross]", "[Quick set]"),
                    new ControlRow("Shoot set", "Quick set while aiming at a sideline", "[Shift] + [J]", "[RB] + [A]", "[R1] + [Cross]", "[Quick set]"),
                }
            },
            new ControlGroup
            {
                Title = "Serve and hit",
                Rows = new[]
                {
                    new ControlRow("Serve or hard hit", "Release in the green", "Hold [K]", "Hold [X]", "Hold [Square]", "Hold [Hit]"),
                    new ControlRow("Pick a serve", "Before you serve: standing, jump, sky", "[Q] [E]", "[LB] [RB]", "[L1] [R1]", "[Switch]"),
                    new ControlRow("Roll shot", "Over the block and deep", "Hold [L]", "Hold [B]", "Hold [Circle]", "Hold [Soft]"),
                    new ControlRow("Cut shot", "Roll shot while aiming at a sideline", "Hold [L]", "Hold [B]", "Hold [Circle]", "Hold [Soft]"),
                    new ControlRow("Poke", "Short, and needs no timing", "Tap [L]", "Tap [B]", "Tap [Circle]", "Tap [Soft]"),
                }
            },
            new ControlGroup
            {
                Title = "Defend",
                Rows = new[]
                {
                    new ControlRow("Dive", "Goes the way you steer", "[Space]", "[Y]", "[Triangle]", "[Dive]"),
                    new ControlRow("Block", "Jump when you're near the net", "[K]", "[X]", "[Square]", "[Hit]"),
                }
            },
        };
    }
}
