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

        [Tooltip("Only castable with a point to aim at (an enemy with a target to throw it at)")]
        public bool NeedsAimPoint;

        [Tooltip("AI perception noise emitted when the ability fires (0 = silent).")]
        [Min(0f)]
        public float NoiseRadius;

        private readonly TargetSet _targets = new();

        // Usable when nothing else of its caster's is playing and, if any of its events can say whether
        // they would act (a heal at full health wouldn't), at least one would.
        public override bool CanExecute(AbilityContext ctx)
        {
            if (Timeline == null || (ctx.Timeline != null && ctx.Timeline.IsPlaying)) return false;
            if (NeedsAimPoint && !ctx.HasAimPoint) return false;
            if (Timeline.Events == null) return true;

            // What it can't be cast without comes first: one unmet requirement is the end of it.
            foreach (IActionEvent evt in Timeline.Events)
                if (evt is IAbilityRequirement requirement && !requirement.IsMet(ctx)) return false;

            bool anyGate = false;
            foreach (IActionEvent evt in Timeline.Events)
            {
                if (evt is not IAbilityGate gate) continue;

                bool? canAct = gate.CanAct(ctx);
                if (canAct == true) return true;
                if (canAct == false) anyGate = true;
            }
            return !anyGate;
        }

        // Whoever every one of its events works for; an ability aimed at a point only an enemy has
        // (NeedsAimPoint) is theirs alone.
        public override AbilityUsers Users
        {
            get
            {
                AbilityUsers users = NeedsAimPoint ? AbilityUsers.Enemy : AbilityUsers.Anyone;
                if (Timeline == null || Timeline.Events == null) return users;

                foreach (IActionEvent evt in Timeline.Events)
                    if (evt is IAbilityUsers restricted) users &= restricted.Users;
                return users;
            }
        }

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

        public override bool ChecksAim => AnyEvent(e => e is IAbilityTargeting t && t.ChecksAim);

        // The hitbox of the first event that has a fixed shape, for enemy visuals.
        public override TargetArea Area
        {
            get
            {
                if (Timeline == null || Timeline.Events == null) return TargetArea.None;

                foreach (IActionEvent evt in Timeline.Events)
                    if (evt is IAbilityTargeting t && t.Area.Shape != TargetArea.Kind.None) return t.Area;
                return TargetArea.None;
            }
        }

        // What its events give each target back, or null when none of them says (so a caller treats it as "helps either way").
        public override RestoreKinds? Restores
        {
            get
            {
                RestoreKinds all = RestoreKinds.None;
                if (Timeline != null && Timeline.Events != null)
                    foreach (IActionEvent evt in Timeline.Events)
                        if (evt is IAbilityTargeting t) all |= t.Restores;
                return all == RestoreKinds.None ? null : all;
            }
        }

        private bool AnyEvent(System.Func<IActionEvent, bool> test)
        {
            if (Timeline == null || Timeline.Events == null) return false;

            foreach (IActionEvent evt in Timeline.Events)
                if (test(evt)) return true;
            return false;
        }

        public override void Execute(AbilityContext ctx)
        {
            // A caster built without a runner gets one the first time it casts, so no prefab needs wiring for it.
            if (ctx.Timeline == null) ctx.Timeline = ctx.CasterTransform.gameObject.AddComponent<TimelineAbilityRunner>();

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
