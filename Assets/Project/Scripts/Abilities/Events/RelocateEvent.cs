using System;
using UnityEngine;
using CGD.Combat;

namespace CGD.Abilities
{
    // The caster surfaces within a couple of metres of where it believes its target is (the burrow's dig
    // ends here; the dig itself is the ability's cast time). Enemies only: it needs a caster that can
    // relocate. With nowhere to land, or the target out of reach, the timeline stops: nothing after it goes off.
    [Serializable]
    public class RelocateEvent : IActionEvent, IAbilityRequirement, IAbilityUsers
    {
        [SerializeField] private int _startFrame;
        [Tooltip("Metres: the furthest target it will relocate to")]
        [SerializeField, Min(1f)] private float _maxDistance = 25f;
        [Tooltip("Metres from the target it surfaces within")]
        [SerializeField, Min(0.5f)] private float _within = 2f;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;

        public AbilityUsers Users => AbilityUsers.Enemy;

        public bool IsMet(AbilityContext caster) => caster.Relocator != null;

        public void OnEnter(ActionContext ctx)
        {
            if (ctx is not AbilityActionContext action) return;

            if (action.Caster.Relocator == null || !action.Caster.Relocator.TryRelocateNearTarget(_maxDistance, _within))
                ctx.Cancelled = true;
        }

        public void OnTick(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }
    }
}
