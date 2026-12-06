using UnityEngine;

namespace CGD.Combat
{
    // A hazard that comes with a room rather than with a character: an ice patch, a trap, a curse
    // shrine a faction design places in its fight rooms (FactionDesign › Hazards). It belongs to
    // that faction's side, so its own enemies cross it unharmed, and it is live from the moment
    // the level is built until something ends it. The room's Hazards trait reads the floor under
    // props that carry one (RoomTraitMeasure).
    public abstract class RoomHazard : MonoBehaviour
    {
        [Tooltip("Whose hazard it is: that side's characters are spared, everyone else is hit")]
        [SerializeField] private Team _team = Team.Void;
        [Tooltip("What it can hit")]
        [SerializeField] private LayerMask _hitMask = ~0;
        [Tooltip("Status effects on everyone it hits (Ice slows and strips armour, Curse turns part of every hit into true damage)")]
        [SerializeField] private StatusEffectApplication[] _effects = System.Array.Empty<StatusEffectApplication>();

        protected LayerMask HitMask => _hitMask;
        protected StatusEffectApplication[] Effects => _effects;

        private void Start() => Arm(new DamageSource(gameObject, _team));

        protected abstract void Arm(DamageSource source);
    }
}
