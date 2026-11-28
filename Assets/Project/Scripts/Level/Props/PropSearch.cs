using System.Collections.Generic;
using UnityEngine;
using CGD.Loot;

namespace CGD.Level
{
    // Whether a placement puts down searchable furniture: a piece that holds search finds
    // (LootContainer.FindWeight) and spills what it holds out of its front (LootDropper), so it
    // must never stand facing a wall.
    internal static class PropSearch
    {
        public static bool AnySearchable(GameObject[] prefabs)
        {
            if (prefabs == null) return false;
            foreach (GameObject prefab in prefabs)
                if (IsSearchable(prefab)) return true;
            return false;
        }

        private static readonly List<LootContainer> Found = new();

        private static bool IsSearchable(GameObject prefab)
        {
            if (prefab == null) return false;
            prefab.GetComponentsInChildren(true, Found);
            foreach (LootContainer container in Found)
                if (container.FindWeight > 0f) return true;
            return false;
        }
    }
}
