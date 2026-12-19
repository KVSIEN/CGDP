using UnityEngine;

namespace CGD.Core
{
    // The one owner of the hardware cursor. Gameplay locks it; menus free it. While the player
    // is on a controller the freed cursor stays hidden (menus are driven by the pad's focus
    // instead) and shows again as soon as the mouse is used.
    public static class CursorLock
    {
        private static bool _locked;
        private static bool _pointerHidden;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _locked        = false;
            _pointerHidden = false;
        }

        // Locked = hidden and captured for gameplay; unlocked = free and visible for menus.
        public static void Set(bool locked)
        {
            _locked = locked;
            Apply();
        }

        // Hides the free cursor without changing the lock (the player switched to a controller).
        public static void SetPointerHidden(bool hidden)
        {
            _pointerHidden = hidden;
            Apply();
        }

        private static void Apply()
        {
            Cursor.lockState = _locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible   = !_locked && !_pointerHidden;
        }
    }
}
