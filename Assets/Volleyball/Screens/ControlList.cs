namespace Volleyball.Screens
{
    public enum Device { Keyboard, Xbox, PlayStation }

    /// <summary>One line on the controls list. Text in [brackets] is drawn as a button.</summary>
    public class ControlRow
    {
        public readonly string Action, Note;
        readonly string keyboard, xbox, playStation;

        public ControlRow(string action, string note, string keyboard, string xbox, string playStation)
        {
            Action = action;
            Note = note;
            this.keyboard = keyboard;
            this.xbox = xbox;
            this.playStation = playStation;
        }

        public string Buttons(Device device) =>
            device == Device.Keyboard ? keyboard : device == Device.Xbox ? xbox : playStation;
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
                    new ControlRow("Move and aim", "Let go to run to the ball", "[W] [A] [S] [D]", "[Left stick]", "[Left stick]"),
                    new ControlRow("Switch player", "The computer plays your teammate", "[Q]", "[LB]", "[L1]"),
                }
            },
            new ControlGroup
            {
                Title = "Pass and set",
                Rows = new[]
                {
                    new ControlRow("Pass or set", "Press in the green", "[J]", "[A]", "[Cross]"),
                    new ControlRow("Quick set", "Low and fast", "[Shift] + [J]", "[RB] + [A]", "[R1] + [Cross]"),
                    new ControlRow("Shoot set", "Quick set while aiming left or right", "[Shift] + [J]", "[RB] + [A]", "[R1] + [Cross]"),
                }
            },
            new ControlGroup
            {
                Title = "Serve and hit",
                Rows = new[]
                {
                    new ControlRow("Serve or hard hit", "Release in the green", "Hold [K]", "Hold [X]", "Hold [Square]"),
                    new ControlRow("Roll shot", "Over the block and deep", "Hold [L]", "Hold [B]", "Hold [Circle]"),
                    new ControlRow("Cut shot", "Roll shot while aiming left or right", "Hold [L]", "Hold [B]", "Hold [Circle]"),
                    new ControlRow("Poke", "Short, and needs no timing", "Tap [L]", "Tap [B]", "Tap [Circle]"),
                }
            },
            new ControlGroup
            {
                Title = "Defend",
                Rows = new[]
                {
                    new ControlRow("Dive", "Goes the way you steer", "[Space]", "[Y]", "[Triangle]"),
                    new ControlRow("Block", "Jump when you're near the net", "[K]", "[X]", "[Square]"),
                }
            },
        };
    }
}
