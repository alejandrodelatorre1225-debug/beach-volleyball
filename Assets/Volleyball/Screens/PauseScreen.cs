using System;
using System.Collections.Generic;

namespace Volleyball.Screens
{
    public enum PauseChoice { None, Resume, Restart, SwitchMode, Camera, Sound, Window, Leave }

    /// <summary>The pause menu: what's on it, how to move around it, and how it's laid out.</summary>
    public class PauseScreen : IScreen
    {
        const float MenuX = 130, MenuWidth = 430, ItemTop = 360;

        readonly ButtonColumn buttons = new ButtonColumn(MenuX, ItemTop, MenuWidth, 70, 10);
        readonly SoundPanel sound;
        PauseChoice[] items;

        /// <param name="levels">The same levels the title's sound page changes.</param>
        public PauseScreen(SoundLevels levels = null)
        {
            sound = new SoundPanel(levels ?? new SoundLevels(), MenuX, ItemTop, MenuWidth);
            Open(Device.Keyboard);
        }

        /// <summary>True while the sliders are up in place of the list.</summary>
        public bool SoundOpen { get; private set; }

        public Device Device { get; private set; }
        public bool OnePlayer, FullScreen, SideCamera;
        public string Score = "";
        /// <summary>The person's own character in a career, who is the one they play when they play as one.</summary>
        public string OwnName;

        /// <param name="canSwitch">True when one person plays both teammates, so they can choose to stay as one.</param>
        public void Open(Device device, bool canSwitch = true)
        {
            items = canSwitch
                ? new[] { PauseChoice.Resume, PauseChoice.Camera, PauseChoice.SwitchMode, PauseChoice.Sound, PauseChoice.Window, PauseChoice.Restart, PauseChoice.Leave }
                : new[] { PauseChoice.Resume, PauseChoice.Camera, PauseChoice.Sound, PauseChoice.Window, PauseChoice.Restart, PauseChoice.Leave };
            buttons.Labels = Array.ConvertAll(items, Label);
            buttons.Selected = 0;
            SoundOpen = false;
            Device = device;
        }

        public int Selected => buttons.Selected;
        public void Move(int step)
        {
            if (SoundOpen) sound.Move(step);
            else buttons.Move(step);
        }

        /// <summary>Changes the slider, or which controller the list of controls is for.</summary>
        public void Side(int step)
        {
            if (SoundOpen) sound.Side(step);
            else Device = ControlsPanel.Next(Device, step);
        }

        public void OpenSound()
        {
            SoundOpen = true;
            sound.Open();
        }

        public void CloseSound() => SoundOpen = false;
        public void ConfirmSound(bool mouse) => sound.Confirm(mouse);

        public PauseChoice Choose() => items[buttons.Selected];

        /// <summary>Selects whatever the mouse is over. Returns true if that's a menu item.</summary>
        public bool Point(float x, float y) => SoundOpen ? sound.Point(x, y) : buttons.Point(x, y);

        public Device? TabAt(float x, float y) => ControlsPanel.TabAt(x, y);
        public void Show(Device device) => Device = device;

        public void Draw(ISurface surface)
        {
            Look.Cover(surface, Look.Backdrop);
            Look.Title(surface, "Paused", Score, MenuX, 166);
            string help;
            if (SoundOpen)
            {
                sound.Draw(surface);
                help = $"Left and right to change, {Look.BackName(Device)} to go back";
            }
            else
            {
                buttons.Labels = Array.ConvertAll(items, Label);
                buttons.Draw(surface);
                help = $"{Look.ConfirmName(Device)} to choose, {Look.BackName(Device)} to resume";
            }
            surface.Text(help, MenuX, (SoundOpen ? sound.Bottom : buttons.Bottom) + 10, MenuWidth, 34, 24, false, Align.Left, Look.Soft);
            ControlsPanel.Draw(surface, Device);
        }

        string Label(PauseChoice choice)
        {
            switch (choice)
            {
                case PauseChoice.Resume: return "Resume";
                case PauseChoice.Restart: return "Restart match";
                case PauseChoice.Camera: return SideCamera ? "Camera: from the side" : "Camera: from behind";
                case PauseChoice.Window: return Look.WindowLabel(FullScreen);
                case PauseChoice.Sound: return "Sound";
                case PauseChoice.Leave: return "Leave match";
                default: return OnePlayer ? OwnName != null ? "Playing: only " + OwnName : "Playing: one player" : "Playing: both players";
            }
        }
    }

    /// <summary>The list of controls, with a tab for each kind of controller.</summary>
    static class ControlsPanel
    {
        const float ListX = 650, ListWidth = 1140, ListTop = 90, ListHeight = 900;
        const float TabWidth = 170;
        static readonly string[] Tabs = { "Keyboard", "Xbox", "PS5", "iPhone" };
        static readonly Tint White = Look.White, Soft = Look.Soft, Key = new Tint(0xF2F6FA), KeyEdge = new Tint(0x8FA5BA);

        static float TabX(int i) => ListX + ListWidth - 40 - (Tabs.Length - i) * (TabWidth + 10) + 10;

        public static Device Next(Device device, int step) => (Device)(((int)device + step + Tabs.Length) % Tabs.Length);

        /// <summary>Returns the device tab under the mouse, or null.</summary>
        public static Device? TabAt(float x, float y)
        {
            for (int i = 0; i < Tabs.Length; i++)
                if (x >= TabX(i) && x <= TabX(i) + TabWidth && y >= ListTop + 28 && y <= ListTop + 80) return (Device)i;
            return null;
        }

        public static void Draw(ISurface surface, Device device)
        {
            surface.Box(ListX, ListTop, ListWidth, ListHeight, 26, Look.Panel);
            surface.Text("Controls", ListX + 40, ListTop + 24, 400, 60, 42, true, Align.Left, White);
            for (int i = 0; i < Tabs.Length; i++)
            {
                bool open = i == (int)device;
                surface.Box(TabX(i), ListTop + 28, TabWidth, 52, 26, open ? White : Look.Idle);
                surface.Text(Tabs[i], TabX(i), ListTop + 28, TabWidth, 52, 24, true, Align.Center, open ? Look.Dark : Soft);
            }

            const float rowHeight = 47, titleHeight = 39, groupGap = 14;
            float y = ListTop + 100;
            foreach (ControlGroup group in ControlList.Groups)
            {
                surface.Text(group.Title, ListX + 40, y, 500, titleHeight, 22, true, Align.Left, Look.Sun);
                y += titleHeight;
                foreach (ControlRow row in group.Rows)
                {
                    surface.Text(row.Action, ListX + 40, y, 280, rowHeight, 28, true, Align.Left, White);
                    DrawButtons(surface, row.Buttons(device), ListX + 330, y, rowHeight);
                    surface.Text(row.Note, ListX + 665, y, ListWidth - 695, rowHeight, 24, false, Align.Left, Soft);
                    y += rowHeight;
                }
                y += groupGap;
            }
        }

        static void DrawButtons(ISurface surface, string text, float x, float y, float rowHeight)
        {
            const int size = 23;
            const float height = 38;
            float top = y + (rowHeight - height) / 2;
            foreach (string part in Split(text))
            {
                if (part[0] != '[')
                {
                    float plain = surface.Measure(part, size, false);
                    surface.Text(part, x, y, plain + 8, rowHeight, size, false, Align.Left, Soft);
                    x += plain + 10;
                    continue;
                }
                string name = part.Trim('[', ']');
                float width = Math.Max(height, surface.Measure(name, size, true) + 24);
                surface.Box(x, top + 3, width, height, 9, KeyEdge);
                surface.Box(x, top, width, height - 1, 9, Key);
                surface.Text(name, x, top - 1, width, height, size, true, Align.Center, ButtonColor(name));
                x += width + 8;
            }
        }

        /// <summary>Face buttons keep the colors they have on the controller.</summary>
        static Tint ButtonColor(string name)
        {
            switch (name)
            {
                case "Cross": return new Tint(0x2F62C9);
                case "Circle": return new Tint(0xC93434);
                case "Square": return new Tint(0xB0418F);
                case "Triangle": return new Tint(0x17845C);
                case "Pass": return new Tint(0x2F62C9);
                case "Hit": return new Tint(0xC93434);
                case "Soft": return new Tint(0x17845C);
                case "Dive": return new Tint(0x9A6A00);
                default: return Look.Dark;
            }
        }

        static IEnumerable<string> Split(string text)
        {
            int i = 0;
            while (i < text.Length)
            {
                if (text[i] == ' ') { i++; continue; }
                int end = text[i] == '[' ? text.IndexOf(']', i) + 1 : text.IndexOf(' ', i);
                if (end <= 0) end = text.Length;
                yield return text.Substring(i, end - i);
                i = end;
            }
        }
    }
}
