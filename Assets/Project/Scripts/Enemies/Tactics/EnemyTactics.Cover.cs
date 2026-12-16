using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using CGD.Combat;

namespace CGD.Enemies
{
    // Finding, taking and claiming cover, falling back and flanking.
    internal sealed partial class EnemyTactics
    {
        // At its spot, and the spot still stands between it and the threat.
        public bool IsInCover(Vector3 threat)
        {
            if (!HasCover) return false;
            CoverPoint cover = _knowledge.Map[_claimed];
            return (cover.Position - _ai.transform.position).sqrMagnitude <= InCoverDistance * InCoverDistance &&
                   cover.Faces(threat, FacingDot);
        }

        // Picks and claims the best known cover against the threat (a different spot from the
        // current one, so this also repositions). False if it knows of nothing suitable.
        // `nearestToThreat` rules out spots closer to the threat than that (0 = no limit): a
        // long-range fighter pushing up advances to where it fights best, not into the open.
        public bool TryTakeCover(Vector3 threat, CoverUse use, out Vector3 destination, float nearestToThreat = 0f)
        {
            destination = default;
            CoverMap map = _knowledge.Map;
            if (map == null) return false;

            _knowledge.Known(_ai.transform.position, CoverSearchRadius, _nearby);
            _anchorRadius = EnemyRoster.TryAnchorOf(_ai, out EnemyAI anchor, out float radius) ? radius : 0f;
            if (_anchorRadius > 0f) _anchorAt = anchor.transform.position;
            for (int i = 0; i < _best.Length; i++) _best[i] = (-1, float.MinValue);

            foreach (int index in _nearby)
            {
                if (index == _claimed || map.IsTakenByOther(index, _ai)) continue;
                if (nearestToThreat > 0f && (map[index].Position - threat).sqrMagnitude < nearestToThreat * nearestToThreat) continue;
                if (TryScore(map[index], threat, use, out float score)) Keep(index, score);
            }

            // Only the best few get a ray from the threat: cheap, and it catches cover that
            // faces the right way but is too short or has a gap. Best first, so the first that
            // passes is the one to take (Keep fills slots in no particular order).
            SortBestFirst(_best);
            TacticalDecision log = Log.Cover;
            log.Begin(threat);
            Vector3 threatEye = threat + Vector3.up * EnemyEyes.Height;
            foreach (var (index, score) in _best)
            {
                if (index < 0) continue;
                CoverPoint cover = map[index];
                Vector3 body = cover.Position + Vector3.up * (cover.IsHigh ? 1.3f : 0.6f);
                if (!Physics.Linecast(threatEye, body, _obstacleMask, QueryTriggerInteraction.Ignore))
                {
                    log.Add(cover.Position, score, CandidateVerdict.Exposed);
                    continue;
                }

                ReleaseCover();
                if (!map.TryClaim(index, _ai))
                {
                    log.Add(cover.Position, score, CandidateVerdict.Taken);
                    continue;
                }
                _claimed    = index;
                _hiding     = use == CoverUse.Hide;
                destination = cover.Position;
                log.Add(destination, score, CandidateVerdict.Picked);
                log.Pick(destination);
                return true;
            }
            return false;
        }

        // The planned fallback against the threat (planned again when the situation has changed),
        // claimed. False if it knows of no safe, screened spot it can reach without passing a hostile.
        public bool TryFallBack(Vector3 threat, out Vector3 destination)
        {
            destination = default;
            IReadOnlyList<HealthManager> hostiles = _ai.Perception.HostilesAround;

            if (_fallback.StillHolds(threat, hostiles) && _fallback.Planned == _claimed && HasCover)
            {
                destination = CoverPosition;
                return true;
            }

            CoverMap map = _knowledge.Map;
            if (map == null || !_fallback.TryPlan(threat, hostiles, spot => map.IsTakenByOther(spot, _ai), out int planned))
                return false;
            return TryClaimCover(planned, out destination);
        }

        // A spot at standOff metres off to the threat's side, by the least visible route.
        // preferSide: −1 / +1 to go round a given side first (squads split their flankers), 0 = either.
        public bool TryPlanFlank(Vector3 threat, float standOff, out Vector3 destination, int preferSide = 0)
        {
            destination = default;
            Vector3 self = _ai.transform.position;
            Vector3 axis = self - threat;
            axis.y = 0f;
            if (axis.sqrMagnitude < 0.01f) return false;
            axis.Normalize();

            float   straight  = Vector3.Distance(self, threat);
            float   bestScore = float.MinValue;
            int     bestEntry = -1;
            TacticalDecision log = Log.Flank;
            log.Begin(threat);
            Vector3 watching  = _ai.Perception.TargetFacing;
            int   firstSide = preferSide != 0 ? preferSide : Random.value < 0.5f ? -1 : 1;

            for (int s = 0; s < 2; s++)
            foreach (float angle in FlankAngles)
            {
                int     side      = s == 0 ? firstSide : -firstSide;
                Vector3 candidate = threat + Quaternion.Euler(0f, angle * side, 0f) * axis * standOff;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                {
                    log.Add(candidate, 0f, CandidateVerdict.Unreachable);
                    continue;
                }
                if (!NavMesh.CalculatePath(self, hit.position, NavMesh.AllAreas, _path) ||
                    _path.status != NavMeshPathStatus.PathComplete)
                {
                    log.Add(hit.position, 0f, CandidateVerdict.Unreachable);
                    continue;
                }

                float length = RouteMetrics.Length(_path);
                if (length > straight * FlankDetourLimit + standOff)
                {
                    log.Add(hit.position, 0f, CandidateVerdict.TooFar);
                    continue;
                }

                float exposure = RouteMetrics.Exposure(_path, threat + Vector3.up * EnemyEyes.Height, _obstacleMask);
                float score = -2f * exposure - 0.3f * length / Mathf.Max(1f, straight) + Random.value * 0.3f
                              - WatchedSidePenalty * Watched(watching, threat, hit.position);
                int entry = log.Add(hit.position, score, CandidateVerdict.Passed);
                if (score <= bestScore) continue;

                bestScore   = score;
                bestEntry   = entry;
                destination = hit.position;
            }

            if (bestScore <= float.MinValue) return false;
            log.Mark(bestEntry, CandidateVerdict.Picked);
            log.Pick(destination);
            return true;
        }

        // The known full-height cover within maxDistance that none of the watchers can see,
        // preferring spots far from the nearest of them — somewhere to vanish to (claim it with
        // TryClaimCover). Checks the watchers' actual positions: it is meant to come out of
        // everyone's sight.
        public bool TryFindUnseenCover(float maxDistance, IReadOnlyList<HealthManager> watchers, out int index)
        {
            index = -1;
            CoverMap map = _knowledge.Map;
            if (map == null) return false;

            Vector3 self = _ai.transform.position;
            TacticalDecision log = Log.Vanish;
            log.Begin(watchers.Count > 0 ? watchers[0].transform.position : self);
            _knowledge.Known(self, maxDistance, _nearby);
            _unseen.Clear();
            foreach (int candidate in _nearby)
            {
                CoverPoint cover = map[candidate];
                if (!cover.IsHigh || candidate == _claimed || map.IsTakenByOther(candidate, _ai)) continue;
                if ((cover.Position - self).sqrMagnitude < UnseenMinJump * UnseenMinJump) continue;
                _unseen.Add((candidate, DistanceToNearest(cover.Position, watchers) + Random.value * 2f));
            }
            _unseen.Sort((a, b) => b.score.CompareTo(a.score));

            for (int i = 0; i < _unseen.Count && i < UnseenChecks; i++)
            {
                CoverPoint cover = map[_unseen[i].index];
                float      score = _unseen[i].score;
                if (IsSeenByAny(cover.Position, watchers))
                {
                    log.Add(cover.Position, score, CandidateVerdict.Seen);
                    continue;
                }
                // Same walkable area: never onto a crate top or an island it can't leave.
                if (!NavMesh.CalculatePath(self, cover.Position, NavMesh.AllAreas, _path) ||
                    _path.status != NavMeshPathStatus.PathComplete)
                {
                    log.Add(cover.Position, score, CandidateVerdict.Unreachable);
                    continue;
                }

                index = _unseen[i].index;
                log.Add(cover.Position, score, CandidateVerdict.Picked);
                log.Pick(cover.Position);
                return true;
            }
            return false;
        }

        // Known cover spots within `radius` of `center` that no ally holds (its own included).
        public void FreeKnownCover(Vector3 center, float radius, List<int> results)
        {
            _knowledge.Known(center, radius, results);
            CoverMap map = _knowledge.Map;
            if (map == null) return;
            for (int i = results.Count - 1; i >= 0; i--)
                if (map.IsTakenByOther(results[i], _ai)) results.RemoveAt(i);
        }

        // The spot at `index`, and whether its obstacle stands between it and the threat.
        public CoverPoint CoverAt(int index) => _knowledge.Map[index];

        public bool CoverFaces(int index, Vector3 threat) => _knowledge.Map[index].Faces(threat, FacingDot);

        // Swaps whatever cover it holds for this spot. False if an ally took it meanwhile.
        public bool TryClaimCover(int index, out Vector3 position)
        {
            position = default;
            CoverMap map = _knowledge.Map;
            if (map == null || index < 0 || index >= map.Count || map.IsTakenByOther(index, _ai)) return false;

            ReleaseCover();
            if (!map.TryClaim(index, _ai)) return false;
            _claimed = index;
            _hiding  = false;
            position = map[index].Position;
            return true;
        }

        // Known spots near a position that are screened from where this enemy stands —
        // where someone hiding from it would be.
        public void HidingSpots(Vector3 around, float radius, List<Vector3> results, int max)
        {
            CoverMap map = _knowledge.Map;
            if (map == null) return;

            _knowledge.Known(around, radius, _nearby);
            Vector3 self = _ai.transform.position;
            foreach (int index in _nearby)
            {
                if (results.Count >= max) return;
                CoverPoint cover = map[index];
                if (cover.Faces(self, FacingDot)) results.Add(cover.Position);
            }
        }
    }
}
