using System;
using UnityEngine;
using CGD.Combat;

namespace CGD.Abilities
{
    // The caster learns where every hostile in its room is, however well they hide, for a while (Primal
    // Roar). Enemies only: a caster with no scout (the player) does nothing.
    [Serializable]
    public class RevealHostilesEvent : IActionEvent, IAbilityUsers
    {
        [SerializeField] private int _startFrame;
        [Tooltip("Metres: the furthest hostile it learns of (it must also be in the caster's own room)")]
        [SerializeField, Min(1f)] private float _radius = 40f;
        [Tooltip("Game seconds it knows for")]
        [SerializeField, Min(0.1f)] private float _seconds = 8f;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;

        public AbilityUsers Users => AbilityUsers.Enemy;

        public void OnEnter(ActionContext ctx)
        {
            if (ctx is AbilityActionContext action && action.Caster.Scout != null)
                action.Caster.Scout.RevealHostiles(_radius, _seconds);
        }

        public void OnTick(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }
    }
}
