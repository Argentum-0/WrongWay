using UnityEngine;
using UnityEngine.InputSystem;

namespace WrongWay
{
    // Only the local camera moves. The car and all network snapshots keep their own heading.
    internal sealed class CockpitLook
    {
        private const float DegreesPerPixel = .115f;
        private readonly Transform view;
        private readonly float restPitch;
        private float yaw, pitch;
        private bool captured;

        public CockpitLook(Transform view, bool navigator)
        {
            this.view = view;
            restPitch = navigator ? 19 : 4;
            if (navigator) view.localPosition = new Vector3(.43f,1.48f,-.60f);
            Rotate(Vector2.zero, true);
        }

        public void Update(RaceState state)
        {
            if (!Application.isPlaying) return;
            var mouse = Mouse.current;
            if (!Application.isFocused || mouse == null ||
                (state != RaceState.Running && state != RaceState.Countdown))
            {
                Release();
                return;
            }

            if (!captured || Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                captured = true;
                // Ignore the pointer warp on capture and the click that resumed play.
                return;
            }
            ReadMouse(mouse);
        }

        private void ReadMouse(Mouse mouse)
        {
            Rotate(mouse.delta.ReadValue(), mouse.rightButton.wasPressedThisFrame);
        }

        private void Rotate(Vector2 delta, bool reset)
        {
            // Input System already accumulates delta in pixels for this frame.
            yaw = reset ? 0 : Mathf.Clamp(yaw + delta.x * DegreesPerPixel, -100, 100);
            pitch = reset ? restPitch : Mathf.Clamp(pitch - delta.y * DegreesPerPixel, -32, 56);
            view.localRotation = Quaternion.Euler(pitch, yaw, 0);
        }

        public void Release()
        {
            if (!captured) return;
            captured = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
