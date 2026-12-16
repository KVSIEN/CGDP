using UnityEngine;
using CGD.Combat;
using CGD.Targeting;

namespace CGD.Abilities
{
    [CreateAssetMenu(fileName = "TimelineAbility", menuName = "CGD/Abilities/Timeline")]
    public class TimelineAbility : Ability
    {
        public ActionTimeline Timeline;

        [Tooltip("Optional. When it yields a point (e.g. a GroundTargetSelector), WorldOffset events are placed there instead of at the player.")]
        public TargetSelector Targeting;

        [Tooltip("Enemies: WorldOffset events land on the point the caster aims at (its target) when there is no selector. Off = they land on the caster")]
        public bool UseAimPoint;

        [Tooltip("AI perception noise emitted when the ability fires (0 = silent).")]
        [Min(0f)]
        public float NoiseRadius;

        private readonly TargetSet _targets = new();

        public override bool CanExecute(AbilityContext ctx) =>
            Timeline != null && ctx.Timeline != null && !ctx.Timeline.IsPlaying;

        // The longest lasting buff any of its effect events leaves, for the HUD and enemy visuals.
        public override float EffectDuration
        {
            get
            {
                float longest = 0f;
                if (Timeline == null || Timeline.Events == null) return longest;

                foreach (IActionEvent evt in Timeline.Events)
                    if (evt is IEffectDurationEvent effect) longest = Mathf.Max(longest, effect.EffectSeconds);
                return longest;
            }
        }

        public override void Execute(AbilityContext ctx)
        {
            if (ctx.Timeline == null) return;

            ctx.Timeline.Play(Timeline, ctx, SelectTargetPoint(ctx));

            if (NoiseRadius > 0f)
                Noise.Emit(ctx.CasterTransform.position, NoiseRadius, ctx.Source);
        }

        private Vector3? SelectTargetPoint(AbilityContext ctx)
        {
            if (Targeting == null || ctx.AimTransform == null)
                return UseAimPoint && ctx.HasAimPoint ? ctx.AimPoint : (Vector3?)null;

            Targeting.Select(new TargetingRequest(ctx.AimTransform.position, ctx.AimTransform.forward, ctx.Health), _targets);
            return _targets.HasPoint ? _targets.Point : (Vector3?)null;
        }
    }
}
