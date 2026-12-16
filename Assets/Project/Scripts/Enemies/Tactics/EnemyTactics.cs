using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using CGD.Combat;

namespace CGD.Enemies
{
    // An enemy's use of the space around it, from the cover it knows (CoverKnowledge) and
    // where it believes its threat is (never the threat's real position unless it sees it):
    //   cover      a known spot whose obstacle stands between it and the threat — near where
    //              it wants to fight from, out of sight, or further in (CoverUse) — not taken
    //              by an ally, checked with a ray from the threat before it commits
    //   flank      a spot off to the threat's side — away from where it was last seen facing —
    //              reached by the route the threat is least likely to see (fewest path
    //              corners in its view)
    //   hiding     known cover near a position where someone could be hiding from it — what
    //              a search should check
    //   unseen     known full-height cover nobody around can see right now, for vanishing
    //              to (Phase Shift)
    //   fallback   a planned withdrawal (FallbackPlanner): screened cover far from every hostile
    //              it knows of, by a route that doesn't pass them
    // Asked by the behavior tree nodes (Take Cover, Flank, Chase Target, the search).
    internal sealed partial class EnemyTactics
    {
        private const float CoverSearchRadius = 14f;
        private const float MinThreatDistance = 4f;
        private const float FacingDot         = 0.35f;
        private const float InCoverDistance   = 1.2f;
        // Moving faster than this, it is going somewhere, not crouched at its cover.
        private const float CrouchMoveSpeed   = 0.5f;
        private const float AbandonDistance   = 4f;
        private const int   VerifiedCandidates = 3;
        private const float FlankDetourLimit   = 3f;
        private const float AdvanceMinGain     = 3f;
        private const float WatchedSidePenalty = 1.5f;
        private const float OtherThreatPenalty    = 0.6f;   // per other seen hostile with a line on a cover spot
        private const float MaxOtherThreatPenalty = 1.5f;
        private const float OtherThreatApart      = 3f;     // closer than this to the main threat, cover from one is cover from both
        // Phase Shift: reappear at least this far away, checking at most this many spots.
        private const float UnseenMinJump = 5f;
        private const int   UnseenChecks  = 12;

        private static readonly float[] FlankAngles = { 70f, 100f };

        // Melee turns: strikes before it steps back to let a waiting ally in, and how long it waits.
        private const int   StrikesPerTurn = 2;
        private const float TurnRest       = 0.8f;
        private const float CircleStep     = 35f;    // degrees round the target per new circling point
        private const float CircleRepath   = 0.4f;
        private static readonly Vector2 CircleFlipEvery = new(2.5f, 5f);

        private readonly EnemyAI        _ai;
        private readonly LayerMask      _obstacleMask;
        private readonly CoverKnowledge _knowledge;
        private readonly List<int>      _nearby = new();
        private readonly (int index, float score)[] _best = new (int, float)[VerifiedCandidates];
        private readonly NavMeshPath    _path = new();
        private readonly FallbackPlanner _fallback;
        private readonly List<(int index, float score)> _unseen = new();

        private int   _claimed = -1;
        // The cover it holds is for hiding (CoverUse.Hide), not for fighting from.
        private bool  _hiding;
        // The squad's anchor (a siege tank) for the cover choice in progress; none when AnchorRadius is 0.
        private Vector3 _anchorAt;
        private float   _anchorRadius;
        private bool  _hasMeleeTurn;
        private int   _strikes;
        private float _turnRestUntil;
        private int   _circleDirection = 1;
        private float _nextCircleFlip;
        private float _nextCirclePath;

        public EnemyTactics(EnemyAI ai, LayerMask obstacleMask)
        {
            _ai           = ai;
            _obstacleMask = obstacleMask;
            _knowledge    = new CoverKnowledge(ai, obstacleMask);
            _fallback     = new FallbackPlanner(ai, _knowledge, obstacleMask);
        }

        // Its latest cover, flank and vanish searches, for the spectator's overlays.
        public TacticsLog Log { get; } = new();

        public bool HasCover => _claimed >= 0 && _knowledge.Map != null;
        public Vector3 CoverPosition => HasCover ? _knowledge.Map[_claimed].Position : _ai.transform.position;
        // The claimed spot's index in the CoverMap, −1 for none.
        public int ClaimedCover => HasCover ? _claimed : -1;

        // Whether it should be crouched now: it can crouch, it is settled at the low cover it
        // claimed, and it isn't shooting — between bursts, or the whole time it is there to hide.
        // It stands to fire (a burst starting stands it up) and to move off.
        public bool ShouldCrouch
        {
            get
            {
                if (!_ai.Data.CanCrouch || !HasCover || _ai.Health.IsDead) return false;
                CoverPoint cover = _knowledge.Map[_claimed];
                if (cover.IsHigh || (cover.Position - _ai.transform.position).sqrMagnitude > InCoverDistance * InCoverDistance) return false;
                if (_ai.Agent.velocity.sqrMagnitude > CrouchMoveSpeed * CrouchMoveSpeed) return false;
                return !_ai.RangedCombat.IsBursting && (_hiding || !_ai.RangedCombat.CanFire);
            }
        }

        public bool KnowsCover(int index) => _knowledge.Knows(index);

        public void Tick(float time)
        {
            _knowledge.Tick(time);

            // Walked away from its spot (chasing, fleeing): let an ally have it.
            if (HasCover && (CoverPosition - _ai.transform.position).sqrMagnitude > AbandonDistance * AbandonDistance &&
                (_ai.Agent.destination - CoverPosition).sqrMagnitude > 1f)
                ReleaseCover();
        }

        public void Reset()
        {
            ReleaseCover();
            EndMeleeTurn();
            _knowledge.Forget();
            _fallback.Clear();
            Log.Clear();
        }

        public void ReleaseCover()
        {
            if (_claimed >= 0 && _knowledge.Map != null) _knowledge.Map.Release(_claimed, _ai);
            _claimed = -1;
        }

        // --- Melee turns ------------------------------------------------------------

        // Whether it may step in and strike: only a few enemies (EnemyData.MaxMeleeAttackers,
        // scaled by the director's pacing) are in melee with one target at a time, and it gives
        // way after a couple of strikes.
        public bool HasMeleeTurn => _hasMeleeTurn;

        public bool TryTakeMeleeTurn(HealthManager target)
        {
            if (_hasMeleeTurn) return true;
            if (Time.time < _turnRestUntil) return false;

            _hasMeleeTurn = AttackTokens.TryAcquire(AttackTokenKind.Melee, target, _ai,
                EnemyPacing.Current.ScaleAttackers(_ai.Data.MaxMeleeAttackers));
            return _hasMeleeTurn;
        }

        public void OnStrike()
        {
            if (!_hasMeleeTurn || ++_strikes < StrikesPerTurn) return;
            EndMeleeTurn();
            _turnRestUntil = Time.time + TurnRest;
        }

        public void EndMeleeTurn()
        {
            if (_hasMeleeTurn) AttackTokens.Release(AttackTokenKind.Melee, _ai);
            _hasMeleeTurn = false;
            _strikes      = 0;
        }

        // Waiting its turn: circles the target at a distance, now and then changing direction.
        public void CircleTarget(Vector3 target, float radius)
        {
            float time = Time.time;
            if (time >= _nextCircleFlip)
            {
                _nextCircleFlip  = time + Random.Range(CircleFlipEvery.x, CircleFlipEvery.y);
                _circleDirection = Random.value < 0.5f ? -1 : 1;
            }
            if (time < _nextCirclePath) return;
            _nextCirclePath = time + CircleRepath;

            Vector3 away = _ai.transform.position - target;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -_ai.transform.forward;

            Vector3 point = target + Quaternion.Euler(0f, CircleStep * _circleDirection, 0f) * away.normalized * radius;
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            {
                _ai.Agent.isStopped = false;
                _ai.Routing.SetDestination(hit.position);
            }
            else
            {
                _circleDirection = -_circleDirection;
            }
        }

    }
}
