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
    public class ApplyEffectsEvent : IActionEvent, IEffectDurationEvent, IAbilityGate
    {
        private static readonly TargetSet Picked = new();

        [SerializeField] private int _startFrame;
        [SerializeField] private ActionCondition _when;

        [Header("Who")]
        [SerializeField] private EffectTargets _targets = EffectTargets.Self;
        [Tooltip("Selected only: how targets are picked")]
        [SerializeField] private TargetSelector _selector;

        [Header("Restore")]
        [Tooltip("Health given back, scaled by the caster's Healing Power stat")]
        [SerializeField, Min(0f)] private float _heal;
        [Tooltip("Shield given back, up to the maximum")]
        [SerializeField, Min(0f)] private float _shield;
        [Tooltip("Plating repaired, up to the maximum")]
        [SerializeField, Min(0f)] private float _plating;
        [Tooltip("Also clears every status effect on each target")]
        [SerializeField] private bool _cleanse;

        [Header("Power")]
        [Tooltip("What the cast's power (Surge scaling, Ability Power) multiplies: the amounts restored, how long the buff lasts, how big it is. Status effects are not scaled")]
        [SerializeField] private PowerScaling _scaledByPower = PowerScaling.None;

        [Header("Effects")]
        [Tooltip("Put on each target by their Chance (no damage behind them, so effects that scale with a hit's damage or need one do nothing)")]
        [SerializeField] private StatusEffectApplication[] _statusEffects;
        [Tooltip("Applied for Buff Seconds (needs CharacterStats on the target)")]
        [SerializeField] private StatModifierPreset _buff;
        [Tooltip("Game seconds the buff lasts")]
        [SerializeField, Min(0.1f)] private float _buffSeconds = 6f;
        [Tooltip("Shield capacity the buff adds comes charged, rather than empty to recharge (gone again when the buff ends)")]
        [SerializeField] private bool _chargeAddedShield;
        [Tooltip("Plating capacity the buff adds comes fitted, rather than empty to be repaired (gone again when the buff ends)")]
        [SerializeField] private bool _chargeAddedPlating;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;
        public float EffectSeconds => _buff != null ? _buffSeconds : 0f;

        // On the caster: usable when it has a buff to take, something to restore or an effect to receive.
        // Aimed at anyone else it can't tell (who is struck or picked isn't known until it goes off).
        public bool? CanAct(AbilityContext caster)
        {
            if (_when != ActionCondition.Always || _targets != EffectTargets.Self) return null;
            if (caster.Health == null) return false;

            return (_buff != null && caster.Stats != null)
                || (_statusEffects != null && _statusEffects.Length > 0)
                || HealthRestore.Helps(caster.Health, _heal, _shield, _plating, _cleanse);
        }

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

        private void AddBuff(HealthManager target, CharacterStats stats, float power)
        {
            float shieldBefore  = target.MaxShield;
            float platingBefore = target.MaxPlating;
            stats.AddTimed(_buff, _buffSeconds * PowerFor(PowerScaling.BuffTime, power),
                           PowerFor(PowerScaling.BuffStrength, power));
            if (_chargeAddedShield)  target.RestoreShield(target.MaxShield - shieldBefore);
            if (_chargeAddedPlating) target.RestorePlating(target.MaxPlating - platingBefore);
        }

        // The cast's power for a part this event scales by it; 1 for the parts it leaves as authored.
        private float PowerFor(PowerScaling part, float power) => (_scaledByPower & part) != 0 ? power : 1f;

        private void ApplyTo(HealthManager target, ActionContext ctx) =>
            ApplyTo(target, _buff != null ? target.GetComponentInParent<CharacterStats>() : null, ctx);

        private void ApplyTo(HealthManager target, CharacterStats stats, ActionContext ctx)
        {
            if (target.IsDead) return;

            float power = (ctx as AbilityActionContext)?.Power ?? 1f;
            float restore = PowerFor(PowerScaling.Restore, power);
            float healing = _heal * restore * PlayerStatRules.HealingPower((ctx as AbilityActionContext)?.Caster?.Stats);
            HealthRestore.Apply(target, healing, _shield * restore, _plating * restore, _cleanse);
            if (_buff != null && stats != null) AddBuff(target, stats, power);
            if (_statusEffects != null && target.TryGetComponent(out StatusEffectController status))
                StatusEffectApplication.ApplyTo(status, _statusEffects, ctx.Source);
        }
    }
}
