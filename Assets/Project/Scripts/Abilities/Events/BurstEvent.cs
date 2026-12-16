using System;
using UnityEngine;
using CGD.Combat;
using CGD.Targeting;

namespace CGD.Abilities
{
    // A blast out from the caster: everything hostile within Radius takes damage, rigid bodies near it
    // are launched away and, optionally, whoever was hit is thrown back (stunned for the push). Walls
    // stop it by the timeline's Cover Mask: what is wholly behind one is spared, what shows round its edge
    // or over its top is hit. The shockwave, the burrow's eruption, a cloud's poison burst and the shield
    // discharge (which spends the caster's whole shield for its damage) are this event.
    [Serializable]
    public class BurstEvent : IActionEvent, IAbilityRequirement, IAbilityTargeting
    {
        // The burst goes out from the caster's chest, so the floor never hides anyone from it.
        private const float BurstHeight = 1f;

        private static readonly AreaHits Area32 = new(32);

        [SerializeField] private int _startFrame;

        [Header("Reach")]
        [SerializeField, Min(0.1f)] private float _radius = 6f;

        [Header("Damage")]
        [SerializeField, Min(0f)] private float _damage = 20f;
        [Range(0f, 1f)]
        [SerializeField] private float _armorPenetration;
        [SerializeField] private DamageType _damageType = DamageType.Physical;
        [Tooltip("Rolled on everyone it hits (a poison, a slow, a shock)")]
        [SerializeField] private StatusEffectApplication[] _onHitEffects;

        [Header("Shield")]
        [Tooltip("Spend the caster's whole shield: damage is then this much per point spent, instead of Damage. 0 = the shield isn't touched")]
        [SerializeField, Min(0f)] private float _damagePerShieldSpent;
        [Tooltip("The shield that must be up to cast (only with Damage Per Shield Spent)")]
        [SerializeField, Min(0f)] private float _minShield = 10f;

        [Header("Push")]
        [Tooltip("Velocity change given to rigid bodies in reach, straight away from the caster. 0 = none")]
        [SerializeField, Min(0f)] private float _force = 18f;
        [Tooltip("m/s: how hard characters hit are thrown away from the caster (eases out over the push). 0 = none")]
        [SerializeField, Min(0f)] private float _knockbackSpeed;
        [Tooltip("Seconds the knockback lasts; they can't walk or act until it ends. Distance ≈ speed × duration ÷ 2")]
        [SerializeField, Min(0f)] private float _knockbackSeconds = 0.4f;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;

        public TargetArea Area => TargetArea.AroundCaster(_radius);
        public bool ChecksAim => false;
        public RestoreKinds Restores => RestoreKinds.None;

        // Spending the shield needs some to spend; otherwise a burst can always go off.
        public bool IsMet(AbilityContext caster) =>
            _damagePerShieldSpent <= 0f || (caster.Health != null && caster.Health.Shield >= _minShield);

        public void OnEnter(ActionContext ctx)
        {
            if (ctx is not AbilityActionContext action) return;

            AbilityContext caster = action.Caster;
            Vector3 center = caster.CasterTransform.position;

            float damage = _damage;
            if (_damagePerShieldSpent > 0f)
            {
                float spent = caster.Health != null ? caster.Health.DrainShield(caster.Health.Shield) : 0f;
                if (spent <= 0f) return;
                damage = spent * _damagePerShieldSpent;
            }

            Area32.Gather(center + Vector3.up * BurstHeight, _radius, ctx.HitMask, ctx.CoverMask);

            if (damage > 0f)
            {
                DamageInfo hit = ctx.Prepare(new DamageInfo(damage, _armorPenetration, _damageType, source: ctx.Source, onHitEffects: _onHitEffects));
                // Team filtering in HealthManager keeps the caster and allies unharmed.
                foreach (AreaHit area in Area32.Hits)
                {
                    area.Target.TakeDamage(hit);
                    ctx.RecordHit(area.Target);
                }
            }

            if (_knockbackSpeed > 0f) KnockBack(center, ctx.Source, caster.CasterTransform);
            if (_force > 0f) Launch(center, caster.CasterRigidbody);
        }

        public void OnTick(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }

        private void Launch(Vector3 center, Rigidbody casterBody)
        {
            for (int i = 0; i < Area32.ColliderCount; i++)
            {
                Collider col = Area32.ColliderAt(i);
                Rigidbody rb = col.attachedRigidbody;
                if (rb == null || rb.isKinematic || rb == casterBody || !Area32.Reaches(col)) continue;

                Vector3 dir = (col.transform.position - center).normalized;
                rb.AddForce(dir * _force, ForceMode.VelocityChange);
            }
        }

        private void KnockBack(Vector3 center, DamageSource source, Transform caster)
        {
            foreach (AreaHit area in Area32.Hits)
            {
                if (area.Target is not HealthManager target || target.transform == caster) continue;
                if (target.IsDead || !target.CanBeDamagedBy(source) || !target.TryGetComponent(out Stunnable stunnable)) continue;

                Vector3 away = target.transform.position - center;
                away.y = 0f;
                // Standing right on the caster (likely facing it): straight backwards.
                if (away.sqrMagnitude < 0.0001f) away = -target.transform.forward;
                stunnable.Knockback(away.normalized * _knockbackSpeed, _knockbackSeconds);
            }
        }
    }
}
