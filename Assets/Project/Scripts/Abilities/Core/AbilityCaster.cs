using System;
using System.Collections.Generic;
using CGD.Meters;

namespace CGD.Abilities
{
    // The player's one way of casting an ability, whatever it was triggered from (an ability slot,
    // a held tome): it keeps each ability's state, runs the one cast that may be in progress, and
    // does what a use is — check, pay, execute, spend a charge. Callers decide *when* (input,
    // buffering, who is holding what); this decides whether it goes off and what it does.
    //
    // Cooldowns are per ability, not per source: an ability in two slots, or in a slot and a tome,
    // shares one set of charges, one recharge and one Surge gauge (StateOf).
    // Plain C#: PlayerAbilities owns it and ticks it.
    public sealed class AbilityCaster
    {
        private readonly AbilityContext _context;
        private readonly MeterSet _meters;
        private readonly Func<bool> _canAct;
        private readonly Dictionary<Ability, AbilityState> _byAbility = new();
        // The same states, to tick without a dictionary walk.
        private readonly List<AbilityState> _states = new();

        private Ability _casting;
        private object  _castSource;
        private float   _castPotency;
        private float   _castTimer;
        // The running cast's full length, with the caster's CastTime stat applied when it began.
        private float   _castTotal;

        // An activation began: its cast starts, or it fires at once if instant.
        public event Action<Ability> Started;
        // An ability went off.
        public event Action<Ability> Used;

        // `canAct`: whether the player can start or keep casting right now (not stunned, mantling,
        // rolling or jammed). `meters` may be null for a caster whose abilities cost nothing.
        public AbilityCaster(AbilityContext context, MeterSet meters, Func<bool> canAct)
        {
            _context = context;
            _meters  = meters;
            _canAct  = canAct;
        }

        // What abilities execute with; a held tome's casts go through the same one.
        public AbilityContext Context => _context;
        public bool    IsCasting  => _casting != null;
        public Ability Casting    => _casting;
        // Whoever began the running cast, so it is only cancelled by them (see Cancel).
        public object  CastSource => _castSource;

        // 0..1 progress of the running cast (0 when not casting).
        public float CastProgress
        {
            get
            {
                if (!IsCasting) return 0f;
                return _castTotal > 0f ? 1f - _castTimer / _castTotal : 1f;
            }
        }

        // The ability's charges, recharge and Surge gauge, shared by everything that casts it;
        // null for no ability. Created on first ask, full.
        public AbilityState StateOf(Ability ability)
        {
            if (ability == null) return null;
            if (_byAbility.TryGetValue(ability, out AbilityState state)) return state;

            state = new AbilityState(ability);
            _byAbility.Add(ability, state);
            _states.Add(state);
            return state;
        }

        // False while the ability's resource or Surge cost can't be paid.
        public bool CanAfford(Ability ability)
        {
            AbilityState state = StateOf(ability);
            return state != null && state.CanAfford(_meters);
        }

        // Whether pressing it now would start a cast: nothing else casting, the player able to act,
        // a charge to spend, the cost payable and the ability itself willing.
        public bool CanStart(Ability ability)
        {
            if (ability == null || IsCasting || !_canAct()) return false;

            AbilityState state = StateOf(ability);
            return state.HasCharge && state.CanAfford(_meters) && ability.CanExecute(_context);
        }

        // Starts the ability: instant ones go off now, the rest after their cast time. `source` is
        // whoever asked, to cancel only their own cast later. `potency` scales a cast's power (a
        // tome's rolled quality; 1 = as authored). False, and nothing spent, when it can't start.
        public bool TryBegin(Ability ability, object source, float potency = 1f)
        {
            if (!CanStart(ability)) return false;

            Started?.Invoke(ability);

            float castTime = AbilityState.CastTimeOf(ability, _context.Stats);
            if (castTime <= 0f)
            {
                Fire(ability, potency);
                return true;
            }

            _casting     = ability;
            _castSource  = source;
            _castPotency = potency;
            _castTimer   = _castTotal = castTime;
            return true;
        }

        // Recharges every ability and advances the running cast, which goes off once its time is
        // up if it can still be paid for and used, and is lost when the player can't act.
        public void Tick(float deltaTime, float now)
        {
            foreach (AbilityState state in _states)
                state.Tick(deltaTime, now, AbilityState.CooldownOf(state.Ability, _context.Stats));

            if (!IsCasting) return;

            if (!_canAct())
            {
                EndCast();
                return;
            }

            _castTimer -= deltaTime;
            if (_castTimer > 0f) return;

            Ability ability = _casting;
            float potency   = _castPotency;
            EndCast();
            if (CanAfford(ability) && ability.CanExecute(_context)) Fire(ability, potency);
        }

        // Each combat action fills every Surge ability's gauge by its own rate; a full gauge
        // becomes a charge for abilities charged by Surge.
        public void OnCombatAction(float now)
        {
            foreach (AbilityState state in _states)
                state.OnCombatAction(now);
        }

        // Drops the running cast, whoever began it (the player was revived, the controls went off).
        public void Cancel() => EndCast();

        // Drops the running cast if `source` began it, so a tome being put away never cuts off a
        // slot's cast.
        public void Cancel(object source)
        {
            if (IsCasting && ReferenceEquals(_castSource, source)) EndCast();
        }

        // Back to full: every charge refilled, every gauge emptied, nothing casting.
        public void Reset()
        {
            EndCast();
            foreach (AbilityState state in _states)
                state.Reset();
        }

        private void EndCast()
        {
            _casting    = null;
            _castSource = null;
        }

        private void Fire(Ability ability, float potency)
        {
            AbilityState state = StateOf(ability);
            if (!state.TryPay(_meters, out float surgeSpent)) return;

            state.Prepare(_context, surgeSpent);
            _context.Power *= potency;
            ability.Execute(_context);
            Used?.Invoke(ability);
            state.Spend(AbilityState.CooldownOf(ability, _context.Stats));
        }
    }
}
