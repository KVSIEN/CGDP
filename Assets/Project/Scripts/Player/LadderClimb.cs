using UnityEngine;
using CGD.Interaction;

namespace CGD.Player
{
    // Climbing a ladder (Ladder), an exclusive motion PlayerMovement runs while it lasts, as it
    // does a mantle: the body is kinematic and held in front of the rungs, Move forward/back
    // climbs up/down at Climb Speed, Jump lets go (pushed off the rungs, then falling as usual).
    // Taken from the top, the climber first steps over the edge onto the rungs; reaching the top
    // they step off onto the ladder's exit; reaching the bottom they stand there.
    internal sealed class LadderClimb
    {
        // Feet held this far out from the rungs.
        private const float StandOff = 0.45f;
        // Taken from the top, the climb starts this far below the upper floor.
        private const float TopEntryDrop = 0.6f;
        // How close to the top or bottom counts as there.
        private const float EndSlack = 0.05f;
        // Moves onto and off the ladder run this much faster than climbing.
        private const float StepSpeedMultiplier = 2f;
        // Letting go pushes off the rungs this hard, and a little up.
        private const float LetGoPush = 2.5f;
        private const float LetGoLift = 1.5f;

        private enum Phase { None, Entering, Climbing, Leaving }

        private readonly Rigidbody _rb;
        private Ladder _ladder;
        private Phase _phase;
        private float _speed;
        private Vector3 _stepVia;
        private Vector3 _stepTo;
        private bool _viaReached;

        public LadderClimb(Rigidbody rb) => _rb = rb;

        public bool IsClimbing => _phase != Phase.None;

        // Takes hold of `ladder`: from the top when the feet are at or above its head, else from
        // where they are along it.
        public void Start(Ladder ladder, float climbSpeed)
        {
            _ladder = ladder;
            _speed  = Mathf.Max(0.1f, climbSpeed);
            Vector3 feet = _rb.position;
            bool fromTop = feet.y >= ladder.Top.y - EndSlack * 4f;
            float height = fromTop ? ladder.Top.y - TopEntryDrop : Mathf.Clamp(feet.y, ladder.Bottom.y, ladder.Top.y - TopEntryDrop);

            _rb.linearVelocity = Vector3.zero;
            _rb.isKinematic    = true;
            // From the top: across over the edge at floor height, then down onto the rungs.
            StepTo(fromTop ? ladder.HoldAt(ladder.Top.y + EndSlack, StandOff) : ladder.HoldAt(height, StandOff),
                   ladder.HoldAt(height, StandOff), Phase.Entering);
        }

        // Stops where it is and gives the body back to physics.
        public void Stop()
        {
            if (_phase == Phase.None) return;
            _phase          = Phase.None;
            _ladder         = null;
            _rb.isKinematic = false;
        }

        // One physics step: `climb` the forward/back input (-1..1), `letGo` whether Jump was pressed.
        public void Tick(float climb, bool letGo, float deltaTime)
        {
            if (_ladder == null)
            {
                Stop();
                return;
            }
            if (_phase is Phase.Entering or Phase.Leaving)
            {
                Step(deltaTime);
                return;
            }
            if (letGo)
            {
                LetGo();
                return;
            }

            float height = _rb.position.y + climb * _speed * deltaTime;
            if (climb > 0f && height >= _ladder.Top.y - EndSlack)
            {
                StepTo(_ladder.HoldAt(_ladder.Top.y + EndSlack, StandOff), _ladder.Exit, Phase.Leaving);
                return;
            }
            if (climb < 0f && height <= _ladder.Bottom.y + EndSlack)
            {
                _rb.position = _ladder.HoldAt(_ladder.Bottom.y, StandOff);
                Stop();
                return;
            }
            _rb.MovePosition(_ladder.HoldAt(Mathf.Clamp(height, _ladder.Bottom.y, _ladder.Top.y), StandOff));
        }

        private void StepTo(Vector3 via, Vector3 to, Phase phase)
        {
            _stepVia    = via;
            _stepTo     = to;
            _viaReached = false;
            _phase      = phase;
        }

        // Moves through `via` to `to`; then climbs (onto the ladder) or stands (off it).
        private void Step(float deltaTime)
        {
            Vector3 target = _viaReached ? _stepTo : _stepVia;
            Vector3 next = Vector3.MoveTowards(_rb.position, target, _speed * StepSpeedMultiplier * deltaTime);
            _rb.MovePosition(next);
            if ((next - target).sqrMagnitude > EndSlack * EndSlack) return;

            if (!_viaReached)
            {
                _viaReached = true;
                return;
            }
            if (_phase == Phase.Entering)
            {
                _phase = Phase.Climbing;
                return;
            }
            _rb.position = _stepTo;
            Stop();
        }

        private void LetGo()
        {
            Vector3 push = _ladder.Facing * LetGoPush + Vector3.up * LetGoLift;
            Stop();
            _rb.linearVelocity = push;
        }
    }
}
