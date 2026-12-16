using System;
using UnityEngine;
using CGD.Combat;

namespace CGD.Abilities
{
    // Teleports the caster up to a distance along a heading, stopping at the first wall (or, for an
    // enemy, the edge of the NavMesh): a blink step, a gap closer to the picked target, a retreat.
    // A blink to the point a ground selector picked is Toward Target with a distance to spare.
    [Serializable]
    public class BlinkEvent : IActionEvent, IAbilityGate
    {
        private const float MinDistance = 0.25f;

        [SerializeField] private int _startFrame;
        [SerializeField] private ActionCondition _when;

        [Header("Blink")]
        [SerializeField] private MoveHeading _heading = MoveHeading.Aim;
        [Tooltip("Metres it covers at most")]
        [SerializeField, Min(0.5f)] private float _distance = 8f;
        [Tooltip("Metres short of the target it lands (towards the target only)")]
        [SerializeField, Min(0f)] private float _stopShort = 1.5f;
        [Tooltip("What stops the player's blink (scenery). Enemies stop at the NavMesh edge")]
        [SerializeField] private LayerMask _obstacles = 1;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;

        public bool? CanAct(AbilityContext caster) =>
            _when != ActionCondition.Always ? null : caster.Teleporter != null;

        public void OnEnter(ActionContext ctx)
        {
            if (!_when.IsMet(ctx) || ctx is not AbilityActionContext action) return;

            ITeleporter teleporter = action.Caster.Teleporter;
            if (teleporter == null) return;

            Vector3 direction = MoveHeadings.Resolve(_heading, action, out float toTarget);
            float wanted = _heading == MoveHeading.TowardTarget ? Mathf.Min(_distance, toTarget - _stopShort) : _distance;
            if (wanted < MinDistance) return;

            float reach = teleporter.Reach(direction, wanted, _obstacles);
            if (reach < MinDistance) return;

            teleporter.Teleport(action.Caster.CasterTransform.position + direction * reach);
        }

        public void OnTick(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }
    }
}
