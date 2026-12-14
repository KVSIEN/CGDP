using UnityEngine;

namespace CGD.Combat
{
    // Goes off when the HealthManager it sits on dies: an explosive barrel, a gas tank, an enemy
    // that bursts into an acid pool. The blast is teamless by default, so it hurts everyone it
    // reaches (its own side too); whoever landed the killing hit is credited with what it kills.
    [RequireComponent(typeof(HealthManager))]
    public class DeathPayload : MonoBehaviour
    {
        [SerializeField] private Payload _payload = new();

        [Header("Damage at the centre")]
        [SerializeField, Min(0f)] private float _damage = 60f;
        [SerializeField] private DamageType _damageType = DamageType.Physical;
        [SerializeField, Range(0f, 1f)] private float _armorPenetration = 0f;
        [Tooltip("Applied by the blast and by any lingering ground it leaves")]
        [SerializeField] private StatusEffectApplication[] _onHitEffects;
        [SerializeField] private LayerMask _hitMask = ~0;

        [Tooltip("Off: hurts everyone it reaches. On: spares its own side (an enemy's death burst that only hits the player)")]
        [SerializeField] private bool _sparesItsSide;
        [Tooltip("Where it goes off, from this object's origin (an enemy's chest, a barrel's middle)")]
        [SerializeField] private Vector3 _offset = new(0f, 0.6f, 0f);

        private HealthManager _health;

        private void Awake() => _health = GetComponent<HealthManager>();

        private void OnEnable()  => _health.OnDeath += GoOff;
        private void OnDisable() => _health.OnDeath -= GoOff;

        private void GoOff()
        {
            DamageSource source = _sparesItsSide ? DamageSource.Of(gameObject) : new DamageSource(gameObject, Team.None);
            var damage = new DamageInfo(_damage, _armorPenetration, _damageType, source: source,
                                        onHitEffects: _onHitEffects, instigator: _health.LastHitSource);

            _payload.GoOff(new PayloadHit
            {
                Point   = transform.TransformPoint(_offset),
                Heading = Vector3.up,
                Damage  = damage,
                HitMask = _hitMask,
                Owner   = transform,
                Gravity = -Physics.gravity.y,
            });
        }
    }
}
