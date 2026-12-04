using System.Collections.Generic;
using UnityEngine;

namespace CGD.Enemies
{
    // Where an enemy has walked and when: a grid of cells with the time each was last
    // passed through. Ground never walked, or not for a long while, is stale, and stale ground
    // is what draws an exploring enemy (PatrolScoring). Kin close by swap what they have
    // covered so a squad spreads out rather than all combing the same corner. Plain data, no
    // physics.
    internal sealed class PatrolCoverage
    {
        public const float CellSize = 4f;
        public const int   Capacity = 400;

        private readonly Dictionary<Vector2Int, float> _visited = new();

        public int Count => _visited.Count;

        public void Visit(Vector3 position, float time)
        {
            Vector2Int cell = CellOf(position);
            if (!_visited.ContainsKey(cell) && _visited.Count >= Capacity) ForgetOldest();
            _visited[cell] = time;
        }

        // 1 for ground never visited, falling to 0 for ground visited just now, and back up
        // to 1 over forgetAfter seconds.
        public float Staleness(Vector3 position, float time, float forgetAfter)
        {
            if (!_visited.TryGetValue(CellOf(position), out float last)) return 1f;
            return Mathf.Clamp01((time - last) / Mathf.Max(1f, forgetAfter));
        }

        // For ground it has not covered lately: the share of the eight cells round it that it has
        // (the frontier of what it knows). 0 for ground it covered lately.
        public float FrontierShare(Vector3 position, float time, float forgetAfter)
        {
            Vector2Int cell = CellOf(position);
            if (IsFresh(cell, time, forgetAfter)) return 0f;

            int known = 0;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                if ((x != 0 || y != 0) && IsFresh(cell + new Vector2Int(x, y), time, forgetAfter)) known++;
            return known / 8f;
        }

        private bool IsFresh(Vector2Int cell, float time, float forgetAfter) =>
            _visited.TryGetValue(cell, out float last) && time - last < forgetAfter;

        // Tells `other` what this one has covered; it keeps whichever visit was later.
        public void ShareWith(PatrolCoverage other)
        {
            if (other == this) return;
            foreach (KeyValuePair<Vector2Int, float> cell in _visited)
            {
                if (other._visited.TryGetValue(cell.Key, out float theirs) && theirs >= cell.Value) continue;
                if (!other._visited.ContainsKey(cell.Key) && other._visited.Count >= Capacity) other.ForgetOldest();
                other._visited[cell.Key] = cell.Value;
            }
        }

        public void Forget() => _visited.Clear();

        // The cells it has covered, as the middle of each with the time it was last passed.
        public void CopyTo(List<(Vector3 Centre, float Time)> results)
        {
            results.Clear();
            foreach (KeyValuePair<Vector2Int, float> cell in _visited)
                results.Add((new Vector3(cell.Key.x * CellSize, 0f, cell.Key.y * CellSize), cell.Value));
        }

        private static Vector2Int CellOf(Vector3 position) =>
            new(Mathf.RoundToInt(position.x / CellSize), Mathf.RoundToInt(position.z / CellSize));

        private void ForgetOldest()
        {
            Vector2Int oldest = default;
            float earliest = float.MaxValue;
            foreach (KeyValuePair<Vector2Int, float> cell in _visited)
            {
                if (cell.Value >= earliest) continue;
                earliest = cell.Value;
                oldest   = cell.Key;
            }
            _visited.Remove(oldest);
        }
    }
}
