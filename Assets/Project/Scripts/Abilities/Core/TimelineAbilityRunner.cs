using UnityEngine;
using CGD.Combat;

namespace CGD.Abilities
{
    public class TimelineAbilityRunner : MonoBehaviour
    {
        [Header("Debug")]
        [SerializeField] private bool  _debugDraw     = true;
        [SerializeField] private float _debugDuration = 0.3f;

        private readonly ActionTimelineRunner _runner = new();
        private AbilityActionContext _ctx;
        private Transform _cameraTransform;

        public bool IsPlaying => _runner.IsRunning;

        // targetPoint anchors WorldOffset events (ground-targeted abilities); null = none.
        public void Play(ActionTimeline timeline, AbilityContext abilityCtx, Vector3? targetPoint = null)
        {
            _cameraTransform = abilityCtx.AimTransform;

            _ctx = new AbilityActionContext
            {
                Caster        = abilityCtx,
                Origin        = _cameraTransform.position,
                Forward       = _cameraTransform.forward,
                Up            = _cameraTransform.up,
                SourceRoot    = abilityCtx.CasterTransform.root,
                Owner         = abilityCtx.Health,
                Source        = abilityCtx.Source,
                HitMask       = timeline.HitMask,
                HasTarget     = targetPoint.HasValue,
                TargetPoint   = targetPoint ?? Vector3.zero,
                DebugDraw     = _debugDraw,
                DebugDuration = _debugDuration,
                // Resource scaling multiplies the timeline's damage events.
                DamageScale   = abilityCtx.Power,
            };

            _runner.Begin(timeline, _ctx);
            // The first frame goes off now rather than at the next physics tick, so an instant ability isn't late.
            _runner.Tick();
        }

        private void FixedUpdate()
        {
            if (!_runner.IsRunning) return;

            if (_cameraTransform != null)
            {
                _ctx.Origin  = _cameraTransform.position;
                _ctx.Forward = _cameraTransform.forward;
                _ctx.Up      = _cameraTransform.up;
            }

            _runner.Tick();
        }

        private void OnDisable()
        {
            _runner.Stop();
        }
    }
}
