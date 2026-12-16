using UnityEngine;
using CGD.Combat;
using CGD.Core;

namespace CGD.Enemies
{
    // Who it is fighting, returning to its post, taking damage, dying and being spawned again.
    public partial class EnemyAI
    {
        // Remembers who it is fighting so it notices when that fight is won.
        private void TrackEngagement()
        {
            if (Perception.IsTargetDetected)
            {
                _engagedTarget = Perception.Target;
            }
            else if (_engagedTarget != null && _engagedTarget.IsDead)
            {
                BeginReturn(victory: true, _engagedTarget.transform.position, _engagedTarget);
                Perception.StayOnEdge(Perception.VictoryEdgeSeconds);
                _engagedTarget = null;
            }
            else if (Perception.Level == AwarenessLevel.Unaware)
            {
                _engagedTarget = null;
            }
        }

        private void BeginReturn(bool victory, Vector3 lookAt, HealthManager body = null)
        {
            ReturnPending   = true;
            ReturnIsVictory = victory;
            ReturnLookAt    = lookAt;
            ReturnBody      = body;
            Alarms.Forget();
        }

        // A heavy hit knocks it off balance: a short stun that also spoils a wind-up.
        private void OnDamaged(float amount)
        {
            Morale.OnDamaged();
            Ground.OnHurt(Time.time);
            if (_health.IsDead || Time.time < _nextStaggerAt) return;
            if (amount < _health.MaxVital * _data.StaggerThreshold) return;

            _nextStaggerAt = Time.time + _data.StaggerCooldown;
            Stagger(_data.StaggerDuration);
        }

        // Knocked off balance (a heavy hit, its shield breaking): a short stun that spoils
        // whatever it was winding up.
        internal void Stagger(float duration)
        {
            if (_health.IsDead) return;

            Melee.Interrupt();
            RangedCombat.CancelBurst();
            Abilities.Cancel();
            Grenades.Cancel();
            _stunnable.ApplyStun(duration);
            Staggered?.Invoke();
        }

        private void OnDeath()
        {
            Intangibility.Reset();
            Dash.Reset();
            Minions.DismissAll();
            Belief.Clear();
            Reflexes.Cancel();
            RangedCombat.CancelBurst();
            Search.Cancel();
            Tactics.ReleaseCover();
            Tactics.EndMeleeTurn();
            AttackTokens.ReleaseAll(this);
            BoldMovePermits.Release(this);
            GameObject killer = _health.LastHitSource.Owner;
            FallenAllies.Add(new FallenAlly(this, transform.position, _health.Team,
                                            killer != null ? killer.GetComponentInParent<HealthManager>() : null));
            _tree?.Abort();
            Interest.Abort(Time.time);
            ReportState(AiState.Dead);
            Motion.StopTurning();
            Routing.Clear();
            Agent.enabled = false;
            enabled = false;
        }

        // Reused from PrefabPool: wake the agent back up at the spawn position and start its
        // tree over. The first spawn is handled by Start.
        public void OnSpawned()
        {
            if (!_started) return;

            Agent.enabled = true;
            Agent.Warp(transform.position);
            Routing.Clear();
            enabled      = true;
            Melee.Reset();
            RangedCombat.Reset();
            Ambush.Disarm();
            Intangibility.Reset();
            Dash.Reset();
            Concealment.Reset();
            Minions.DismissAll();
            Search.Cancel();
            Tactics.Reset();
            Posture.Stand();
            Perception.Reset();
            Readings.Forget();
            Belief.Clear();
            Morale.Reset();
            Tells.Reset();
            Idle.Cancel();
            Foresight.Reset();
            Reflexes.Cancel();
            Voice.Reset();
            Abilities.Reset();
            Post.Remember();
            Home           = null;
            FallenAllies.Remove(this);
            Motion.StopTurning();
            Alarms.Forget();
            Ground.Forget();
            Exploration.Forget();
            Interest.Forget();
            ReturnPending  = false;
            ReturnBody     = null;
            _engagedTarget = null;
            _sinceTreeTick = 0f;
            _nextSlowPublish = 0f;

            _tree?.Reset();
            ReportState(AiState.Patrol);
        }
    }
}
