using System;
using UnityEngine;

namespace CGD.Combat
{
    [Serializable]
    public class SpawnProjectileEvent : IActionEvent
    {
        [SerializeField] private int _startFrame;

        [Header("Projectile")]
        [SerializeField] private GameObject _prefab;
        [SerializeField] private float _spawnOffset = 1.5f;
        [SerializeField] private float _damage = 25f;
        [Range(0f, 1f)]
        [SerializeField] private float _armorPenetration;
        [SerializeField] private DamageType _damageType = DamageType.Physical;
        [SerializeField] private float _speed = 25f;
        [Min(0f)]
        [SerializeField] private float _gravity;
        [SerializeField] private float _lifetime = 5f;
        [SerializeField] private float _maxDistance = Mathf.Infinity;
        [Tooltip("Metres: thickness of the projectile, so near misses still hit. 0 = a thin ray")]
        [SerializeField, Min(0f)] private float _hitRadius;
        [Tooltip("Metres: everyone this close to where it lands is hurt (and affected) too. 0 = none")]
        [SerializeField, Min(0f)] private float _blastRadius;
        [Tooltip("Targets it passes through, hurting and affecting each, before the next one stops it (0 = the first stops it). Walls always stop it")]
        [SerializeField, Min(0)] private int _pierce;
        [SerializeField] private StatusEffectApplication[] _onHitEffects;
        [Tooltip("How it behaves in flight and when it goes off (empty = the prefab's own profile)")]
        [SerializeField] private ProjectileProfile _profile;

        [Header("Volley")]
        [Tooltip("Projectiles fired at once (a shotgun's pellets). Each that lands is its own hit, so its on-hit effects roll per projectile")]
        [SerializeField, Min(1)] private int _count = 1;
        [Tooltip("Degrees each may stray from the aim (half the cone's width). 0 = all straight ahead")]
        [SerializeField, Range(0f, 45f)] private float _spreadAngle;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;

        public void OnEnter(ActionContext ctx)
        {
            if (_prefab == null) return;

            Vector3 spawnPos = ctx.Origin + ctx.Forward * _spawnOffset;
            // Every projectile carries the same hit; it ignores its source's colliders.
            var info = ctx.Prepare(new DamageInfo(_damage, _armorPenetration, _damageType, source: ctx.Source, onHitEffects: _onHitEffects));
            for (int i = 0; i < _count; i++)
            {
                Vector3 direction = _spreadAngle > 0f ? ShotSpread.Direction(ctx.Forward, _spreadAngle) : ctx.Forward;
                Projectile.Spawn(_prefab, spawnPos, new ProjectileLaunch
                {
                    Damage      = info,
                    Velocity    = direction * _speed,
                    Gravity     = _gravity,
                    Lifetime    = _lifetime,
                    MaxDistance = _maxDistance,
                    HitMask     = ctx.HitMask,
                    Falloff     = DamageFalloff.None,
                    HitRadius   = _hitRadius,
                    BlastRadius = _blastRadius,
                    Pierce      = _pierce,
                    Profile     = _profile,
                });
            }
        }

        public void OnTick(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }
    }
}
