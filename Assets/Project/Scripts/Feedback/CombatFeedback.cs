using UnityEngine;
using CGD.Combat;

namespace CGD.Feedback
{
    // Combat responses for the character it sits on (the Player): hit markers and
    // presets for hits, criticals, sweet-spot hits and kills it deals (the strongest one shown), a preset scaled by how hard it was
    // hit, and a one-off warning when health drops below a threshold.
    public class CombatFeedback : MonoBehaviour
    {
        [Header("Dealing damage")]
        [SerializeField] private FeedbackPreset _hit;
        [SerializeField] private FeedbackPreset _criticalHit;
        [Tooltip("A hit on the part of a blade that bites hardest (a blade profile's sweet spot). Empty = played as a plain hit")]
        [SerializeField] private FeedbackPreset _sweetSpotHit;
        [Tooltip("{0} = the target's name")]
        [SerializeField] private FeedbackPreset _kill;

        [Header("Taking damage")]
        [Tooltip("Intensity scales with the hit as a share of max health")]
        [SerializeField] private FeedbackPreset _damageTaken;
        [SerializeField] private FeedbackPreset _lowHealth;
        [SerializeField, Range(0f, 1f)] private float _lowHealthThreshold = 0.3f;

        private HealthManager _health;
        private bool _lowHealthWarned;

        private void Awake() => TryGetComponent(out _health);

        private void OnEnable()
        {
            CombatEvents.DamageDealt += OnDamageDealt;
            if (_health == null) return;

            _health.OnDamaged += OnDamaged;
            _health.OnChanged += CheckLowHealth;
        }

        private void OnDisable()
        {
            CombatEvents.DamageDealt -= OnDamageDealt;
            if (_health == null) return;

            _health.OnDamaged -= OnDamaged;
            _health.OnChanged -= CheckLowHealth;
        }

        private void OnDamageDealt(DamageReport report)
        {
            if (!IsMine(report.Source) || report.Target == _health) return;

            if (report.Killed)
            {
                HitMarkerFeed.Show(HitMarkerKind.Kill);
                FeedbackBus.Play(_kill, report.Target.DisplayName);
            }
            else if (report.IsCritical)
            {
                HitMarkerFeed.Show(HitMarkerKind.Critical);
                FeedbackBus.Play(_criticalHit);
            }
            else if (report.IsSweetSpot)
            {
                HitMarkerFeed.Show(HitMarkerKind.SweetSpot);
                FeedbackBus.Play(_sweetSpotHit != null ? _sweetSpotHit : _hit);
            }
            else
            {
                HitMarkerFeed.Show(HitMarkerKind.Hit);
                FeedbackBus.Play(_hit);
            }
        }

        private void OnDamaged(float amount)
        {
            float share = _health.MaxHealth > 0f ? amount / _health.MaxHealth : 1f;
            FeedbackBus.Play(_damageTaken, intensity: Mathf.Clamp(share * 4f, 0.25f, 1f));
        }

        // Warns once on the way down; re-arms once health is back above the threshold.
        private void CheckLowHealth()
        {
            if (_health.MaxHealth <= 0f) return;

            bool low = !_health.IsDead && _health.Health / _health.MaxHealth <= _lowHealthThreshold;
            if (low && !_lowHealthWarned) FeedbackBus.Play(_lowHealth);
            _lowHealthWarned = low;
        }

        // Weapons, grenades and abilities all live on or under the character.
        private bool IsMine(DamageSource source) =>
            source.Owner != null && source.Owner.transform.IsChildOf(transform);
    }
}
