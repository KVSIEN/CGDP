using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Combat
{
    // Movement slow, stun and knockback state for any character that moves. Status effects
    // (e.g. Ice) and abilities write to it; PlayerMovement and EnemyAI read it. Cleared on death.
    // Stuns only ever extend (a short stun never cuts a long one short), and each source
    // keeps its own slow — the strongest one applies, and ending one leaves the others.
    [DisallowMultipleComponent]
    public class Stunnable : MonoBehaviour
    {
        private readonly Dictionary<object, float> _slows = new();
        private readonly HashSet<object> _holds = new();
        private readonly Dictionary<object, FadingSlow> _fading = new();
        private readonly List<object> _fadeKeys = new();
        private float _speedMultiplier = 1f;
        private float _buildupStunImmuneUntil;
        private CooldownTimer _stunTimer;
        private HealthManager _health;

        private Vector3 _pushVelocity;
        private float   _pushDuration;
        private float   _pushLeft;

        // 1 = full speed; the strongest active slow otherwise.
        public float SpeedMultiplier => _speedMultiplier;

        // The slow changed (a new one, one ending, a daze easing back): whoever caches speed asks again.
        public event Action SpeedChanged;

        // Being shoved: the mover carries the character along KnockbackVelocity instead of walking.
        public bool IsKnockedBack => _pushLeft > 0f;

        // Horizontal, easing out to nothing over the push so it lands rather than stops dead.
        public Vector3 KnockbackVelocity => IsKnockedBack ? _pushVelocity * (_pushLeft / _pushDuration) : Vector3.zero;

        // Shoves the character along velocity's horizontal part for duration seconds, stunned
        // throughout (no walking or acting against it). A new push replaces one under way.
        public void Knockback(Vector3 velocity, float duration)
        {
            if (duration <= 0f) return;

            velocity.y    = 0f;
            _pushVelocity = velocity;
            _pushDuration = _pushLeft = duration;
            ApplyStun(duration);
        }

        // Stunned by a timer, or for as long as something holds the character in place (a grab
        // that lasts until the player breaks free).
        public bool IsStunned => !_stunTimer.IsReady || _holds.Count > 0;

        public void AddHold(object source) => _holds.Add(source);

        public void RemoveHold(object source) => _holds.Remove(source);

        public void ApplyStun(float duration)
        {
            if (duration > _stunTimer.Remaining) _stunTimer.Start(duration);
        }

        // Stuns from a status build-up (Ice reaching its last stack) — refused while the grace after
        // the previous one runs, so a heavy hitter can't chain freezes and lock a target down for
        // good. True if it stunned. The grace counts from the end of the stun.
        public bool TryStunFromBuildup(float duration, float grace)
        {
            if (Time.time < _buildupStunImmuneUntil) return false;

            ApplyStun(duration);
            _buildupStunImmuneUntil = Time.time + duration + grace;
            return true;
        }

        // multiplier: 0 = stopped, 1 = no slow. Calling again with the same source replaces its slow.
        public void SetSlow(object source, float multiplier)
        {
            _slows[source] = Mathf.Clamp01(multiplier);
            Recalculate();
        }

        public void ClearSlow(object source)
        {
            if (_slows.Remove(source)) Recalculate();
        }

        // A daze: slowed to `multiplier` at once, easing back to full speed over `duration` seconds.
        // Calling again with the same source starts it over.
        public void SetFadingSlow(object source, float multiplier, float duration)
        {
            if (duration <= 0f) return;

            _fading[source] = new FadingSlow(Mathf.Clamp01(multiplier), duration);
            Recalculate();
        }

        public void Clear()
        {
            _slows.Clear();
            _fading.Clear();
            _holds.Clear();
            SetSpeedMultiplier(1f);
            _pushLeft = 0f;
            _stunTimer.Reset();
            _buildupStunImmuneUntil = 0f;
        }

        private void Recalculate()
        {
            float strongest = 1f;
            foreach (float multiplier in _slows.Values)
                strongest = Mathf.Min(strongest, multiplier);
            foreach (FadingSlow fading in _fading.Values)
                strongest = Mathf.Min(strongest, fading.Current);
            SetSpeedMultiplier(strongest);
        }

        private void SetSpeedMultiplier(float value)
        {
            if (Mathf.Approximately(value, _speedMultiplier)) return;

            _speedMultiplier = value;
            SpeedChanged?.Invoke();
        }

        private void TickFading(float deltaTime)
        {
            _fadeKeys.Clear();
            _fadeKeys.AddRange(_fading.Keys);
            foreach (object source in _fadeKeys)
            {
                FadingSlow fading = _fading[source].Advanced(deltaTime);
                if (fading.IsOver) _fading.Remove(source);
                else               _fading[source] = fading;
            }
            Recalculate();
        }

        private readonly struct FadingSlow
        {
            private readonly float _start;
            private readonly float _duration;
            private readonly float _elapsed;

            public FadingSlow(float start, float duration, float elapsed = 0f)
            {
                _start    = start;
                _duration = duration;
                _elapsed  = elapsed;
            }

            public bool  IsOver  => _elapsed >= _duration;
            public float Current => Mathf.Lerp(_start, 1f, _elapsed / _duration);

            public FadingSlow Advanced(float deltaTime) => new(_start, _duration, _elapsed + deltaTime);
        }

        private void Awake()
        {
            if (TryGetComponent(out _health)) _health.OnDeath += Clear;
        }

        private void OnDestroy()
        {
            if (_health != null) _health.OnDeath -= Clear;
        }

        private void Update()
        {
            _stunTimer.Tick(Time.deltaTime);
            if (_fading.Count > 0) TickFading(Time.deltaTime);
            if (_pushLeft > 0f) _pushLeft = Mathf.Max(0f, _pushLeft - Time.deltaTime);
        }
    }
}
