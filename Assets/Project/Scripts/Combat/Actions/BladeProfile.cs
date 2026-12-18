using UnityEngine;

namespace CGD.Combat
{
    // Where along a blade a hit lands harder or softer: a sword's tip, an axe's bit, the weak
    // part near the hilt. One profile per blade (a sword's edge, its point), named by every
    // swing of that weapon, so the blade is tuned in one place rather than per move. Fractions
    // run along the swing's blade, 0 at its near end and 1 at its far end. Whether profiles
    // count at all is a game-wide rule (CombatRules › Sweet Spots).
    [CreateAssetMenu(fileName = "NewBladeProfile", menuName = "CGD/Combat/Blade Profile")]
    public class BladeProfile : ScriptableObject
    {
        [Tooltip("Stretches of the blade that hit harder or softer; the first holding a hit decides it, and a hit outside every zone deals the plain damage")]
        [SerializeField] private BladeZone[] _zones = { };

        public float DamageAt(float along) => BladeZone.DamageAt(_zones, along);

        // The multiplier `profile` gives a hit `along` its blade under the rules in force:
        // 1 without a profile or with sweet spots switched off.
        public static float Multiplier(BladeProfile profile, float along) =>
            profile != null && CombatRuleset.SweetSpots ? profile.DamageAt(along) : 1f;
    }
}
