using UnityEngine;
using UnityEngine.InputSystem;

namespace TheShift.Player
{
    /// <summary>
    /// One frame of player intent. Filled from keyboard and mouse, or by the automated playtest which drives the
    /// exact same gameplay code.
    /// </summary>
    public sealed class GameInput
    {
        public Vector2 Move;
        public Vector2 LookDelta;
        public bool JumpPressed;
        public bool JumpHeld;
        public bool MineHeld;
        public bool PlacePressed;
        public bool Sprint;
        public bool Sneak;
        public int SlotSelect = -1;
        public float Scroll;
        public bool PausePressed;
        public bool ConfirmPressed;
        public bool JournalPressed;
        public bool TorchPressed;

        /// <summary>When set, the playtest owns these values and devices are ignored.</summary>
        public bool Scripted;
        private static readonly Key[] Digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        private float _lastForwardTap = -10f;
        private bool _sprintLatched;
        public bool HasLookOverride;
        public float OverrideYaw;
        public float OverridePitch;

        public void BeginFrame()
        {
            if (Scripted)
            {
                return;
            }
            Move = Vector2.zero;
            LookDelta = Vector2.zero;
            JumpPressed = false;
            JumpHeld = false;
            MineHeld = false;
            PlacePressed = false;
            Sprint = false;
            Sneak = false;
            SlotSelect = -1;
            Scroll = 0f;
            PausePressed = false;
            ConfirmPressed = false;
            JournalPressed = false;
            TorchPressed = false;

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                Move = new Vector2(x, y);
                if (Move.sqrMagnitude > 1f)
                {
                    Move.Normalize();
                }
                JumpPressed = kb.spaceKey.wasPressedThisFrame;
                JumpHeld = kb.spaceKey.isPressed;
                // Run by double-tapping W, or by holding Ctrl outside the browser (there Ctrl+W closes the tab).
                if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                {
                    float now = Time.unscaledTime;
                    _sprintLatched = now - _lastForwardTap < 0.3f;
                    _lastForwardTap = now;
                }
                if (y <= 0f)
                {
                    _sprintLatched = false;
                }
                Sprint = _sprintLatched;
#if !UNITY_WEBGL || UNITY_EDITOR
                Sprint |= kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
#endif
                TorchPressed = kb.fKey.wasPressedThisFrame;
                Sneak = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                PausePressed = kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame;
                ConfirmPressed = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                JournalPressed = kb.tabKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame;
                for (int i = 0; i < Digits.Length; i++)
                {
                    if (kb[Digits[i]].wasPressedThisFrame)
                    {
                        SlotSelect = i;
                    }
                }
            }
            if (mouse != null)
            {
                LookDelta = mouse.delta.ReadValue();
                MineHeld = mouse.leftButton.isPressed;
                PlacePressed = mouse.rightButton.wasPressedThisFrame;
                Scroll = mouse.scroll.ReadValue().y;
            }
        }

        public void ClearScripted()
        {
            Move = Vector2.zero;
            LookDelta = Vector2.zero;
            JumpPressed = false;
            JumpHeld = false;
            MineHeld = false;
            PlacePressed = false;
            Sprint = false;
            Sneak = false;
            SlotSelect = -1;
            Scroll = 0f;
        }
    }
}
