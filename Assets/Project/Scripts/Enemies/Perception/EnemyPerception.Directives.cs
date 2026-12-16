using System.Collections.Generic;
using UnityEngine;
using CGD.Abilities;
using CGD.Combat;
using CGD.Targeting;

namespace CGD.Enemies
{
    // Whom it was pointed at: its summoner's orders, revealed hostiles and the vendettas for fallen allies.
    public partial class EnemyPerception
    {
        // Its summoner hands it its own target: for `seconds` that is its target, ahead of anyone
        // else short of a hostile right on top of it, and it knows where it is (the summoner keeps
        // it posted), so it engages at once. Then it chooses for itself as usual.
        public void TakeOrders(HealthManager target, float seconds)
        {
            if (IsGone(target) || seconds <= 0f) return;

            _directives.Order(target, _clock + seconds);
            FollowOrders(target);
            UpdateLevel();
        }

        private HealthManager Ordered => _directives.Ordered(_clock, Target, _self.position);

        // --- Revealed hostiles (Primal Roar) ------------------------------------------

        // Told where every hostile around is, in its own territory, for `seconds`: whatever hides
        // them, it senses each as if standing in plain view, and fights the nearest (or whichever
        // it was already on). Returns how many it now knows of.
        public int RevealHostiles(float radius, float seconds)
        {
            List<HealthManager> revealed = _directives.Revealed;
            revealed.Clear();
            if (seconds <= 0f) return 0;

            TargetQuery.Sphere(_self.position, radius, _hostiles, revealed);
            for (int i = revealed.Count - 1; i >= 0; i--)
            {
                HealthManager hostile = revealed[i];
                if (IsGone(hostile) || !_owner.IsWithinHome(hostile.transform.position, 0f) || !WantsToFight(hostile))
                    revealed.RemoveAt(i);
            }
            if (revealed.Count == 0) return 0;

            _directives.Reveal(_clock + seconds);
            HealthManager focus = _directives.RevealedFocus(_clock, Target, _self.position);
            if (focus == null) return 0;

            FollowOrders(focus);
            UpdateLevel();
            return revealed.Count;
        }

        private bool WantsToFight(HealthManager hostile) =>
            _data.Relations == null || _data.Relations.TargetWeight(AttitudeToward(hostile.Team)) > 0f;

        private void FollowOrders(HealthManager target)
        {
            if (target != Target)
            {
                Target = target;
                _sighting.Forget();
            }

            Vector3 position = target.transform.position;
            _sighting.Record(position, target.transform.forward, _clock);
            _lastSensedAt     = _clock;
            LastKnownPosition = position;
            LookPosition      = position;
            TargetHealthShare = StrengthLeft(target);
            _hunting = true;
            _meter.Fill();
        }

        // --- Fallen allies and vendettas ---------------------------------------------

        // An ally of its own it saw or heard fall at most `within` seconds ago, killed by a hostile
        // it hasn't avenged yet.
        public bool HasUnavengedFall(float within, float radius, out HealthManager killer)
        {
            return _directives.HasUnavengedFall(_clock, within, _self.position, radius, out killer);
        }

        // Swears to get the killer of the ally it last saw fall: makes it its target for `seconds`,
        // strongly preferred over anyone else in its senses, and heads for where the ally fell.
        public void Avenge(float seconds)
        {
            if (!_directives.TrySwear(_clock + seconds, out HealthManager killer, out Vector3 fallSpot)) return;

            Target   = killer;
            _hunting = true;
            _meter.RaiseToSuspicious(0.2f);
            Lead(fallSpot);
            UpdateLevel();
        }

        // Whom it is out to get right now (null when nobody).
        public HealthManager Vendetta => _directives.Vendetta(_clock);

        // Calms down completely and forgets its target.
        public void LoseTarget()
        {
            Target   = null;
            _hunting = false;
            _hasLead = false;
            _combatUntil = float.NegativeInfinity;
            _lastSensedAt = float.NegativeInfinity;
            SearchDirection = Vector3.zero;
            _sighting.Forget();
            TargetHealthShare  = 1f;
            IsTargetDistracted = false;
            _meter.Clear();
            Level = AwarenessLevel.Unaware;
            ReportLevel();
        }
    }
}
