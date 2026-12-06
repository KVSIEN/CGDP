using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using CGD.Combat;
using CGD.Core;
using CGD.Enemies;
using CGD.Items;

namespace CGD.Level
{
    // Brings enemies into a room mid-encounter: on spots set aside when the level was
    // built, from the room's faction roster at the room's tier odds (or, for a room held by
    // two realities, the second one), patrolling the room's route and held to the room. Each enemy is seeded by
    // its place in the room's spawn order (ISeedable: affixes, drops).
    public class EncounterSpawner
    {
        private const float NavMeshSearch = 3f;

        private readonly IReadOnlyList<Vector3> _spots;
        private readonly RoomRoster   _roster;
        private readonly RoomRoster   _secondRoster;
        private readonly Transform[]  _route;
        private readonly HomeZone     _home;
        private readonly Seed         _seed;
        private readonly RandomStream _random;
        private int _spawned;

        public EncounterSpawner(IReadOnlyList<Vector3> spots, RoomRoster roster, RoomRoster secondRoster, Transform[] route, HomeZone home, Seed seed)
        {
            _spots        = spots;
            _roster       = roster;
            _secondRoster = secondRoster != null && !secondRoster.IsEmpty ? secondRoster : roster;
            _route        = route;
            _home         = home;
            _seed         = seed;
            _random       = seed.Stream();
        }

        public bool CanSpawn => _spots.Count > 0 && !_roster.IsEmpty;

        // One enemy of `tier` from the room's roster (falling back to lower tiers), or null.
        public GameObject PickOfTier(int tier)
        {
            GameObject[] options = _roster.OfTier(tier);
            return options.Length > 0 ? _random.Pick(options) : null;
        }

        public List<HealthManager> Spawn(int count, bool fromSecondRoster = false)
        {
            var spawned = new List<HealthManager>();
            if (!CanSpawn) return spawned;

            RoomRoster roster = fromSecondRoster ? _secondRoster : _roster;
            int start = _random.Range(0, _spots.Count);
            for (int i = 0; i < count; i++)
            {
                GameObject prefab = roster.Pick(_random);
                if (prefab == null) continue;

                HealthManager health = SpawnAt(prefab, _spots[(start + i) % _spots.Count], roster.Faction?.ResourceLean);
                if (health != null) spawned.Add(health);
            }
            return spawned;
        }

        // One enemy of this prefab (any faction's), seeded and patrolling the room like the rest.
        // `lean`: its faction's resource lean, for its drops (null = its table's own weights).
        public HealthManager SpawnAt(GameObject prefab, Vector3 spot, ResourceLean lean = null)
        {
            if (NavMesh.SamplePosition(spot, out NavMeshHit hit, NavMeshSearch, NavMesh.AllAreas)) spot = hit.position;

            GameObject enemy = PrefabPool.Spawn(prefab, spot, Quaternion.Euler(0f, _random.Range(0, 360), 0f));
            ISeedable.SeedAll(enemy, _seed.Derive("enemies").Derive(_spawned++));
            PlacedObjects.LeanResources(enemy, lean);
            if (enemy.TryGetComponent(out EnemyAI ai))
            {
                ai.SetWaypoints(_route);
                ai.SetHome(_home);
            }
            return enemy.TryGetComponent(out HealthManager health) ? health : null;
        }
    }
}
