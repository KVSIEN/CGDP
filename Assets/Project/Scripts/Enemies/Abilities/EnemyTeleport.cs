using UnityEngine;
using UnityEngine.AI;
using CGD.Abilities;

namespace CGD.Enemies
{
    // An enemy blinking: it can land anywhere on the NavMesh up to the edge in its way. It drops its
    // path (its tree sends it on again from where it lands) and tells whoever tracks it that it moved.
    internal sealed class EnemyTeleport : ITeleporter
    {
        private const float MeshSearch = 1.5f;

        private readonly EnemyAI _ai;

        public EnemyTeleport(EnemyAI ai) => _ai = ai;

        public float Reach(Vector3 direction, float distance, LayerMask obstacles)
        {
            NavMeshAgent agent = _ai.Agent;
            direction.y = 0f;
            if (!agent.isActiveAndEnabled || !agent.isOnNavMesh || direction.sqrMagnitude < 0.0001f) return 0f;

            Vector3 from = agent.nextPosition;
            Vector3 to   = from + direction.normalized * distance;
            return NavMesh.Raycast(from, to, out NavMeshHit edge, NavMesh.AllAreas)
                ? Vector3.Distance(from, edge.position)
                : distance;
        }

        public bool Teleport(Vector3 destination)
        {
            NavMeshAgent agent = _ai.Agent;
            if (!agent.isActiveAndEnabled || !NavMesh.SamplePosition(destination, out NavMeshHit spot, MeshSearch, NavMesh.AllAreas))
                return false;

            Vector3 from = _ai.transform.position;
            if (!agent.Warp(spot.position)) return false;

            _ai.Routing.Stop();
            _ai.NotifyRelocated(from);
            return true;
        }
    }
}
