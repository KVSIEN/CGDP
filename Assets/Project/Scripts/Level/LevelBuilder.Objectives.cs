using System.Collections.Generic;
using UnityEngine;
using CGD.Core;
using CGD.Interaction;
using CGD.Map;
using CGD.Quests;

namespace CGD.Level
{
    // Planning, locking and starting the level's objectives.
    public partial class LevelBuilder
    {
        // Only when the player can track quests; the same seed always plans the same objectives.
        private List<PlannedObjective> PlanObjectives(RoomPopulator populator)
        {
            var none = new List<PlannedObjective>();
            if (_objectives == null || _player == null || !_player.TryGetComponent(out QuestTracker _)) return none;

            RandomStream random = LevelSeeds.Objectives(Seed).Stream();
            var planner = new MapObjectivePlanner(Graph, random,
                node => Layout.Rooms.TryGetValue(node.Id, out LevelRoom room) && populator.WillHaveEnemies(room));
            return planner.Plan(_objectives.Templates, _objectives.MainCount.Evaluate(random), _objectives.SideCount.Evaluate(random));
        }

        // With main objectives, every way into the Boss room gets a door that waits on them.
        private void LockBossRoom(LevelGeometryBuilder geometry, List<PlannedObjective> objectives)
        {
            MapNode boss = Graph.FindFirst(MapNodeType.Boss);
            if (boss == null || !objectives.Exists(o => o.IsMain)) return;

            geometry.ObjectiveDoorPrefab = _objectives.BossDoorPrefab != null ? _objectives.BossDoorPrefab : Settings.TerminalDoorPrefab;
            foreach (MapConnection connection in Graph.Connections)
                if (connection.Connects(boss.Id)) geometry.ObjectiveGated.Add(connection);
        }

        private void StartObjectives(List<PlannedObjective> objectives, RoomPopulator populator, LevelGeometryBuilder geometry)
        {
            if (objectives.Count == 0) return;

            int mainCount = objectives.FindAll(o => o.IsMain).Count;
            var bossLocks = new List<ConditionLock>();
            foreach (GameObject door in geometry.ObjectiveDoors)
            {
                ConditionLock bossLock = door.GetComponentInChildren<ConditionLock>();
                if (bossLock == null)
                {
                    Debug.LogWarning($"{name}: the Boss room's objective door has no ConditionLock, so it can't wait on the main objectives.", door);
                    continue;
                }
                bossLock.SetLabel("Objectives");
                bossLock.SetRequired(mainCount);
                bossLocks.Add(bossLock);
            }

            var runner = gameObject.AddComponent<MapObjectiveRunner>();
            runner.Begin(objectives, Layout.Rooms, _objectives, populator, _player.GetComponent<QuestTracker>(), bossLocks,
                         LootLuck, LevelSeeds.ObjectiveRewards(Seed));
        }
    }
}
