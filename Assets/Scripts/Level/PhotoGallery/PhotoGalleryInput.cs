using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Trapped.PhotoGallery
{
    // Supports both Unity Input System and legacy Input Manager without clashing with FirstPersonController.
    public static class PhotoGalleryInput
    {
        public static bool InteractPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            bool kb = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            bool gp = Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame;
            return kb || gp;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.E);
#else
            return false;
#endif
        }

        public static bool PlacePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            bool kb = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            bool mouse = Cursor.lockState == CursorLockMode.Locked
                && Mouse.current != null
                && Mouse.current.leftButton.wasPressedThisFrame;
            bool gp = Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame;
            return kb || mouse || gp;
#elif ENABLE_LEGACY_INPUT_MANAGER
            bool mouse = Cursor.lockState == CursorLockMode.Locked && Input.GetMouseButtonDown(0);
            return Input.GetKeyDown(KeyCode.E) || mouse;
#else
            return false;
#endif
        }

        public static bool DropPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            bool kb = Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
            bool gp = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
            return kb || gp;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Q);
#else
            return false;
#endif
        }

        public static bool ResetSavePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F9);
#else
            return false;
#endif
        }

        public static Vector2 MoveAxis()
        {
#if ENABLE_INPUT_SYSTEM
            Vector2 move = Vector2.zero;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed) move.y += 1f;
                if (Keyboard.current.sKey.isPressed) move.y -= 1f;
                if (Keyboard.current.dKey.isPressed) move.x += 1f;
                if (Keyboard.current.aKey.isPressed) move.x -= 1f;
            }
            if (move.sqrMagnitude < 0.01f && Gamepad.current != null)
            {
                move = Gamepad.current.leftStick.ReadValue();
            }
            return move.sqrMagnitude > 1f ? move.normalized : move;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#else
            return Vector2.zero;
#endif
        }

        public static bool JumpHeld()
        {
#if ENABLE_INPUT_SYSTEM
            bool kb = Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
            bool gp = Gamepad.current != null && Gamepad.current.buttonSouth.isPressed;
            return kb || gp;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetButton("Jump");
#else
            return false;
#endif
        }
    }
}
