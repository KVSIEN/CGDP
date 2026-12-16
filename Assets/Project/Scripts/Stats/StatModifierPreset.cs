using UnityEngine;
using CGD.Items;

namespace CGD.Stats
{
    // A named group of stat modifiers applied together: a difficulty level ("Hard:
    // enemies +50% health, +25% damage"), a buff an ability grants, a zone's aura.
    [CreateAssetMenu(fileName = "StatModifierPreset", menuName = "CGD/Stats/Stat Modifier Preset")]
    public class StatModifierPreset : ScriptableObject
    {
        [SerializeField] private StatModifier[] _modifiers = System.Array.Empty<StatModifier>();

        [Tooltip("Applying it again while it still runs restarts its time instead of adding a second copy, " +
                 "so re-casting or re-drinking can't stack it without limit. Off keeps every copy.")]
        [SerializeField] private bool _refreshWhenReapplied;

        public StatModifier[] Modifiers => _modifiers;
        public bool RefreshWhenReapplied => _refreshWhenReapplied;
    }
}
