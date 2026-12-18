using UnityEngine;

namespace CGD.Combat
{
    // The combat rules in force: the asset GameFlow registers. Without one (a scene without
    // GameFlow, a test) every optional mechanic is on, as the content was authored.
    public static class CombatRuleset
    {
        public static CombatRules Rules { get; set; }

        public static bool SweetSpots => Rules == null || Rules.SweetSpots;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Rules = null;
    }
}
