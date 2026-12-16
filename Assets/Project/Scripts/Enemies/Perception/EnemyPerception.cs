using System.Collections.Generic;
using UnityEngine;
using CGD.Abilities;
using CGD.Combat;
using CGD.Factions;
using CGD.Impacts;
using CGD.Stealth;
using CGD.Targeting;

namespace CGD.Enemies
{
    // What an enemy knows, built only from what it has sensed:
    //   sight    builds awareness over time (faster up close, in the centre of its view, at a
    //            moving or standing target, and once it's already looking); anything in view
    //            very close is noticed at once. Rays go to the chest and head, so low cover
    //            hides a crouching target. Stealth and smoke apply.
    //   hearing  footsteps (sprinting loud, crouching quiet, standing still silent) and
    //            noises (gunfire, swings, explosions); walls muffle them, and a heard position
    //            is only roughly right. Hearing alone never makes it certain.
    //   touch    a hostile close enough to bump into; being hit gives the attacker's rough spot.
    //   memory   where it last saw its target, which way it faced and how it moved (still,
    //            running, strafing, backing away — SightingMemory). When the target slips out
    //            of sight it guesses a little ahead along that path, less far for a strafing or
    //            backpedalling target and not at all for one standing still — the player can
    //            double back to fool it — and slowly calms down if nothing new turns up.
    //   allies   spotting a hostile shouts a callout nearby allies can hear; allies' gunfire
    //            draws them in too.
    //   choice   with several hostiles in its senses it fights the one it senses most strongly,
    //            weighed by its TargetPriorities: sticking with its current target, whoever
    //            just hurt it (even mid-fight with someone else), the weakest, and whoever is
    //            busy fighting someone else.
    // The real position of a target is read only while it is actually sensed.
    //
    // Cost: senses are sampled every PerceptionProfile.SenseInterval (staggered per enemy)
    // with at most a few raycasts per candidate; noises and hits are pushed in as they happen.
    public partial class EnemyPerception : IHostileRevealer
    {
        private const int   MaxCandidates   = 3;
        private const float IdleSampleScale = 2f;     // sample this much less often with nobody around
        private const float DeathHearingRange = 10f;  // an ally going down is heard this far
        private const int   MaxBodyChecks   = 2;      // raycasts per sample spent looking for bodies
        private const float NearMissRadius  = 2.5f;   // a hostile bullet landing this close is felt
        private const float UnderFireMemory = 1.5f;   // seconds "under fire" lasts after the last shot
        private const float AimedAtAngle    = 5f;     // degrees: a target facing it this squarely is aiming at it
        private const float FocusBonus      = 1.5f;   // a union's pull toward the target its kin fight
        private const float VendettaBonus   = 3f;     // pull toward the one that killed an ally it saw fall

        private static PerceptionProfile _fallbackProfile;

        private readonly EnemyAI           _owner;
        private readonly Transform         _self;
        private readonly EnemyData         _data;
        private readonly PerceptionProfile _profile;
        private readonly EnemySenses       _senses;
        private readonly CalloutSender     _callouts;
        private readonly Team              _team;
        private readonly TargetFilter        _hostiles;
        private readonly List<HealthManager> _candidates = new();
        private readonly List<WeighedHostile> _weighed = new();
        private readonly AwarenessMeter      _meter;
        private readonly SightingMemory      _sighting = new();
        private readonly TargetWeights       _weights;
        private readonly float               _retaliationMemory;

        private AwarenessLevel _reportedLevel;
        private bool    _wasCautious;
        private float   _clock;
        private float   _nextSample;
        private float   _lastSample;
        private float   _lastSensedAt = float.NegativeInfinity;
        private bool    _hasLead;
        private bool    _hunting;   // it knows a hostile is about, not just that something seemed off
        private float   _cautiousUntil = float.NegativeInfinity;
        private float   _combatUntil   = float.NegativeInfinity;
        private float   _underFireAt   = float.NegativeInfinity;
        private float   _warnedAt      = float.NegativeInfinity;
        private HealthManager _lastAttacker;
        // Below 1 while it is busy with something else (feeding): it is slower to notice what it
        // sees, hears or smells, though never what touches it.
        private float   _attention = 1f;
        private float   _lastAttackedAt = float.NegativeInfinity;
        private readonly HashSet<EnemyAI> _bodiesSeen = new();

        // Its summoner's orders, a roar's reveals, a fallen ally's killer and its vendetta.
        private readonly HostileDirectives _directives = new();
        // It tells its kin where its target is, as when it first engaged (a callout, by its social style).
        public void ShareSighting()
        {
            if (IsSensing) _callouts.Spotted(Target.transform.position);
        }

        // What a look at one candidate turned up.
        private struct Stimulus
        {
            public bool  Seen;
            public bool  Instant;
            public float Gain;
            public TargetTraits Traits;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _fallbackProfile = null;

        public EnemyPerception(EnemyAI owner, EnemyData data, LayerMask targetMask, LayerMask obstacleMask, Team team)
        {
            _owner        = owner;
            _self         = owner.transform;
            _data         = data;
            _profile      = data.Senses != null ? data.Senses : FallbackProfile;
            _senses       = new EnemySenses(_self, data, _profile, obstacleMask);
            _callouts     = new CalloutSender(owner, data, _profile, team);
            _team         = team;
            _hostiles     = new TargetFilter(TargetAffiliation.Enemies, team, null, targetMask);
            _meter        = new AwarenessMeter(_profile.SuspiciousThreshold);
            _weights           = data.TargetPriorities != null ? data.TargetPriorities.Weights : TargetWeights.Default;
            _retaliationMemory = data.TargetPriorities != null ? data.TargetPriorities.RetaliationMemory : 0f;
            LastKnownPosition = _self.position;
            LookPosition      = _self.position;
            // Spread enemies over the sampling interval so they don't all raycast on one frame.
            _nextSample = Random.value * _profile.SenseInterval;
        }

        public PerceptionProfile Profile => _profile;
        // The senses it actually uses (its original data: rolled affixes don't change them).
        public float SightRange    => _data.SightRange;
        public float SightAngle    => _data.SightAngle;
        public float HearingRadius => _data.HearingRadius;

        // The hostile it is focused on. Known by identity; where it is, only while sensed.
        public HealthManager  Target { get; private set; }
        public AwarenessLevel Level  { get; private set; }
        // Its level changed (from, to): the moment it noticed something, committed to a fight, lost it.
        public event System.Action<AwarenessLevel, AwarenessLevel> LevelChanged;
        // It has been on edge after a fight or a fruitless search, and now relaxes.
        public event System.Action Settled;
        public float          Awareness => _meter.Value;

        // Engaged: certain of a hostile and sensing it right now.
        public bool IsTargetDetected => Level == AwarenessLevel.Engaged;
        // Something is worth looking into: a lead on where something was, or suspicion rising or a search under way.
        public bool IsSuspicious => HasLead || Level == AwarenessLevel.Suspicious || Level == AwarenessLevel.Searching;
        public bool IsSensing        => Target != null && _clock - _lastSensedAt <= SightLossGrace();
        // Seconds since it last actually sensed its target (infinity if never).
        public float TimeSinceSensed => _clock - _lastSensedAt;

        // Where it believes the hostile (or the disturbance) is: what it last sensed, or its guess.
        public Vector3 LastKnownPosition { get; private set; }
        // Where the last thing it noticed came from — what it turns to look at.
        public Vector3 LookPosition      { get; private set; }
        // Which way a lost target seemed to be heading (zero if unknown) — searches lean that way.
        public Vector3 SearchDirection   { get; private set; }
        // Where to aim or measure from: the target itself while sensed, otherwise the belief.
        public Vector3 TargetPosition    => IsSensing ? Target.transform.position : LastKnownPosition;
        // Which way and how fast (flat, m/s) it saw its target moving — zero unless sensed right
        // now. Lets slow projectiles be aimed where the target is going.
        public Vector3 TargetVelocity    => IsSensing ? _sighting.Velocity : Vector3.zero;
        // Which way it last saw its target facing (flat unit vector; zero if never seen) — what
        // the target was watching, so what to stay out of when flanking.
        public Vector3 TargetFacing      => Target != null ? _sighting.Facing : Vector3.zero;
        // How it last saw its target moving relative to that facing.
        public TargetMotion TargetMotion => Target != null ? _sighting.Motion : TargetMotion.Unknown;
        // Its target's health and shield left (0–1) when it last saw it — 1 if never seen.
        public float TargetHealthShare { get; private set; } = 1f;
        // Whether its target was fighting someone else when it last saw it.
        public bool  IsTargetDistracted { get; private set; }

        // A lead (something new to look into) not yet consumed — read without consuming it.
        public bool HasLead => _hasLead;

        // Whether any hostile was within sensing range at the last sample, noticed or not.
        // Only for deciding how often the enemy thinks — never for what it knows.
        public bool SensesHostiles => _candidates.Count > 0;

        // Every hostile within sensing range at the last sample, noticed or not, nearest first.
        // Only for staying out of everyone's sight (Phase Shift) — never for what it knows.
        public IReadOnlyList<HealthManager> HostilesAround => _candidates;
        // How it weighed the nearest of them on its last update (debug views).
        public IReadOnlyList<WeighedHostile> Weighed => _weighed;

        // On edge after a search that found nothing: quicker to notice, slower to settle.
        public bool IsCautious => _clock < _cautiousUntil;

        // Seconds it will still stay in the fight without sight of its target (0 once it starts to calm down).
        public float CombatSecondsLeft => Mathf.Max(0f, _combatUntil - _clock);
        // How long after losing sight of a target it was engaged with it stays in the fight.
        public float CombatMemory => _profile.CombatMemory;

        // Shot at moments ago — hit, a bullet cracking past, or a target it sees aiming at it.
        public bool    IsUnderFire     => _clock - _underFireAt <= UnderFireMemory;
        // The warning signs alone, without being hit: a bullet cracking past or a target it sees
        // aiming at it. What to dodge on so it moves before the shot lands rather than after.
        public bool    IsFireIncoming  => _clock - _warnedAt <= UnderFireMemory;
        // Roughly where the fire came from (where to dodge away from).
        public Vector3 ThreatDirection { get; private set; }

        private static PerceptionProfile FallbackProfile =>
            _fallbackProfile != null ? _fallbackProfile : _fallbackProfile = ScriptableObject.CreateInstance<PerceptionProfile>();

        // A hostile that is no longer there to fight: dead, destroyed, or put back in its pool
        // (a summoned minion whose time ran out leaves alive). Its last known spot means nothing.
        public static bool IsGone(HealthManager hostile) =>
            hostile == null || hostile.IsDead || !hostile.gameObject.activeInHierarchy;

        public void Tick(float deltaTime)
        {
            _clock += deltaTime;
            bool cautious = IsCautious;
            if (_wasCautious && !cautious) Settled?.Invoke();
            _wasCautious = cautious;
            // ReferenceEquals: a destroyed target compares equal to null but is still held.
            if (!ReferenceEquals(Target, null) && IsGone(Target)) LoseTarget();
            if (!ReferenceEquals(_lastAttacker, null) && IsGone(_lastAttacker)) _lastAttacker = null;
            if (_clock < _nextSample) return;

            float elapsed = _clock - _lastSample;
            _lastSample = _clock;
            _nextSample = _clock + NextSampleInterval();
            Sample(elapsed);
        }

        // Nothing in sensing range at the last sample and nothing on its mind: looking again at
        // the full rate would find nothing, and a hostile that walks in is still noticed one
        // slow interval later at most. Anything pushed in (noise, hit, callout) acts at once.
        private float NextSampleInterval() =>
            _candidates.Count == 0 && Level == AwarenessLevel.Unaware && !_hasLead
                ? _profile.SenseInterval * IdleSampleScale
                : _profile.SenseInterval;

        // True once per new lead (something seen, heard or felt worth a look) since the last call.
        public bool ConsumeLead()
        {
            bool had = _hasLead;
            _hasLead = false;
            return had;
        }

        // A search turned up nothing: it forgets the target but stays on edge for a while.
        public void GiveUp()
        {
            LoseTarget();
            _cautiousUntil = _clock + _owner.Doctrine.Aftermath.GiveUpCaution(_profile.CautionDuration);
        }

        // Stays on edge for a while longer (a fight it won leaves the enemy tense, not carefree).
        public void StayOnEdge(float seconds)
        {
            if (seconds > 0f) _cautiousUntil = Mathf.Max(_cautiousUntil, _clock + seconds);
        }

        // How long it stays on edge after a fight it won, by its faction's temperament.
        public float VictoryEdgeSeconds => _owner.Doctrine.Aftermath.VictoryCaution(_profile.CautionDuration);

        // Back to how it was spawned: calm, knowing nothing (respawn, pooling).
        public void Reset()
        {
            LoseTarget();
            _cautiousUntil = float.NegativeInfinity;
            _wasCautious   = false;
            _attention     = 1f;
            _bodiesSeen.Clear();
            _candidates.Clear();
            _weighed.Clear();
            _lastAttacker   = null;
            _lastAttackedAt = float.NegativeInfinity;
            _directives.Clear();
        }

    }
}
