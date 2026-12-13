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
        [SerializeField] private float _speed = 25f;
        [Min(0f)]
        [SerializeField] private float _gravity;
        [SerializeField] private float _lifetime = 5f;
        [SerializeField] private float _maxDistance = Mathf.Infinity;
        [SerializeField] private StatusEffectApplication[] _onHitEffects;
        [Tooltip("How it behaves in flight and when it goes off (empty = the prefab's own profile)")]
        [SerializeField] private ProjectileProfile _profile;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;

        public void OnEnter(ActionContext ctx)
        {
            if (_prefab == null) return;

            Vector3 spawnPos = ctx.Origin + ctx.Forward * _spawnOffset;
            var info = ctx.Prepare(new DamageInfo(_damage, source: ctx.Source, onHitEffects: _onHitEffects));
            Projectile.Spawn(_prefab, spawnPos, new ProjectileLaunch
            {
                Damage    = info,
                Velocity  = ctx.Forward * _speed,
                Gravity   = _gravity,
                Lifetime  = _lifetime,
                MaxDistance = _maxDistance,
                HitMask   = ctx.HitMask,
                Falloff   = DamageFalloff.None,
                Profile   = _profile,
            });
        }

        public void OnTick(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }
    }
}
