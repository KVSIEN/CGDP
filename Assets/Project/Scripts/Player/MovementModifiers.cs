using System;
using CGD.Items;
using CGD.Stats;

namespace CGD.Player
{
    // Everything that scales the player's movement, resolved once per physics step. Gear, perks,
    // buffs and abilities act through CharacterStats (the movement stats on ItemStat); slows
    // through Stunnable. The movement components read the results here and never look at either
    // themselves, so a new source of speed, jump height or dodge range is a modifier on a stat,
    // not a change to the movement code. Base values stay in PlayerMovementSettings.
    public sealed class MovementModifiers
    {
        private readonly ModifierSet<ItemStat> _stats;
        private readonly Func<float> _slow;

        public MovementModifiers(ModifierSet<ItemStat> stats, Func<float> slow)
        {
            _stats = stats;
            _slow  = slow;
            Refresh();
        }

        // Walk, sprint, crouch, slide and the speed a jump carries: the MovementSpeed stat times
        // the strongest slow, weakened by SlowResistance.
        public float Speed { get; private set; } = 1f;
        public float JumpHeight { get; private set; } = 1f;
        // Scales a dodge's speed, so its distance.
        public float DodgeDistance { get; private set; } = 1f;
        // Scales a dodge's cooldown: below 1 is quicker.
        public float DodgeCooldown { get; private set; } = 1f;
        public float ClimbSpeed { get; private set; } = 1f;

        public void Refresh()
        {
            Speed         = MovementStatRules.Speed(_stats) * MovementStatRules.Slow(_stats, _slow != null ? _slow() : 1f);
            JumpHeight    = MovementStatRules.JumpHeight(_stats);
            DodgeDistance = MovementStatRules.DodgeDistance(_stats);
            DodgeCooldown = MovementStatRules.DodgeCooldown(_stats);
            ClimbSpeed    = MovementStatRules.ClimbSpeed(_stats);
        }
    }
}
