using UnityEngine;
using CGD.Abilities;
using CGD.BehaviorTrees;
using CGD.Combat;

namespace CGD.Enemies
{
    // What the behavior tree, squads and encounters call on the agent: set-up, reach and home, reports and notifications.
    public partial class EnemyAI
    {
        // For enemies spawned at runtime (level builder, dev console) instead of placed with a route.
        public void SetWaypoints(Transform[] waypoints) => _waypoints = waypoints;

        // Ties the enemy to the territory it was placed in (null frees it). Pooled enemies are freed on
        // spawn, so whoever places one says again.
        public void SetHome(HomeZone home) => Home = home;

        // Where it will actually go when asked to go to `goal`: held to the edge of its home territory's
        // pursuit reach when its faction keeps its enemies near home.
        internal Vector3 LimitToReach(Vector3 goal)
        {
            TerritoryDoctrine territory = Doctrine.Territory;
            if (Home == null || !territory.IsBound) return goal;
            return Home.Clamp(goal, territory.PursuitReach);
        }

        // Whether the point is somewhere it would go: inside its home territory or within its
        // pursuit reach of it. Always true without a home, or for a faction that roams freely.
        internal bool IsInReach(Vector3 point)
        {
            TerritoryDoctrine territory = Doctrine.Territory;
            return Home == null || !territory.IsBound || Home.DistanceOutside(point) <= territory.PursuitReach;
        }

        // Whether the point is inside its home territory, give or take a margin. Always true without a home.
        internal bool IsWithinHome(Vector3 point, float margin) => Home == null || Home.DistanceOutside(point) <= margin;

        // Says something from its type's bark set, if the level isn't too noisy (the director's
        // narration, scripted moments). False when nothing was said.
        public bool Bark(BarkKind kind) => Voice.Say(kind);

        // Sends a calm enemy to have a look round an area (the director's patrol probes). False if
        // it already has something on its mind.
        public bool CheckArea(Vector3 area) => Perception.Nudge(area);

        // Sends the enemy to investigate a position, e.g. a reinforcement sent toward the player.
        public void AlertTo(Vector3 position, DamageSource source) => Perception.Alert(position, source);

        // Rolled affixes run the enemy on a modified copy of its data (perception keeps the original).
        public void UseData(EnemyData data) => _data = data;

        // A search found nothing: stay on edge and head back to its post.
        internal void GiveUpSearch()
        {
            Perception.GiveUp();
            Overseers.ReportEscape(this, Time.time);
            BeginReturn(victory: false, transform.position + transform.forward);
        }

        internal void FinishReturn() => ReturnPending = false;

        internal void ReportStep(EngageStep step)
        {
            if (_step == step) return;
            _step = step;
            StepChanged?.Invoke(step);
        }

        // Behavior tree nodes say what the enemy is doing, so its visor, animation and
        // stealth feedback match (patrolling, investigating, fighting).
        internal void ReportState(AiState state)
        {
            if (state != AiState.Chase) ReportStep(EngageStep.None);
            if (_state == state) return;

            // Out of the fight: give the melee turn to an ally (a stun keeps it).
            if (_state == AiState.Chase && state != AiState.Stunned) Tactics.EndMeleeTurn();
            _state = state;
            StateChanged?.Invoke(state);
        }

        // What blocks sight and shots, for nodes that need to know whether a view is open.
        internal LayerMask ObstacleMask => _obstacleMask;

        internal void TryStartAttack()
        {
            if (Melee.TryStart()) AttackStarted?.Invoke();
        }

        internal void NotifyFired()
        {
            Reveal();
            Fired?.Invoke();
        }

        internal void NotifyThrew()
        {
            Reveal();
            Threw?.Invoke();
        }

        // Attacking and casting give away an enemy hiding in cover (or cloaked).
        internal void Reveal() => _stealth?.Reveal();

        internal void NotifyRelocated(Vector3 from) => Relocated?.Invoke(from);

        internal void NotifyAbilityUsed(Ability ability) => AbilityUsed?.Invoke(ability);

        internal void NotifyTold(TellKind kind)
        {
            if (kind != TellKind.None) Told?.Invoke(kind);
        }

        internal void JoinSquad(EnemySquad squad) => Squad = squad;

        internal void JoinEncounter(Encounter encounter) => Encounter = encounter;

        internal void LeaveEncounter(Encounter encounter)
        {
            if (Encounter == encounter) Encounter = null;
        }

        // Which layers hostile characters are found on (its overseer looks for them too).
        internal LayerMask TargetMask => _targetMask;
    }
}
