using CGD.Timing;

namespace CGD.Feedback
{
    // The freeze-frame on a heavy contact: game time drops to a crawl for a few real-time
    // hundredths of a second, so the hit reads as landing. Only one runs at a time. Clock scale
    // requests multiply, so two stacked freezes would turn 0.05× into 0.0025× and a flurry of
    // hits into a stall; instead a new hit-stop only takes over when it would end later, and
    // then from now. Durations are real seconds, so a freeze never stretches itself out.
    public sealed class HitStop
    {
        private TimeScaleRequest _request;
        private float _endsAt;

        public bool IsActive => _request != null && _request.IsActive;

        // `now` is unscaled time in seconds. Ignored while the clock is paused.
        public void Play(GameClock clock, float timeScale, float realDuration, float now)
        {
            if (clock == null || realDuration <= 0f || clock.IsPaused) return;
            if (IsActive && now + realDuration <= _endsAt) return;

            Stop();
            _request = clock.RequestScale(timeScale, realDuration);
            _endsAt  = now + realDuration;
        }

        public void Stop()
        {
            _request?.Release();
            _request = null;
        }
    }
}
