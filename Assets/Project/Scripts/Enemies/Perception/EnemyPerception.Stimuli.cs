using UnityEngine;
using CGD.Combat;
using CGD.Impacts;
using CGD.Targeting;

namespace CGD.Enemies
{
    // What is pushed at it: noise, hits, impacts, callouts, fallen allies and alerts.
    public partial class EnemyPerception
    {
        public void OnNoise(NoiseEvent noise)
        {
            if (noise.Source.Owner == _self.gameObject || IsTargetDetected || !_owner.IsInReach(noise.Position)) return;

            float distance = Vector3.Distance(noise.Position, _self.position);
            if (!_senses.CanHear(noise.Position, distance, noise.Radius, noise.Source.Owner != null ? noise.Source.Owner.transform : null)) return;

            if (noise.Source.Team == _team)
            {
                // An ally is fighting: worth going to see.
                _meter.RaiseToSuspicious();
                _hunting = true;
            }
            else
            {
                float closeness = 1f - distance / noise.Radius;
                _meter.Raise(_profile.NoiseAwareness * (0.5f + 0.5f * closeness), _profile.HearingCeiling);
            }

            if (_meter.IsSuspicious) Lead(noise.Position + Error(distance, _profile.HearingError));
            UpdateLevel();
        }

        public void OnHit(DamageInfo hit)
        {
            if (!IsHostile(hit.Source) || hit.Source.Owner == null) return;

            Vector3 attacker = hit.Source.Owner.transform.position;
            float   distance = Vector3.Distance(attacker, _self.position);
            FeelFire(attacker + Error(distance, _profile.HitError));
            // Remembered even mid-fight with someone else: whom to shoot back at (see Sample).
            _lastAttacker   = hit.Source.Owner.GetComponentInParent<HealthManager>();
            _lastAttackedAt = _clock;
            if (IsTargetDetected) return;

            _meter.Raise(_profile.HitAwareness, 0.95f);
            _hunting = true;
            if (Target == null && !IsGone(_lastAttacker)) Target = _lastAttacker;
            Lead(attacker + Error(distance, _profile.HitError));
            UpdateLevel();
        }

        // A hostile bullet landing close by: it knows it's being shot at, and roughly from where.
        public void OnImpact(Impact impact)
        {
            if (impact.Kind != ImpactKind.Bullet || !IsHostile(impact.Source) || impact.Source.Owner == null) return;
            if ((impact.Point - _self.position).sqrMagnitude > NearMissRadius * NearMissRadius) return;

            Vector3 shooter  = impact.Source.Owner.transform.position;
            float   distance = Vector3.Distance(shooter, _self.position);
            FeelFire(shooter + Error(distance, _profile.HitError));
            _warnedAt = _clock;
            if (IsTargetDetected) return;

            _meter.Raise(_profile.NoiseAwareness, _profile.HearingCeiling);
            _hunting = true;
            if (_meter.IsSuspicious) Lead(shooter + Error(distance, _profile.HitError));
            UpdateLevel();
        }

        private void FeelFire(Vector3 from)
        {
            _underFireAt = _clock;
            Vector3 direction = from - _self.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.01f) ThreatDirection = direction.normalized;
        }

        public void OnCallout(EnemyCallout callout)
        {
            if (callout.Caller == _owner || IsTargetDetected || _data.Social == SocialStyle.Loner) return;
            if (!_owner.IsInReach(callout.From)) return;
            if (!EnemyRoster.IsKinTeam(_data, _team, callout.Team)) return;

            float distance = Vector3.Distance(callout.From, _self.position);
            bool heard = callout.ThroughWalls ? distance <= callout.Radius : _senses.CanHear(callout.From, distance, callout.Radius, callout.Caller != null ? callout.Caller.transform : null);
            if (!heard) return;

            _meter.RaiseToSuspicious(0.1f);
            _hunting = true;
            float reportedDistance = Vector3.Distance(callout.From, callout.Reported);
            Lead(callout.Reported + Error(reportedDistance, _profile.HearingError));
            UpdateLevel();
        }

        // An ally died; heard only if close — anything further it has to find (see NoticeFallen).
        public void OnAllyFell(FallenAlly fallen)
        {
            if (fallen.Body == _owner || fallen.Team != _team || _bodiesSeen.Contains(fallen.Body)) return;

            float distance = Vector3.Distance(fallen.Position, _self.position);
            if (!_senses.CanHear(fallen.Position, distance, DeathHearingRange, fallen.Body.transform)) return;
            DiscoverBody(fallen);
        }

        // A vague reason to go and look (the director's patrol probes): mildly curious, not
        // hunting, and only when it has nothing else on its mind.
        public bool Nudge(Vector3 position)
        {
            if (IsTargetDetected || _hasLead || Level != AwarenessLevel.Unaware) return false;

            _meter.RaiseToSuspicious(0.05f);
            Lead(position);
            UpdateLevel();
            return true;
        }

        // Told where to look by the game (reinforcements sent toward the player).
        public void Alert(Vector3 position, DamageSource source)
        {
            if (IsTargetDetected) return;

            _meter.RaiseToSuspicious(0.1f);
            _hunting = true;
            Lead(position);
            UpdateLevel();
        }
    }
}
