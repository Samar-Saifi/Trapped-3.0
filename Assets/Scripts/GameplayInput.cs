using UnityEngine;
using UnityEngine.InputSystem;

namespace Trapped.Gameplay
{
    public static class GameplayInput
    {
        public static bool InteractPressed =>
            Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;

        public static bool ToggleViewfinderPressed =>
            Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;

        public static bool PlacePhotoPressed =>
            Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        public static bool SwitchPhotoPressed =>
            Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame;

        public static bool HintPressed =>
            Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame;

        public static bool UndoPressed =>
            Keyboard.current != null && Keyboard.current.uKey.wasPressedThisFrame;

        public static bool PausePressed =>
            Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        public static bool ResetRotationPressed =>
            Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame;

        public static bool JumpPressed =>
            Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;

        public static float VerticalAxis()
        {
            if (Keyboard.current == null) return 0f;
            float v = 0f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) v += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) v -= 1f;
            return v;
        }

        public static float RotationDelta(float dt)
        {
            float delta = 0f;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.qKey.isPressed) delta += 34f * dt;
                if (Keyboard.current.fKey.isPressed) delta -= 34f * dt;
            }
            if (Mouse.current != null)
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) delta += Mathf.Sign(scroll) * 3.0f;
            }
            return delta;
        }
    }
}
