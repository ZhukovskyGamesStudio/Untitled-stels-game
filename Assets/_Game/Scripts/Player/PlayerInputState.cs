using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Player
{
    /// <summary>Raw input of one frame. Filled from the keyboard/mouse or by the test autopilot.</summary>
    public struct PlayerInputState
    {
        public Vector2 Move;
        public Vector2 Look;
        internal bool Sprint;
        internal bool CrouchHeld;
        public bool Jump; // pressed this frame
        public bool CrouchToggle; // pressed this frame
        internal bool Upright; // on its feet this frame, crouching or not (a blow at a piece of furniture)

        public static PlayerInputState FromDevices(bool allowLook)
        {
            var s = new PlayerInputState();
            if (Controls.Held(GameAction.Forward)) s.Move.y += 1;
            if (Controls.Held(GameAction.Back)) s.Move.y -= 1;
            if (Controls.Held(GameAction.Right)) s.Move.x += 1;
            if (Controls.Held(GameAction.Left)) s.Move.x -= 1;
            s.Sprint = Controls.Held(GameAction.Sprint);
            // Ctrl = hold to crouch (or toggle, if chosen in the settings), C = always toggles.
            s.CrouchHeld = Controls.Held(GameAction.CrouchHold) && !GameSettings.CrouchToggle;
            s.CrouchToggle = Controls.Pressed(GameAction.CrouchToggle) || (GameSettings.CrouchToggle && Controls.Pressed(GameAction.CrouchHold));
            s.Jump = Controls.Pressed(GameAction.Jump);
            if (allowLook) s.Look = Controls.PointerDelta;
            return s;
        }
    }
}
