using System;
using UnityEngine;
using CGD.Combat;

namespace CGD.Abilities
{
    // The caster can't be hurt from the start frame to the end frame: the i-frames of a dash or a
    // teleport, a channel's guard. Always given back when the timeline ends or is cut short.
    [Serializable]
    public class InvulnerableEvent : IActionEvent
    {
        [SerializeField] private int _startFrame;
        [SerializeField] private int _endFrame = 10;

        public int StartFrame => _startFrame;
        public int EndFrame => Mathf.Max(_endFrame, _startFrame + 1);

        public void OnEnter(ActionContext ctx)
        {
            if (ctx is AbilityActionContext { Caster: { Health: not null } caster }) caster.Health.AddInvulnerability();
        }

        public void OnTick(ActionContext ctx) { }

        public void OnExit(ActionContext ctx)
        {
            if (ctx is AbilityActionContext { Caster: { Health: not null } caster }) caster.Health.RemoveInvulnerability();
        }
    }
}
