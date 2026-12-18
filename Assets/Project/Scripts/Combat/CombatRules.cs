using UnityEngine;

namespace CGD.Combat
{
    // Game-wide switches for optional combat mechanics, so a game can leave one out without
    // touching the content authored for it. One shared asset, registered by GameFlow through
    // its settings (see CombatRuleset).
    [CreateAssetMenu(fileName = "CombatRules", menuName = "CGD/Combat/Combat Rules")]
    public class CombatRules : ScriptableObject
    {
        [Tooltip("Blade profiles make parts of a blade hit harder or softer (a sword's tip, the weak part near the hilt). Off = every blade hits alike along its length, whatever profile its swings name")]
        [SerializeField] private bool _sweetSpots = true;

        public bool SweetSpots => _sweetSpots;
    }
}
