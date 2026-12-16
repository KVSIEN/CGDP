using System;
using UnityEngine;
using CGD.Combat;
using CGD.Stats;
using CGD.Targeting;

namespace CGD.Abilities
{
    // Gives its targets something without a blow: health, shield or plating back, a cleanse, status
    // effects (a slow, a mark, a regen) and a timed stat buff. Aimed at the caster it is a buff or a
    // heal; at what a strike hit, a debuff; at a selector's picks, a heal for allies or a curse for enemies.
    // Combine with hit events in one timeline for any mix: a strike that heals on hit, a dash that
    // ends in a shield, a blast that weakens everyone it touched.
    [Serializable]
    public class ApplyEffectsEvent : IActionEvent, IEffectDurationEvent
    {
        private static readonly TargetSet Picked = new();

        [SerializeField] private int _startFrame;
        [SerializeField] private ActionCondition _when;

        [Header("Who")]
        [SerializeField] private EffectTargets _targets = EffectTargets.Self;
        [Tooltip("Selected only: how targets are picked")]
        [SerializeField] private TargetSelector _selector;

        [Header("Restore")]
        [SerializeField, Min(0f)] private float _heal;
        [Tooltip("Shield given back, up to the maximum")]
        [SerializeField, Min(0f)] private float _shield;
        [Tooltip("Plating repaired, up to the maximum")]
        [SerializeField, Min(0f)] private float _plating;
        [Tooltip("Also clears every status effect on each target")]
        [SerializeField] private bool _cleanse;

        [Header("Effects")]
        [Tooltip("Put on each target by their Chance (no damage behind them, so effects that scale with a hit's damage or need one do nothing)")]
        [SerializeField] private StatusEffectApplication[] _statusEffects;
        [Tooltip("Applied for Buff Seconds (needs CharacterStats on the target)")]
        [SerializeField] private StatModifierPreset _buff;
        [Tooltip("Game seconds the buff lasts")]
        [SerializeField, Min(0.1f)] private float _buffSeconds = 6f;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;
        public float EffectSeconds => _buff != null ? _buffSeconds : 0f;

        public void OnEnter(ActionContext ctx)
        {
            if (!_when.IsMet(ctx)) return;

            AbilityContext caster = (ctx as AbilityActionContext)?.Caster;
            switch (_targets)
            {
                case EffectTargets.Self:
                    if (caster != null && caster.Health != null) ApplyTo(caster.Health, caster.Stats, ctx);
                    break;

                case EffectTargets.Struck:
                    foreach (IDamageable struck in ctx.Struck)
                        if (struck is HealthManager health) ApplyTo(health, ctx);
                    break;

                case EffectTargets.Selected:
                    if (_selector == null) return;
                    _selector.Select(new TargetingRequest(ctx.Origin, ctx.Forward, caster?.Health), Picked);
                    foreach (HealthManager health in Picked.Targets) ApplyTo(health, ctx);
                    break;
            }
        }

        public void OnTick(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }

        private void ApplyTo(HealthManager target, ActionContext ctx) =>
            ApplyTo(target, _buff != null ? target.GetComponentInParent<CharacterStats>() : null, ctx);

        private void ApplyTo(HealthManager target, CharacterStats stats, ActionContext ctx)
        {
            if (target.IsDead) return;

            HealthRestore.Apply(target, _heal, _shield, _plating, _cleanse);
            if (_buff != null && stats != null) stats.AddTimed(_buff, _buffSeconds);
            if (_statusEffects != null && target.TryGetComponent(out StatusEffectController status))
                StatusEffectApplication.ApplyTo(status, _statusEffects, ctx.Source);
        }
    }
}
