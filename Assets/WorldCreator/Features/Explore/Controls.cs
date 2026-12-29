using UnityEngine;
using UnityEngine.InputSystem;

namespace WorldCreator.Explore
{
    /// <summary>One frame of what the walker is asked to do.</summary>
    public struct Controls
    {
        /// <summary>Degrees to turn the view this frame: x is yaw, y is pitch (down is positive).</summary>
        public Vector2 Turn;
        public Vector2 Stick;
        public bool Space, SpacePressed, Shift, Sink, FlyPressed;

        public static Controls Read()
        {
            Keyboard keys = Keyboard.current;
            var c = new Controls
            {
                Stick = new Vector2(
                    Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed),
                    Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed)),
                Space = keys.spaceKey.isPressed,
                SpacePressed = keys.spaceKey.wasPressedThisFrame,
                Shift = keys.shiftKey.isPressed,
                Sink = keys.cKey.isPressed || keys.leftCtrlKey.isPressed,
                FlyPressed = keys.fKey.wasPressedThisFrame
            };
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 look = mouse.delta.ReadValue();
                c.Turn = new Vector2(look.x * 0.14f, -look.y * 0.12f);
            }
            return c;
        }

        private static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);
    }
}
