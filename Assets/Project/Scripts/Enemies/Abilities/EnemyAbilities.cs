using System.Collections.Generic;
using UnityEngine;
using CGD.Abilities;
using CGD.Combat;
using CGD.Stats;
using CGD.Stealth;

namespace CGD.Enemies
{
    // Lets an enemy cast the project's Ability assets (projectiles, shockwaves, timeline
    // attacks, buffs, heals) the way the player does: an AbilityContext with its body, its
    // health, its damage source and an aim point at its eyes that turns toward whatever it
    // aims at. Abilities that need a player-only part (dash, reflect, stealth) can't run;
    // Phase Shift (finds hidden cover and calls up minions), Rift (lands on the aim point), Echo
    // (turns intangible), Thruster Dash, Smoke Screen and Venom Bite (dash on their own) and Primal Roar's reveal of hostiles
    // only run on enemies.
    // Each ability keeps its own cooldown per enemy; meter costs and charges don't apply.
    internal sealed class EnemyAbilities
    {

        private readonly EnemyAI _ai;
        private readonly Transform _aim;
        private readonly AbilityContext _context;
        private readonly StatusEffectController _status;
        private readonly Dictionary<Ability, float> _readyAt = new();
        private readonly Dictionary<Ability, float> _effectEndsAt = new();
        // Every ability its tree has asked about so far, in the order it first did (for the
        // spectator's inspector: cooldowns of abilities it hasn't cast yet show as ready).
        private readonly List<Ability> _known = new();

        private Ability _casting;
        private float   _castEndsAt;
        private Vector3 _castAimAt;

        public EnemyAbilities(EnemyAI ai, DamageSource source, Stealthable stealth, IMinionSummoner summoner)
        {
            _ai = ai;
            _aim = new GameObject("AbilityAim").transform;
            _aim.SetParent(ai.transform, false);
            _aim.localPosition = Vector3.up * EnemyEyes.Height;

            ai.TryGetComponent(out CharacterStats stats);
            ai.TryGetComponent(out TimelineAbilityRunner timeline);
            ai.TryGetComponent(out _status);
            _context = new AbilityContext
            {
                CasterTransform = ai.transform,
                CasterRigidbody = ai.GetComponent<Rigidbody>(),
                CasterCollider  = ai.GetComponent<Collider>(),
                AimTransform    = _aim,
                Health          = ai.Health,
                Source          = source,
                Stats           = stats,
                Timeline        = timeline,
                Relocator       = new EnemyPhaseShift(ai),
                Stealth         = stealth,
                Ambush          = ai.Ambush,
                Summoner        = summoner,
                Scout           = ai.Perception,
                Phasing         = ai.Intangibility,
                Dasher          = ai.Dash,
                Teleporter      = new EnemyTeleport(ai),
            };
            // An enemy always aims somewhere, so abilities that land on the aim point (Rift) are
            // usable from the start. Each cast re-aims it at its target as it goes off (AimAt);
            // without this they stayed unready until some other ability had been cast once.
            AimAt(_aim.position + ai.transform.forward * 5f);
        }

        public bool IsCasting => _casting != null;
        // A Jam status effect is on: nothing can be cast.
        public bool IsJammed => _status != null && _status.Any<JamEffect>();
        public Ability Casting => _casting;
        // Where abilities go off from and point: turned to the target just before each one does.
        public Transform Aim => _aim;
        public IReadOnlyList<Ability> Known => _known;

        public bool IsReady(Ability ability)
        {
            if (ability == null) return false;
            Remember(ability);
            if (IsCasting || IsJammed || _ai.RangedCombat.LocksAbilities || Time.time < ReadyAt(ability)) return false;

            if (ability.ChecksAim && _ai.Perception.Target != null) AimAt(_ai.Perception.TargetPosition + Vector3.up);
            return ability.CanExecute(_context);
        }

        public float CooldownLeft(Ability ability) => Mathf.Max(0f, ReadyAt(ability) - Time.time);

        // Seconds left of what its last cast left on it (a buff); 0 when nothing lasts.
        public float EffectLeft(Ability ability) =>
            _effectEndsAt.TryGetValue(ability, out float endsAt) ? Mathf.Max(0f, endsAt - Time.time) : 0f;

        // Starts the cast (its CastTime is a wind-up spent facing the aim point). False if not ready.
        public bool TryBegin(Ability ability, Vector3 aimAt)
        {
            if (!IsReady(ability)) return false;

            _casting    = ability;
            _castAimAt  = aimAt;
            _castEndsAt = Time.time + ability.CastTime;
            return true;
        }

        // Advances a cast; true once it has gone off (or was cancelled).
        public bool TickCast(Vector3 aimAt, float deltaTime)
        {
            if (_casting == null) return true;

            // Jammed mid-cast: it fizzles, and the ability is not spent.
            if (IsJammed)
            {
                _casting = null;
                return true;
            }

            _castAimAt = aimAt;
            _ai.Motion.FaceTowards(aimAt, deltaTime);
            if (Time.time < _castEndsAt) return false;

            AimAt(_castAimAt);
            Ability ability = _casting;
            _casting = null;
            // Spent before it goes off: should it fail half way, it must not be free to go off again next tick.
            _readyAt[ability] = Time.time + ability.Cooldown;
            if (ability.EffectDuration > 0f) _effectEndsAt[ability] = Time.time + ability.EffectDuration;
            ability.Execute(_context);
            if (ability.GivesAway) _ai.Reveal();
            _ai.NotifyAbilityUsed(ability);
            return true;
        }

        public void Cancel() => _casting = null;

        // Starting over (a respawn, a reused pooled enemy, a test scenario restarting): buffs
        // ended with it (CharacterStats clears them on revive) and every ability is ready again,
        // like the rest of its kit. The abilities stay known, so the inspector keeps listing them.
        public void Reset()
        {
            _casting = null;
            _effectEndsAt.Clear();
            foreach (Ability ability in _known) _readyAt[ability] = 0f;
        }

        private void AimAt(Vector3 point)
        {
            _context.HasAimPoint = true;
            _context.AimPoint    = point;
            Vector3 direction = point - _aim.position;
            if (direction.sqrMagnitude > 0.0001f) _aim.rotation = Quaternion.LookRotation(direction);
        }

        // Its tree names the abilities up front, so the inspector lists them (as ready) before the
        // first time one is asked about.
        public void Register(Ability ability) => Remember(ability);

        private void Remember(Ability ability)
        {
            if (ability == null || _readyAt.ContainsKey(ability)) return;
            _readyAt[ability] = 0f;
            _known.Add(ability);
        }

        private float ReadyAt(Ability ability) => _readyAt.TryGetValue(ability, out float at) ? at : 0f;
    }
}
