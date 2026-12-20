using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceAdventure
{
    /// <summary>
    /// Reads the new Input System directly: hold Space / Left Mouse / Touch to thrust,
    /// A / D or Left / Right arrows to steer, Escape to pause.
    /// Keeping input in one small script makes PlayerController easier to read and test.
    /// </summary>
    public class PlayerInputReader : MonoBehaviour
    {
        [Header("Debug / automated tests")]
        [Tooltip("Simulates holding the thrust control without a keyboard. Used by PlayMode tests.")]
        public bool debugHoldThrust;
        [Tooltip("Simulates steering: -1 is full left, +1 is full right. Used by PlayMode tests.")]
        [Range(-1f, 1f)] public float debugHorizontal;

        public bool ThrustHeld { get; private set; }
        public float Horizontal { get; private set; }
        public bool PausePressed { get; private set; }

        void Update()
        {
            bool keyboardThrust = Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
            bool mouseThrust = Mouse.current != null && Mouse.current.leftButton.isPressed;
            bool touchThrust = Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed;
            ThrustHeld = debugHoldThrust || keyboardThrust || mouseThrust || touchThrust;

            PausePressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

            float horizontal = 0f;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) horizontal -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) horizontal += 1f;
            }
            Horizontal = Mathf.Clamp(horizontal + debugHorizontal, -1f, 1f);
        }
    }
}
