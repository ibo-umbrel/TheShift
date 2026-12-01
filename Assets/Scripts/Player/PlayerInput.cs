using UnityEngine;
using UnityEngine.InputSystem;

namespace Dawnreach.Player
{
    /// <summary>
    /// One frame of player intent. Filled by the keyboard and mouse, or by the playtest bot,
    /// so both drive exactly the same movement and interaction code.
    /// </summary>
    public class PlayerInputState
    {
        public Vector2 Move;
        public Vector2 LookDelta;
        public bool Jump;
        public bool Sprint;
        public bool MineHeld;
        public bool PlacePressed;
        public bool PlaceHeld;
        public int SlotPressed = -1;
        public float Scroll;

        public void ClearFrame()
        {
            LookDelta = Vector2.zero;
            PlacePressed = false;
            SlotPressed = -1;
            Scroll = 0f;
        }
    }

    public static class KeyboardMouseInput
    {
        public static float Sensitivity = 0.09f;

        private static readonly Key[] SlotKeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9
        };

        public static void Read(PlayerInputState state, bool lookEnabled)
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            state.Move = Vector2.zero;
            state.Jump = false;
            state.Sprint = false;
            state.MineHeld = false;
            state.PlaceHeld = false;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) state.Move.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) state.Move.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) state.Move.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) state.Move.x -= 1f;
                state.Jump = keyboard.spaceKey.isPressed;
                state.Sprint = keyboard.leftShiftKey.isPressed;
                for (int i = 0; i < SlotKeys.Length; i++)
                {
                    if (keyboard[SlotKeys[i]].wasPressedThisFrame) state.SlotPressed = i;
                }
            }
            if (mouse != null)
            {
                state.MineHeld = mouse.leftButton.isPressed;
                state.PlaceHeld = mouse.rightButton.isPressed;
                if (mouse.rightButton.wasPressedThisFrame) state.PlacePressed = true;
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) state.Scroll = Mathf.Sign(scroll);
                if (lookEnabled)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    state.LookDelta += delta * Sensitivity;
                }
            }
            if (state.Move.sqrMagnitude > 1f) state.Move.Normalize();
        }
    }
}
