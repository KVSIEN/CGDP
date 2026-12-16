using System.Collections.Generic;
using UnityEngine;
using CGD.Abilities;
using CGD.Combat;
using CGD.Factions;
using CGD.Stealth;
using CGD.Targeting;

namespace CGD.Enemies
{
    // What it samples for itself: who is sensed, how much it notices and how awareness rises and falls.
    public partial class EnemyPerception
    {
        private void Sample(float elapsed)
        {
            HealthManager best = null;
            Stimulus bestStimulus = default;
            float bestScore = 0f;

            float searchRange = Mathf.Max(_data.SightRange, _data.HearingRadius * 2f, _profile.ScentRange);
            TargetQuery.Sphere(_self.position, searchRange, _hostiles, _candidates);
            TargetQuery.SortByDistance(_candidates, _self.position);
            _weighed.Clear();

            bool calm = Level is AwarenessLevel.Unaware or AwarenessLevel.Suspicious;
            for (int i = 0; i < _candidates.Count && i < MaxCandidates; i++)
            {
                HealthManager candidate = _candidates[i];
                if (calm && KeepsTruce(candidate)) continue;

                Stimulus stimulus = Sense(candidate);
                stimulus.Traits = TraitsOf(candidate);

                float weight = _weights.Weigh(stimulus.Traits) * AttitudeWeight(candidate, stimulus);
                float score  = stimulus.Instant ? float.MaxValue : stimulus.Gain * (stimulus.Seen ? 2f : 1f) * weight;
                // A union closes on the target its kin are already fighting.
                if (!stimulus.Instant && _data.Social == SocialStyle.Network && EnemyRoster.IsFocusedByKin(_owner, candidate)) score *= FocusBonus;
                if (!stimulus.Instant && candidate == Vendetta) score *= VendettaBonus;
                _weighed.Add(new WeighedHostile(candidate, weight, stimulus.Seen, stimulus.Instant || stimulus.Gain > 0f));
                if (score <= bestScore) continue;

                best = candidate;
                bestStimulus = stimulus;
                bestScore = score;
            }

            NoticeFallen();

            HealthManager ordered = Ordered;
            bool touchedByAnother = best != null && best != ordered && bestStimulus.Instant;
            if (ordered != null && !touchedByAnother)
            {
                FollowOrders(ordered);
                UpdateLevel();
                return;
            }

            // Calms down only once there's nothing at all — not while a target is just behind a pillar.
            if (best == null)            { if (!IsSensing && CombatSecondsLeft <= 0f) _meter.Decay(_profile.DecayRate * elapsed); }
            else if (bestStimulus.Seen)  Observe(best, bestStimulus, elapsed);
            else                         HearFootsteps(best, bestStimulus, elapsed);

            UpdateLevel();
        }

        internal void SetAttention(float attention) => _attention = Mathf.Clamp01(attention);

        // A calm enemy leaves rival factions be (FactionRelations › Truce While Calm) — unless
        // one has crossed into its territory.
        private bool KeepsTruce(HealthManager candidate) =>
            _data.Relations != null && _data.Relations.KeepsTruce(_team, candidate.Team) && !IsTrespasser(candidate);

        // A rival standing in this enemy's territory that belongs to another one (TerritoryDoctrine ›
        // Repels Intruders). Enemies sharing a territory — a Breach room's two factions — never are.
        private bool IsTrespasser(HealthManager candidate)
        {
            if (_owner.Home == null || !_owner.Doctrine.Territory.RepelsIntruders) return false;

            EnemyAI rival = HostileFocus.BrainOf(candidate);
            if (rival == null || rival.Home == null || rival.Home == _owner.Home) return false;
            return _owner.Home.Contains(candidate.transform.position);
        }

        public FactionAttitude AttitudeToward(Team other) =>
            _data.Relations != null ? _data.Relations.AttitudeOf(_team, other) : FactionAttitude.Fight;

        // How much its faction's attitude makes it want this hostile. One it avoids or flees
        // counts for nothing unless it is touching it or has just hurt it: then it fights back.
        private float AttitudeWeight(HealthManager candidate, in Stimulus stimulus)
        {
            if (_data.Relations == null) return 1f;

            float weight = _data.Relations.TargetWeight(AttitudeToward(candidate.Team));
            if (weight > 0f) return weight;
            return stimulus.Instant || stimulus.Traits.HurtItRecently ? 1f : 0f;
        }

        private Stimulus Sense(HealthManager candidate)
        {
            float distance = Vector3.Distance(candidate.transform.position, _self.position);
            // Bumping into it gives it away, unless it is hidden from this observer (in a bush it is not inside).
            bool hiddenFromHere = Stealthable.TryGet(candidate, out Stealthable stealth) && !stealth.IsExposedTo(_self.position);
            if (distance <= _profile.TouchRadius && !hiddenFromHere) return new Stimulus { Seen = true, Instant = true };

            if (_senses.CanSee(candidate, out float sightGain, out bool instant))
                return new Stimulus { Seen = true, Instant = instant, Gain = sightGain * _attention };

            // Unseen, it can still be heard, or smelled if it is bleeding: whichever is stronger.
            float gain = Mathf.Max(_senses.FootstepGain(candidate, distance), _senses.ScentGain(candidate, distance));
            return new Stimulus { Gain = gain * _attention };
        }

        private TargetTraits TraitsOf(HealthManager candidate) => new(
            isCurrent:      candidate == Target,
            hurtItRecently: candidate == _lastAttacker && _clock - _lastAttackedAt <= _retaliationMemory,
            isDistracted:   HostileFocus.IsFightingSomeoneElse(candidate, _owner.Health),
            healthShare:    StrengthLeft(candidate));

        private static float StrengthLeft(HealthManager candidate)
        {
            float full = candidate.MaxHealth + candidate.MaxShield + candidate.MaxPlating;
            return full > 0f ? Mathf.Clamp01((candidate.Health + candidate.Shield + candidate.Plating) / full) : 1f;
        }

        private void Observe(HealthManager target, Stimulus stimulus, float elapsed)
        {
            Vector3 position = target.transform.position;
            if (target != Target)
            {
                Target = target;
                _sighting.Forget();
            }

            _sighting.Record(position, target.transform.forward, _clock);
            _lastSensedAt      = _clock;
            _callouts.Sighted(position, _clock);
            TargetHealthShare  = stimulus.Traits.HealthShare;
            IsTargetDistracted = stimulus.Traits.IsDistracted;

            // Seeing it face this way squarely reads as being aimed at.
            Vector3 toSelf = _self.position - position;
            toSelf.y = 0f;
            if (toSelf.sqrMagnitude > 0.01f && Vector3.Angle(_sighting.Facing, toSelf) <= AimedAtAngle && _meter.IsSuspicious)
            {
                FeelFire(position);
                _warnedAt = _clock;
            }
            LastKnownPosition = position;
            LookPosition      = position;

            if (stimulus.Instant) _meter.Fill();
            else _meter.Raise(stimulus.Gain * elapsed * SightBonus());

            // A glimpse it isn't sure of yet: it wants a closer look.
            if (!_meter.IsFull && _meter.IsSuspicious) _hasLead = true;
        }

        // The grace is for a target flicking behind a pillar. One that has cloaked vanished on
        // purpose: past the gap between two looks it is lost, or the grace would keep tracking
        // its real position as it slips away.
        private float SightLossGrace() =>
            Stealthable.TryGet(Target, out Stealthable stealth) && stealth.IsCloaked
                ? Mathf.Min(_profile.SightLossGrace, _profile.SenseInterval * 1.5f)
                : _profile.SightLossGrace;

        private float SightBonus()
        {
            float bonus = _meter.IsSuspicious ? _profile.SearchingSightBonus : 1f;
            return IsCautious ? bonus * _profile.CautionSightBonus : bonus;
        }

        // Bodies of allies it hasn't found yet, in view with a clear line: something is badly wrong.
        private void NoticeFallen()
        {
            IReadOnlyList<FallenAlly> bodies = FallenAllies.All;
            if (bodies.Count == 0) return;

            Vector3 eye       = _senses.Eye;
            float   halfAngle = _data.SightAngle * 0.5f;
            int     checks    = 0;

            for (int i = 0; i < bodies.Count && checks < MaxBodyChecks; i++)
            {
                FallenAlly fallen = bodies[i];
                if (fallen.Body == null || fallen.Body == _owner || fallen.Team != _team || _bodiesSeen.Contains(fallen.Body)) continue;

                Vector3 body = fallen.Position + Vector3.up * 0.3f;
                Vector3 toBody = body - eye;
                if (toBody.sqrMagnitude > _data.SightRange * _data.SightRange) continue;
                if (Vector3.Angle(_self.forward, toBody) > halfAngle) continue;

                checks++;
                if (_senses.IsClear(eye, body, fallen.Body.transform)) DiscoverBody(fallen);
            }
        }

        private void DiscoverBody(FallenAlly fallen)
        {
            _bodiesSeen.Add(fallen.Body);
            _owner.Ground.OnAllyFell(fallen.Position, Time.time);
            if (!IsGone(fallen.Killer) && fallen.Killer.Team != _team)
            {
                _directives.SawFall(fallen.Killer, fallen.Position, _clock);
            }
            _owner.Morale.OnAllyDown(fallen.Body);
            if (_owner.Doctrine.Escalation.ReportsFallenKin) _callouts.ReportBody(fallen.Position);
            if (IsTargetDetected) return;

            _meter.RaiseToSuspicious(0.15f);
            _hunting = true;
            Lead(fallen.Position);
            UpdateLevel();
        }

        private void HearFootsteps(HealthManager target, Stimulus stimulus, float elapsed)
        {
            // Someone is there; who and where exactly it can't tell yet.
            if (Target == null) Target = target;
            _meter.Raise(stimulus.Gain * elapsed, _profile.HearingCeiling);

            if (!_meter.IsSuspicious) return;
            float distance = Vector3.Distance(target.transform.position, _self.position);
            Lead(target.transform.position + Error(distance, _profile.HearingError));
        }

        private void UpdateLevel()
        {
            AwarenessLevel previous = Level;

            if (_meter.IsFull && IsSensing)  Level = AwarenessLevel.Engaged;
            else if (!_meter.IsSuspicious)   Level = AwarenessLevel.Unaware;
            else                             Level = _hunting ? AwarenessLevel.Searching : AwarenessLevel.Suspicious;

            if (Level == AwarenessLevel.Engaged)
            {
                _hunting = true;
                if (Stealthable.TryGet(Target, out Stealthable stealth)) stealth.NotifySpotted();
                if (previous != AwarenessLevel.Engaged) _callouts.Spotted(Target.transform.position);
            }
            else if (previous == AwarenessLevel.Engaged)
            {
                OnTargetLost();
            }

            if (Level == AwarenessLevel.Unaware && _meter.Value <= 0f && Target != null) LoseTarget();
            ReportLevel();
        }

        // Tells listeners once per change, however the level got there.
        private void ReportLevel()
        {
            if (Level == _reportedLevel) return;

            AwarenessLevel from = _reportedLevel;
            _reportedLevel = Level;
            LevelChanged?.Invoke(from, Level);
        }

        // Out of sight: guess where it went from how it was moving, and go looking.
        private void OnTargetLost()
        {
            LastKnownPosition = _sighting.Predict(_profile.Prediction.EvaluateClamped(),
                                                  _profile.StrafePrediction, _profile.BackpedalPrediction);
            SearchDirection   = _sighting.Heading;
            LookPosition      = _sighting.Position;
            _hasLead          = true;
            _combatUntil      = _clock + _profile.CombatMemory;
        }

        // Losing its nerve: tells its kin where the trouble is.
        public void CallForHelp() => _callouts.CallForHelp(TargetPosition);

        private void Lead(Vector3 position)
        {
            LastKnownPosition = position;
            LookPosition      = position;
            _hasLead          = true;
            _owner.Belief?.Hint(position);
        }

        private bool IsHostile(DamageSource source) => source.Team != Team.None && source.Team != _team;

        // A heard or guessed position is off by up to this share of the distance to it.
        private static Vector3 Error(float distance, float share)
        {
            Vector2 offset = Random.insideUnitCircle * (distance * share);
            return new Vector3(offset.x, 0f, offset.y);
        }
    }
}
