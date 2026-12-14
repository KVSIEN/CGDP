using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // How a faulty ceiling light behaves (RoomLightingProfile › Faults): steady for a while, then
    // it stutters, snapping between dim and full a few times in a second, and now and then goes
    // out for a moment before it comes back. Still, then sudden, as the GDD has VOID move (More
    // Faction Splits › How things move), and the one light in a row that breaks it (VOID:
    // Architecture › Repetition with one break). Advance gives the light's share of its intensity
    // after each frame; the same seed always plays out the same.
    public sealed class LightFault
    {
        private const float StutterLowest = 0.1f;
        private const float MinStutter = 0.4f, MaxStutter = 1.2f;
        private const float MinFlick = 0.04f, MaxFlick = 0.12f;
        private const float OutChance = 0.5f;
        private const float MinOut = 0.5f, MaxOut = 2.5f;

        private enum State { Steady, Stutter, Out }

        private readonly RandomStream _random;
        private readonly float _minSteady, _maxSteady;
        private State _state = State.Steady;
        // Seconds left in the current state, and to the next snap while stuttering.
        private float _left, _flickLeft;
        private float _brightness = 1f;

        // `minSteady` / `maxSteady`: seconds it stays steady between faults.
        public LightFault(RandomStream random, float minSteady, float maxSteady)
        {
            _random    = random;
            _minSteady = Mathf.Max(0.1f, Mathf.Min(minSteady, maxSteady));
            _maxSteady = Mathf.Max(_minSteady, maxSteady);
            // Each light starts part way through its steady spell, so a row of them doesn't fault together.
            _left = _random.Range(0f, _maxSteady);
        }

        public float Brightness => _brightness;

        public float Advance(float seconds)
        {
            _left -= seconds;
            if (_state == State.Stutter) Flick(seconds);
            if (_left <= 0f) Next();
            return _brightness;
        }

        private void Flick(float seconds)
        {
            _flickLeft -= seconds;
            if (_flickLeft > 0f) return;
            _flickLeft  = _random.Range(MinFlick, MaxFlick);
            _brightness = _brightness >= 1f ? StutterLowest : 1f;
        }

        private void Next()
        {
            switch (_state)
            {
                case State.Steady:
                    _state      = State.Stutter;
                    _left       = _random.Range(MinStutter, MaxStutter);
                    _flickLeft  = 0f;
                    _brightness = StutterLowest;
                    break;
                case State.Stutter when _random.Chance(OutChance):
                    _state      = State.Out;
                    _left       = _random.Range(MinOut, MaxOut);
                    _brightness = 0f;
                    break;
                default:
                    _state      = State.Steady;
                    _left       = _random.Range(_minSteady, _maxSteady);
                    _brightness = 1f;
                    break;
            }
        }
    }
}
