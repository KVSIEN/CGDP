using UnityEngine;
using CGD.Abilities;

namespace CGD.Artifacts
{
    // Tap: casts an ability — a tome's spell, a relic's invocation — through the player's
    // AbilityCaster, so it is cast exactly as from an ability slot: the ability's own settings decide
    // how it recharges (cooldown, charges, Surge from combat actions), what it costs and how long it
    // takes. The cooldown is the ability's, shared with any slot or other tome holding the same one;
    // the artifact's potency scales its power.
    [CreateAssetMenu(fileName = "CastOffhand", menuName = "CGD/Artifacts/Cast Ability")]
    public class CastOffhandBehavior : OffhandBehavior
    {
        [SerializeField] private Ability _ability;

        public Ability Ability => _ability;

        public override OffhandUse CreateUse() => new CastUse(_ability);

        private sealed class CastUse : OffhandUse
        {
            private readonly Ability _ability;
            // Found on the first tick: the use is made with the item, before it meets a player.
            private AbilityCaster _caster;
            private AbilityState  _state;

            public CastUse(Ability ability) => _ability = ability;

            public override OffhandUseMode Mode => OffhandUseMode.Tap;
            public override float Ratio   => _state != null ? _state.ReadyRatio : 0f;
            public override int   Charges => _state != null && _ability.MaxCharges > 1 ? _state.Charges : -1;

            public override void Tick(OffhandContext ctx) => Bind(ctx);

            public override bool Begin(OffhandContext ctx)
            {
                Bind(ctx);
                _caster?.TryBegin(_ability, this, ctx.Potency);
                return false; // a tap has nothing to hold
            }

            // A cast in progress is lost when the player can no longer act, or the tome is put away.
            public override void End(OffhandContext ctx) => _caster?.Cancel(this);

            private void Bind(OffhandContext ctx)
            {
                if (_caster != null || _ability == null || ctx.Abilities == null) return;

                _caster = ctx.Abilities.Caster;
                _state  = _caster.StateOf(_ability);
            }
        }
    }
}
