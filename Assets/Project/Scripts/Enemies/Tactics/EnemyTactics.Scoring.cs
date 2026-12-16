using System.Collections.Generic;
using UnityEngine;
using CGD.Combat;

namespace CGD.Enemies
{
    // How a cover point scores against the threat: exposure, who watches it and the best-first order.
    internal sealed partial class EnemyTactics
    {
        private static float DistanceToNearest(Vector3 spot, IReadOnlyList<HealthManager> watchers)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < watchers.Count; i++)
                if (watchers[i] != null && !watchers[i].IsDead)
                    nearest = Mathf.Min(nearest, Vector3.Distance(spot, watchers[i].transform.position));
            return nearest == float.MaxValue ? 0f : nearest;
        }

        private bool IsSeenByAny(Vector3 spot, IReadOnlyList<HealthManager> watchers)
        {
            Vector3 body = spot + Vector3.up * 1.3f;
            for (int i = 0; i < watchers.Count; i++)
            {
                HealthManager watcher = watchers[i];
                if (watcher == null || watcher.IsDead) continue;
                Vector3 eye = watcher.transform.position + Vector3.up * EnemyEyes.Height;
                if (SightLines.IsClear(eye, body, _obstacleMask, watcher.transform)) return true;
            }
            return false;
        }

        private bool TryScore(CoverPoint cover, Vector3 threat, CoverUse use, out float score)
        {
            score = 0f;
            if (!cover.Faces(threat, FacingDot)) return false;

            float threatDistance = Vector3.Distance(cover.Position, threat);
            if (threatDistance < MinThreatDistance) return false;

            // Cover in a burning or scratching patch is no cover.
            if (Hazards.DamagePerSecondAt(cover.Position, _ai.Health) > 0f) return false;

            float travel = Vector3.Distance(cover.Position, _ai.transform.position);
            score = -1.5f * travel / CoverSearchRadius + Random.value * 0.3f - ExposureToOthers(cover, threat);
            // A squad with an anchor fights round it: cover beyond its reach is worth less the further out it is.
            if (_anchorRadius > 0f)
                score -= 3f * Mathf.Max(0f, Vector3.Distance(cover.Position, _anchorAt) - _anchorRadius) / _anchorRadius;

            switch (use)
            {
                case CoverUse.Fight:
                    // Somewhere it can still shoot from, near the range it likes to fight at.
                    if (threatDistance > _ai.Data.SightRange) return false;
                    float preferred = Mathf.Max(1f, _ai.Data.PreferredRange);
                    score -= Mathf.Abs(threatDistance - preferred) / preferred;
                    if (cover.IsHigh) score -= 0.5f;
                    return true;

                case CoverUse.Hide:
                    // Low cover hides only one that crouches behind it, and full-height cover hides better.
                    if (!cover.IsHigh && !_ai.Data.CanCrouch) return false;
                    score += threatDistance / 20f - (cover.IsHigh ? 0f : 0.5f);
                    return true;

                case CoverUse.Advance:
                    // Ground gained toward the threat, worth more than the run there costs.
                    float gained = Vector3.Distance(_ai.transform.position, threat) - threatDistance;
                    if (gained < AdvanceMinGain) return false;
                    score += 2f * gained / CoverSearchRadius + (cover.IsHigh ? 0.5f : 0f);
                    return true;
            }
            return false;
        }

        // What a spot costs for the hostiles it sees besides the one it is taking cover from: each
        // that can see the spot over the obstacle (it doesn't face them) is a second line of fire.
        private float ExposureToOthers(CoverPoint cover, Vector3 primaryThreat)
        {
            float exposure = 0f;
            var weighed = _ai.Perception.Weighed;
            for (int i = 0; i < weighed.Count; i++)
            {
                WeighedHostile other = weighed[i];
                if (!other.Seen || other.Hostile == null || other.Hostile.IsDead || other.Hostile == _ai.Perception.Target) continue;

                Vector3 position = other.Hostile.transform.position;
                if ((position - primaryThreat).sqrMagnitude < OtherThreatApart * OtherThreatApart) continue;   // same side: already covered
                if (Vector3.Distance(position, cover.Position) > _ai.Data.SightRange) continue;
                if (!cover.Faces(position, FacingDot)) exposure += OtherThreatPenalty;
            }
            return Mathf.Min(exposure, MaxOtherThreatPenalty);
        }

        private void Keep(int index, float score)
        {
            int worst = 0;
            for (int i = 1; i < _best.Length; i++)
                if (_best[i].score < _best[worst].score) worst = i;
            if (score > _best[worst].score) _best[worst] = (index, score);
        }

        // Insertion sort: a handful of entries, and no allocation.
        private static void SortBestFirst((int index, float score)[] entries)
        {
            for (int i = 1; i < entries.Length; i++)
            {
                var entry = entries[i];
                int at = i;
                for (; at > 0 && entries[at - 1].score < entry.score; at--) entries[at] = entries[at - 1];
                entries[at] = entry;
            }
        }

        // How squarely a spot lies in the direction the threat was facing: 1 dead ahead of it,
        // 0 at its side or behind it (or when its facing is unknown).
        private static float Watched(Vector3 facing, Vector3 threat, Vector3 spot)
        {
            Vector3 toSpot = spot - threat;
            toSpot.y = 0f;
            if (facing == Vector3.zero || toSpot.sqrMagnitude < 0.01f) return 0f;
            return Mathf.Max(0f, Vector3.Dot(facing, toSpot.normalized));
        }
    }
}
