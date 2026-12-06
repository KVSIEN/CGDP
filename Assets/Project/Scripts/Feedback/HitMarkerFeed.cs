using System;
using UnityEngine;

namespace CGD.Feedback
{
    // Hit confirmations for the crosshair. CombatFeedback raises them for hits the Player
    // deals; HitMarkerHUD listens. No scene reference needed on either side, so the marker can
    // live in the HUD prefab while CombatFeedback lives on the Player prefab.
    // Listeners must unsubscribe in OnDisable.
    public static class HitMarkerFeed
    {
        public static event Action<HitMarkerKind> Raised;

        // Cleared at the start of every play session, so it stays empty even when Enter Play Mode
        // skips the domain reload (subscribers from the last session are gone).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Raised = null;

        public static void Show(HitMarkerKind kind) => Raised?.Invoke(kind);
    }
}
