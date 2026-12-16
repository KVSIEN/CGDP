using System;
using UnityEngine;
using CGD.Combat;
using CGD.Stats;
using CGD.Targeting;

namespace CGD.Abilities
{
    // Gives its targets something, and optionally hurts them: health, shield or plating back, a cleanse,
    // status effects (a slow, a mark, a regen), a timed stat buff and a damage hit (with a siphon back to
    // the caster). Aimed at the caster it is a buff or a heal; at what a strike hit, a debuff; at a
    // selector's picks, a heal for allies, a curse or a strike for enemies (a cone blast, the enemy under
    // the crosshair).
    // Combine with hit events in one timeline for any mix: a strike that heals on hit, a dash that
    // ends in a shield, a blast that weakens everyone it touched.
    [Serializable]
    public class ApplyEffectsEvent : IActionEvent, IEffectDurationEvent, IAbilityGate, IAbilityTargeting
    {
        private static readonly TargetSet Picked = new();

        // What this firing's damage took off its targets, for the siphon (events go off one at a time).
        private static float _dealt;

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

        [Header("Damage")]
        [Tooltip("Damage dealt to each target (after the cast's power). 0 = none")]
        [SerializeField, Min(0f)] private float _damage;
        [Range(0f, 1f)]
        [SerializeField] private float _armorPenetration;
        [SerializeField] private DamageType _damageType = DamageType.Physical;
        [Tooltip("Rolled on every target the damage hits (a poison, a burn)")]
        [SerializeField] private StatusEffectApplication[] _onHitEffects;
        [Tooltip("Share of the damage dealt that comes back to the caster as health (a siphon). 1 = all of it; above 1 heals more than it took. 0 = none")]
        [SerializeField, Min(0f)] private float _selfHealShare;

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
        [Tooltip("Health the buff adds comes filled, rather than missing (gone again when the buff ends)")]
        [SerializeField] private bool _chargeAddedHealth;
        [Tooltip("Shield capacity the buff adds comes charged, rather than empty to recharge (gone again when the buff ends)")]
        [SerializeField] private bool _chargeAddedShield;
        [Tooltip("Plating capacity the buff adds comes fitted, rather than empty to be repaired (gone again when the buff ends)")]
        [SerializeField] private bool _chargeAddedPlating;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;
        public float EffectSeconds => _buff != null ? _buffSeconds : 0f;

        // Total given back to each target, for balance checks.
        public float RestoreTotal => _heal + _shield + _plating;

        public TargetArea Area => _targets == EffectTargets.Selected && _selector != null ? _selector.Area : TargetArea.None;
        public bool ChecksAim => _targets == EffectTargets.Selected && _selector != null;

        public RestoreKinds Restores =>
            (_heal > 0f ? RestoreKinds.Health : 0) | (_shield > 0f ? RestoreKinds.Shield : 0) | (_plating > 0f ? RestoreKinds.Plating : 0);

        // On the caster: usable when it has a buff to take, something to restore or an effect to receive.
        // Aimed at a selector's picks: when at least one would be affected (an enemy in reach, an ally
        // short of what it gives). Aimed at what was struck it can't tell (who is struck isn't known
        // until it goes off).
        public bool? CanAct(AbilityContext caster)
        {
            if (_when != ActionCondition.Always) return null;

            if (_targets == EffectTargets.Selected) return SelectFor(caster) > 0;
            if (_targets != EffectTargets.Self) return null;
            if (caster.Health == null) return false;

            return (_buff != null && caster.Stats != null)
                || (_statusEffects != null && _statusEffects.Length > 0)
                || (_damage > 0f && caster.Health.CanBeDamagedBy(caster.Source))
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
                    DropUnaffected(Picked, ctx.Source);
                    foreach (HealthManager health in Picked.Targets) ApplyTo(health, ctx);
                    break;
            }

            if (_dealt > 0f && _selfHealShare > 0f && caster != null && caster.Health != null && !caster.Health.IsDead)
                caster.Health.Heal(_dealt * _selfHealShare);
            _dealt = 0f;
        }

        // Picks as the ability would at the caster's aim; how many would be affected.
        private int SelectFor(AbilityContext caster)
        {
            if (_selector == null) return 0;

            Transform aim = caster.AimTransform != null ? caster.AimTransform : caster.CasterTransform;
            _selector.Select(new TargetingRequest(aim.position, aim.forward, caster.Health), Picked);
            DropUnaffected(Picked, caster.Source);
            return Picked.Count;
        }

        // Team filtering in HealthManager would already make damage to allies a no-op; this keeps them
        // (and those with nothing to restore) out of what decides whether the event can act at all.
        private void DropUnaffected(TargetSet set, DamageSource source)
        {
            for (int i = set.Count - 1; i >= 0; i--)
                if (!WouldAffect(set.Targets[i], source)) set.Targets.RemoveAt(i);
        }

        private bool WouldAffect(HealthManager target, DamageSource source) =>
            (_damage > 0f && target.CanBeDamagedBy(source))
            || (_statusEffects != null && _statusEffects.Length > 0)
            || _buff != null
            || HealthRestore.Helps(target, _heal, _shield, _plating, _cleanse);

        public void OnTick(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }

        private void AddBuff(HealthManager target, CharacterStats stats, float power)
        {
            float healthBefore  = target.MaxHealth;
            float shieldBefore  = target.MaxShield;
            float platingBefore = target.MaxPlating;
            stats.AddTimed(_buff, _buffSeconds * PowerFor(PowerScaling.BuffTime, power),
                           PowerFor(PowerScaling.BuffStrength, power));
            if (_chargeAddedHealth)  target.Heal(target.MaxHealth - healthBefore);
            if (_chargeAddedShield)  target.RestoreShield(target.MaxShield - shieldBefore);
            if (_chargeAddedPlating) target.RestorePlating(target.MaxPlating - platingBefore);
        }

        // The cast's power for a part this event scales by it; 1 for the parts it leaves as authored.
        private float PowerFor(PowerScaling part, float power) => (_scaledByPower & part) != 0 ? power : 1f;

        // What the hit actually took off the target (after armor, and only what it had left).
        private void Strike(HealthManager target, ActionContext ctx)
        {
            DamageInfo hit = ctx.Prepare(new DamageInfo(_damage, _armorPenetration, _damageType, source: ctx.Source, onHitEffects: _onHitEffects));
            float before = target.Health + target.Shield + target.Plating;
            target.TakeDamage(hit);
            _dealt += Mathf.Max(0f, before - (target.Health + target.Shield + target.Plating));
            ctx.RecordHit(target);
        }

        private void ApplyTo(HealthManager target, ActionContext ctx) =>
            ApplyTo(target, _buff != null ? target.GetComponentInParent<CharacterStats>() : null, ctx);

        private void ApplyTo(HealthManager target, CharacterStats stats, ActionContext ctx)
        {
            if (target.IsDead) return;

            float power = (ctx as AbilityActionContext)?.Power ?? 1f;
            float restore = PowerFor(PowerScaling.Restore, power);
            float healing = _heal * restore * PlayerStatRules.HealingPower((ctx as AbilityActionContext)?.Caster?.Stats);
            HealthRestore.Apply(target, healing, _shield * restore, _plating * restore, _cleanse);
            if (_damage > 0f) Strike(target, ctx);
            if (_buff != null && stats != null) AddBuff(target, stats, power);
            if (_statusEffects != null && target.TryGetComponent(out StatusEffectController status))
                StatusEffectApplication.ApplyTo(status, _statusEffects, ctx.Source);
        }
    }
}
