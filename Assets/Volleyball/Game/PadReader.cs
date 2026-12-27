using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using Volleyball.Core;
using Volleyball.Screens;

namespace Volleyball.Game
{
    /// <summary>Menu presses from any controller, the keyboard or the mouse this frame.</summary>
    public struct MenuInput
    {
        public bool Pause, Back, Confirm, Click;
        public int Vertical, Horizontal;
        public bool MouseMoved;
        public Vector2 Mouse;
    }

    /// <summary>
    /// Reads whichever controller or keyboard is being used. Button names follow position,
    /// so PS5 and Xbox controllers work the same way.
    /// </summary>
    public class PadReader
    {
        bool passPressed, switchPressed, modePressed, divePressed;

        /// <summary>The kind of controller that was used last.</summary>
        public Device Device { get; private set; } = Device.Keyboard;

        /// <summary>Call once per frame, before any game ticks.</summary>
        public PadState Read()
        {
            var state = new PadState();
            Vector2 stick = Vector2.zero;

            Keyboard keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.anyKey.wasPressedThisFrame) Device = Device.Keyboard;
                if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) stick.x += 1;
                if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) stick.x -= 1;
                if (keys.wKey.isPressed || keys.upArrowKey.isPressed) stick.y += 1;
                if (keys.sKey.isPressed || keys.downArrowKey.isPressed) stick.y -= 1;
                passPressed |= keys.jKey.wasPressedThisFrame;
                switchPressed |= keys.qKey.wasPressedThisFrame;
                divePressed |= keys.spaceKey.wasPressedThisFrame;
                state.Quick |= keys.leftShiftKey.isPressed;
                modePressed |= keys.tKey.wasPressedThisFrame;
                state.AttackHeld |= keys.kKey.isPressed || keys.lKey.isPressed;
                state.Soft |= keys.lKey.isPressed;
            }

            foreach (Gamepad pad in Gamepad.all)
            {
                Vector2 left = pad.leftStick.ReadValue();
                if (left.magnitude > 0.2f)
                {
                    stick = left;
                    Device = KindOf(pad);
                }
                if (pad.buttonSouth.wasPressedThisFrame)
                {
                    passPressed = true;
                    Device = KindOf(pad);
                }
                if (pad.buttonWest.isPressed)
                {
                    state.AttackHeld = true;
                    Device = KindOf(pad);
                }
                if (pad.buttonEast.isPressed)
                {
                    state.AttackHeld = true;
                    state.Soft = true;
                    Device = KindOf(pad);
                }
                if (pad.buttonNorth.wasPressedThisFrame)
                {
                    divePressed = true;
                    Device = KindOf(pad);
                }
                state.Quick |= pad.rightShoulder.isPressed;
                switchPressed |= pad.leftShoulder.wasPressedThisFrame;
                modePressed |= pad.dpad.up.wasPressedThisFrame;
            }

            state.Stick = Vector2.ClampMagnitude(stick, 1).ToCore();
            state.PassPressed = passPressed;
            state.SwitchPressed = switchPressed;
            state.ModePressed = modePressed;
            state.DivePressed = divePressed;
            return state;
        }

        public MenuInput ReadMenu()
        {
            var menu = new MenuInput();
            Keyboard keys = Keyboard.current;
            if (keys != null)
            {
                menu.Pause |= keys.escapeKey.wasPressedThisFrame || keys.pKey.wasPressedThisFrame;
                menu.Confirm |= keys.enterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame;
                if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) menu.Vertical = -1;
                if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) menu.Vertical = 1;
                if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) menu.Horizontal = -1;
                if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) menu.Horizontal = 1;
                if (menu.Pause) Device = Device.Keyboard;
            }
            foreach (Gamepad pad in Gamepad.all)
            {
                if (pad.startButton.wasPressedThisFrame)
                {
                    menu.Pause = true;
                    Device = KindOf(pad);
                }
                menu.Confirm |= pad.buttonSouth.wasPressedThisFrame;
                menu.Back |= pad.buttonEast.wasPressedThisFrame;
                if (pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame) menu.Vertical = -1;
                if (pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame) menu.Vertical = 1;
                if (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame) menu.Horizontal = -1;
                if (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame) menu.Horizontal = 1;
            }
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                menu.Mouse = mouse.position.ReadValue();
                menu.MouseMoved = mouse.delta.ReadValue().sqrMagnitude > 0;
                menu.Click = mouse.leftButton.wasPressedThisFrame;
            }
            return menu;
        }

        static Device KindOf(Gamepad pad) => pad is DualShockGamepad ? Device.PlayStation : Device.Xbox;

        /// <summary>Quick presses stay waiting until a game tick has used them.</summary>
        public void ClearPresses() => passPressed = switchPressed = modePressed = divePressed = false;
    }
}
