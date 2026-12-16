using System;
using CGD.Items;
using CGD.Stats;

namespace CGD.Player
{
    // Everything that scales the player's movement. Gear, perks, buffs and abilities act through
    // CharacterStats (the movement stats on ItemStat); slows through Stunnable. The movement
    // components read the results here and never look at either themselves, so a new source of
    // speed, jump height or dodge range is a modifier on a stat, not a change to the movement
    // code. Base values stay in PlayerMovementSettings.
    //
    // The scales are cached and recomputed on the first read after one of those sources changes
    // (a movement stat's modifiers, or MarkDirty for a new slow), not every physics step.
    public sealed class MovementModifiers : IDisposable
    {
        private readonly ModifierSet<ItemStat> _stats;
        private readonly Func<float> _slow;

        private bool  _dirty = true;
        private float _speed         = 1f;
        private float _jumpHeight    = 1f;
        private float _dodgeDistance = 1f;
        private float _dodgeCooldown = 1f;
        private float _climbSpeed    = 1f;

        public MovementModifiers(ModifierSet<ItemStat> stats, Func<float> slow)
        {
            _stats = stats;
            _slow  = slow;
            if (_stats != null) _stats.Changed += OnStatChanged;
        }

        // Walk, sprint, crouch, slide and the speed a jump carries: the MovementSpeed stat times
        // the strongest slow, weakened by SlowResistance.
        public float Speed { get { EnsureFresh(); return _speed; } }
        public float JumpHeight { get { EnsureFresh(); return _jumpHeight; } }
        // Scales a dodge's speed, so its distance.
        public float DodgeDistance { get { EnsureFresh(); return _dodgeDistance; } }
        // Scales a dodge's cooldown: below 1 is quicker.
        public float DodgeCooldown { get { EnsureFresh(); return _dodgeCooldown; } }
        public float ClimbSpeed { get { EnsureFresh(); return _climbSpeed; } }

        // The slow changed: the next read resolves again.
        public void MarkDirty() => _dirty = true;

        // Resolves now, whether or not anything changed.
        public void Refresh()
        {
            _dirty = false;
            _speed         = MovementStatRules.Speed(_stats) * MovementStatRules.Slow(_stats, _slow != null ? _slow() : 1f);
            _jumpHeight    = MovementStatRules.JumpHeight(_stats);
            _dodgeDistance = MovementStatRules.DodgeDistance(_stats);
            _dodgeCooldown = MovementStatRules.DodgeCooldown(_stats);
            _climbSpeed    = MovementStatRules.ClimbSpeed(_stats);
        }

        public void Dispose()
        {
            if (_stats != null) _stats.Changed -= OnStatChanged;
        }

        private void EnsureFresh()
        {
            if (_dirty) Refresh();
        }

        private void OnStatChanged(ItemStat stat)
        {
            if (MovementStatRules.Affects(stat)) _dirty = true;
        }
    }
}
