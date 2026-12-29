using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using Volleyball.Core;
using Volleyball.Phone;
using Volleyball.Screens;

namespace Volleyball.Game
{
    /// <summary>Menu presses from any controller, the keyboard or the mouse this frame.</summary>
    public struct MenuInput
    {
        public bool Pause, Back, Confirm, Click, Window;
        public int Vertical, Horizontal;
        public bool MouseMoved;
        public Vector2 Mouse;
        /// <summary>-1 to 1, from the right stick or Q and E, to turn the player on show.</summary>
        public float Turn;
        /// <summary>The controller that pressed confirm.</summary>
        public int Person;
        public string PersonName;
    }

    /// <summary>
    /// Reads the keyboard, every game controller and every phone. Each has a number, so two people can each have their own.
    /// Button names follow position, so PS5 and Xbox controllers work the same way.
    /// </summary>
    public class Controllers : IDisposable
    {
        const int KeyboardId = 0;
        const int PhoneIds = 1 << 30;       // Unity numbers its own devices from 1
        const float StickDeadZone = 0.2f, FlickAt = 0.6f;

        class Source
        {
            public Device Kind;
            public string Name;
            public PadState State;
            public bool Seen;
            public Vector2 StickBefore;
        }

        readonly Dictionary<int, Source> sources = new Dictionary<int, Source>();
        readonly List<PhoneState> phones = new List<PhoneState>();
        readonly List<int> gone = new List<int>();
        PhoneServer server;
        MenuInput menu;
        int held;               // left or right on any controller this frame
        int heldBefore;
        float heldFor, nextRepeat;
        string typed = "";

        /// <summary>When on, holding left or right keeps going, for long lists of numbers.</summary>
        public bool Repeats;

        /// <summary>The kind of controller that was used last.</summary>
        public Device Device { get; private set; } = Device.Keyboard;
        /// <summary>The number of the controller that was used last.</summary>
        public int LastUsed { get; private set; }
        public int PhoneCount => phones.Count;
        /// <summary>Called with a controller's number when it is unplugged or a phone leaves.</summary>
        public event Action<int> Left;

        /// <summary>Starts listening for phones and returns the address for them to open.</summary>
        public string OpenToPhones()
        {
            if (server == null)
            {
                var starting = new PhoneServer();
                starting.Start();
                server = starting;
            }
            return server.Address;
        }

        public Controllers()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput += Typed;
        }

        void Typed(char letter) => typed += letter;

        /// <summary>The letters typed since the last call. A backspace is '\b'.</summary>
        public string TakeTyped()
        {
            string now = typed;
            typed = "";
            return now;
        }

        public void Dispose()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= Typed;
            server?.Dispose();
        }

        public bool Has(int id) => sources.ContainsKey(id);

        /// <summary>A connected controller that nobody is using, or -1. Phones come first, then game controllers.</summary>
        public int FindFree(Predicate<int> taken)
        {
            int best = -1;
            foreach (int id in sources.Keys)
                if (!taken(id)) best = Mathf.Max(best, id);
            return best;
        }

        /// <summary>Shows a line on someone's phone. Other controllers ignore it.</summary>
        public void Tell(int id, string text, Color color)
        {
            if (id >= PhoneIds) server?.Tell(id - PhoneIds, text, "#" + ColorUtility.ToHtmlStringRGB(color));
        }

        /// <summary>Call once per frame, before anything else.</summary>
        public MenuInput Read()
        {
            menu = new MenuInput();
            held = 0;
            foreach (Source source in sources.Values) source.Seen = false;
            ReadKeyboard();
            foreach (Gamepad pad in Gamepad.all) ReadPad(pad);
            ReadPhones();
            ReadMouse();
            Repeat();

            gone.Clear();
            foreach (KeyValuePair<int, Source> pair in sources)
                if (!pair.Value.Seen) gone.Add(pair.Key);
            foreach (int id in gone)
            {
                sources.Remove(id);
                Left?.Invoke(id);
            }
            return menu;
        }

        /// <summary>What one person's controller is doing. Quick presses stay until ClearPresses.</summary>
        public PadState Get(int id) => sources.TryGetValue(id, out Source source) ? source.State : default;

        /// <summary>Every controller together, for when one person plays alone.</summary>
        public PadState Everyone()
        {
            var all = new PadState();
            foreach (Source source in sources.Values)
            {
                PadState s = source.State;
                if (s.Stick.Length() > all.Stick.Length()) all.Stick = s.Stick;
                all.PassPressed |= s.PassPressed;
                all.AttackHeld |= s.AttackHeld;
                all.Soft |= s.Soft;
                all.DivePressed |= s.DivePressed;
                all.Quick |= s.Quick;
                all.SwitchPressed |= s.SwitchPressed;
                all.ModePressed |= s.ModePressed;
                if (s.NextServe != 0) all.NextServe = s.NextServe;
            }
            return all;
        }

        /// <summary>Quick presses stay waiting until a game tick has used them.</summary>
        public void ClearPresses()
        {
            foreach (Source source in sources.Values)
            {
                source.State.PassPressed = source.State.DivePressed = source.State.SwitchPressed = source.State.ModePressed = false;
                source.State.NextServe = 0;
                // A phone's quick set button is pass and quick together, so it also waits for a tick.
                if (source.Kind == Device.Phone) source.State.Quick = false;
            }
        }

        Source Find(int id, Device kind, string name)
        {
            if (!sources.TryGetValue(id, out Source source)) sources[id] = source = new Source { Kind = kind, Name = name };
            source.Seen = true;
            return source;
        }

        void Confirm(int id, Source source)
        {
            menu.Confirm = true;
            menu.Person = id;
            menu.PersonName = source.Name;
        }

        void ReadKeyboard()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            Source source = Find(KeyboardId, Device.Keyboard, "Keyboard");
            Vector2 stick = Vector2.zero;
            if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) stick.x += 1;
            if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) stick.x -= 1;
            if (keys.wKey.isPressed || keys.upArrowKey.isPressed) stick.y += 1;
            if (keys.sKey.isPressed || keys.downArrowKey.isPressed) stick.y -= 1;
            source.State.Stick = Vector2.ClampMagnitude(stick, 1).ToCore();
            if (stick.x != 0) held = stick.x > 0 ? 1 : -1;
            source.State.PassPressed |= keys.jKey.wasPressedThisFrame;
            source.State.SwitchPressed |= keys.qKey.wasPressedThisFrame;
            if (keys.qKey.wasPressedThisFrame) source.State.NextServe = -1;
            if (keys.eKey.wasPressedThisFrame) source.State.NextServe = 1;
            source.State.DivePressed |= keys.spaceKey.wasPressedThisFrame;
            source.State.ModePressed |= keys.tKey.wasPressedThisFrame;
            source.State.Quick = keys.leftShiftKey.isPressed;
            source.State.AttackHeld = keys.kKey.isPressed || keys.lKey.isPressed;
            source.State.Soft = keys.lKey.isPressed;
            if (keys.eKey.isPressed) menu.Turn += 1;
            if (keys.qKey.isPressed) menu.Turn -= 1;
            if (!keys.anyKey.wasPressedThisFrame) return;

            (Device, LastUsed) = (Device.Keyboard, KeyboardId);
            menu.Pause |= keys.escapeKey.wasPressedThisFrame || keys.pKey.wasPressedThisFrame;
            menu.Back |= keys.escapeKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame;
            menu.Window |= keys.f11Key.wasPressedThisFrame;
            // Alt and Enter together is Windows' own way to change full screen.
            if (keys.enterKey.wasPressedThisFrame && !keys.altKey.isPressed || keys.spaceKey.wasPressedThisFrame) Confirm(KeyboardId, source);
            if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) menu.Vertical = -1;
            if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) menu.Vertical = 1;
            if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) menu.Horizontal = -1;
            if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) menu.Horizontal = 1;
        }

        void ReadPad(Gamepad pad)
        {
            bool playStation = pad is DualShockGamepad;
            Source source = Find(pad.deviceId, playStation ? Device.PlayStation : Device.Xbox, playStation ? "PlayStation controller" : "Xbox controller");
            Vector2 stick = pad.leftStick.ReadValue();
            if (stick.magnitude < StickDeadZone) stick = Vector2.zero;
            source.State.Stick = stick.ToCore();
            source.State.PassPressed |= pad.buttonSouth.wasPressedThisFrame;
            source.State.DivePressed |= pad.buttonNorth.wasPressedThisFrame;
            source.State.SwitchPressed |= pad.leftShoulder.wasPressedThisFrame;
            if (pad.leftShoulder.wasPressedThisFrame) source.State.NextServe = -1;
            if (pad.rightShoulder.wasPressedThisFrame) source.State.NextServe = 1;
            source.State.ModePressed |= pad.dpad.up.wasPressedThisFrame;
            source.State.Quick = pad.rightShoulder.isPressed;
            source.State.AttackHeld = pad.buttonWest.isPressed || pad.buttonEast.isPressed;
            source.State.Soft = pad.buttonEast.isPressed;

            if (pad.dpad.left.isPressed) held = -1;
            if (pad.dpad.right.isPressed) held = 1;
            menu.Pause |= pad.startButton.wasPressedThisFrame;
            menu.Back |= pad.buttonEast.wasPressedThisFrame;
            if (pad.buttonSouth.wasPressedThisFrame) Confirm(pad.deviceId, source);
            if (pad.dpad.up.wasPressedThisFrame) menu.Vertical = -1;
            if (pad.dpad.down.wasPressedThisFrame) menu.Vertical = 1;
            if (pad.dpad.left.wasPressedThisFrame) menu.Horizontal = -1;
            if (pad.dpad.right.wasPressedThisFrame) menu.Horizontal = 1;
            float turn = pad.rightStick.ReadValue().x;
            if (Mathf.Abs(turn) > StickDeadZone) menu.Turn = turn;
            Flick(source, stick);
            if (stick != Vector2.zero || Mathf.Abs(turn) > StickDeadZone || pad.buttonSouth.isPressed || pad.buttonNorth.isPressed || pad.startButton.isPressed
                || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed || source.State.AttackHeld)
                (Device, LastUsed) = (source.Kind, pad.deviceId);
        }

        void ReadPhones()
        {
            if (server == null) return;
            server.Read(phones);
            foreach (PhoneState phone in phones)
            {
                int id = PhoneIds + phone.Id;
                Source source = Find(id, Device.Phone, "iPhone");
                var stick = new Vector2(phone.X, phone.Y);
                if (stick.magnitude < StickDeadZone) stick = Vector2.zero;
                bool Down(PhoneButtons button) => (phone.Held & button) != 0;
                bool Pressed(PhoneButtons button) => (phone.Pressed & button) != 0;
                source.State.Stick = stick.ToCore();
                source.State.PassPressed |= Pressed(PhoneButtons.Pass);
                source.State.DivePressed |= Pressed(PhoneButtons.Dive);
                source.State.SwitchPressed |= Pressed(PhoneButtons.Switch);
                if (Pressed(PhoneButtons.Switch)) source.State.NextServe = 1;
                source.State.Quick |= Down(PhoneButtons.Quick) || Pressed(PhoneButtons.Quick);
                source.State.AttackHeld = Down(PhoneButtons.Hit) || Down(PhoneButtons.Soft);
                source.State.Soft = Down(PhoneButtons.Soft);

                menu.Pause |= Pressed(PhoneButtons.Pause);
                menu.Back |= Pressed(PhoneButtons.Soft);
                if (Pressed(PhoneButtons.Pass)) Confirm(id, source);
                Flick(source, stick);
                if (stick != Vector2.zero || phone.Held != PhoneButtons.None) (Device, LastUsed) = (Device.Phone, id);
            }
        }

        /// <summary>Pushing the stick far enough moves a menu one step.</summary>
        void Flick(Source source, Vector2 stick)
        {
            Vector2 before = source.StickBefore;
            source.StickBefore = stick;
            if (Mathf.Abs(stick.x) > FlickAt) held = stick.x > 0 ? 1 : -1;
            if (Mathf.Abs(stick.y) > FlickAt && Mathf.Abs(before.y) <= FlickAt) menu.Vertical = stick.y > 0 ? -1 : 1;
            if (Mathf.Abs(stick.x) > FlickAt && Mathf.Abs(before.x) <= FlickAt) menu.Horizontal = stick.x > 0 ? 1 : -1;
        }

        /// <summary>After a short wait, a held direction counts as pressed again and again.</summary>
        void Repeat()
        {
            const float wait = 0.4f, every = 0.07f;
            heldFor = held != 0 && held == heldBefore ? heldFor + Time.unscaledDeltaTime : 0;
            if (heldFor == 0) nextRepeat = wait;
            heldBefore = held;
            if (!Repeats || heldFor < nextRepeat) return;
            nextRepeat = heldFor + every;
            menu.Horizontal = held;
        }

        void ReadMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            menu.Mouse = mouse.position.ReadValue();
            menu.MouseMoved = mouse.delta.ReadValue().sqrMagnitude > 0;
            menu.Click = mouse.leftButton.wasPressedThisFrame;
        }
    }
}
