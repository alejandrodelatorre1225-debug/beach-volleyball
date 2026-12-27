using UnityEngine;
using UnityEngine.InputSystem;
using Volleyball.Core;

namespace Volleyball.Game
{
    /// <summary>
    /// Reads whichever controller or keyboard is being used. Button names follow position,
    /// so PS5 and Xbox controllers work the same way.
    /// </summary>
    public class PadReader
    {
        bool passPressed, switchPressed, modePressed, divePressed;

        public bool UsingKeyboard { get; private set; } = true;
        public bool RestartPressed { get; private set; }

        /// <summary>Call once per frame, before any game ticks.</summary>
        public PadState Read()
        {
            var state = new PadState();
            Vector2 stick = Vector2.zero;
            RestartPressed = false;

            Keyboard keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.anyKey.wasPressedThisFrame) UsingKeyboard = true;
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
                RestartPressed |= keys.rKey.wasPressedThisFrame;
            }

            foreach (Gamepad pad in Gamepad.all)
            {
                Vector2 left = pad.leftStick.ReadValue();
                if (left.magnitude > 0.2f)
                {
                    stick = left;
                    UsingKeyboard = false;
                }
                if (pad.buttonSouth.wasPressedThisFrame)
                {
                    passPressed = true;
                    UsingKeyboard = false;
                }
                if (pad.buttonWest.isPressed)
                {
                    state.AttackHeld = true;
                    UsingKeyboard = false;
                }
                if (pad.buttonEast.isPressed)
                {
                    state.AttackHeld = true;
                    state.Soft = true;
                    UsingKeyboard = false;
                }
                if (pad.buttonNorth.wasPressedThisFrame)
                {
                    divePressed = true;
                    UsingKeyboard = false;
                }
                state.Quick |= pad.rightShoulder.isPressed;
                switchPressed |= pad.leftShoulder.wasPressedThisFrame;
                modePressed |= pad.dpad.up.wasPressedThisFrame;
                RestartPressed |= pad.startButton.wasPressedThisFrame;
            }

            state.Stick = Vector2.ClampMagnitude(stick, 1).ToCore();
            state.PassPressed = passPressed;
            state.SwitchPressed = switchPressed;
            state.ModePressed = modePressed;
            state.DivePressed = divePressed;
            return state;
        }

        /// <summary>Quick presses stay waiting until a game tick has used them.</summary>
        public void ClearPresses() => passPressed = switchPressed = modePressed = divePressed = false;
    }
}
