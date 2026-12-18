using System;
using UnityEngine;
using CGD.Combat;

namespace CGD.Abilities
{
    // Puts a reflect up on the caster (deflect, parry, vengeance, absorb: the profile decides what is
    // caught and what it becomes), so a dash can end in a deflect, or a strike that lands start one.
    [Serializable]
    public class ReflectEvent : IActionEvent, IAbilityGate, IAbilityUsers
    {
        [SerializeField] private int _startFrame;
        [SerializeField] private ActionCondition _when;
        [SerializeField] private ReflectProfile _profile;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;

        public AbilityUsers Users => AbilityUsers.Player;

        public bool? CanAct(AbilityContext caster) =>
            _when != ActionCondition.Always ? null : _profile != null && caster.Reflector != null;

        public void OnEnter(ActionContext ctx)
        {
            if (_profile == null || !_when.IsMet(ctx) || ctx is not AbilityActionContext action) return;
            if (action.Caster.Reflector != null) action.Caster.Reflector.Open(_profile);
        }

        public void OnTick(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }
    }
}
