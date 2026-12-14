using System.Collections.Generic;
using CGD.Algorithms;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // The places that matter in a highland, laid out before any ground (gameplay first, terrain
    // second): the room's doorways, and sites (a castle, a village, a camp) spread through it with
    // Poisson disk sampling, none too near a wall, a doorway or another. Paths join them all along
    // the cheapest links that connect everything (a minimum spanning tree), plus a few of the
    // shortest links it left out, so there are loops to circle round.
    public sealed class HighlandSkeleton
    {
        private const float Diagonal = 1.41421356f;

        private HighlandSkeleton(List<Vector2Int> nodes, int entrances, List<(int a, int b)> paths)
        {
            Nodes = nodes;
            EntranceCount = entrances;
            Paths = paths;
        }

        // The doorways first (EntranceCount of them), then the sites.
        public IReadOnlyList<Vector2Int> Nodes { get; }
        public int EntranceCount { get; }
        public int SiteCount => Nodes.Count - EntranceCount;
        public Vector2Int SiteAt(int site) => Nodes[EntranceCount + site];
        // Pairs of indices into Nodes.
        public IReadOnlyList<(int a, int b)> Paths { get; }

        // `isOpen`: the tiles a site may stand on. `spacing`: the least tiles between two sites and
        // from a site to a doorway; `edge`: tiles a site keeps off the room's bounds.
        public static HighlandSkeleton Lay(RectInt bounds, IReadOnlyList<Vector2Int> entrances, System.Func<Vector2Int, bool> isOpen,
                                           int sites, float spacing, int edge, int loops, RandomStream random)
        {
            var nodes = new List<Vector2Int>(entrances);
            var inner = new RectInt(bounds.xMin + edge, bounds.yMin + edge, bounds.width - edge * 2, bounds.height - edge * 2);
            if (inner.width > 0 && inner.height > 0)
            {
                // Points are floored to their tiles, which can bring two up to √2 tiles closer: sampled that much apart more.
                List<Vector2> points = PoissonDiskSampler.Sample(inner.width, inner.height, spacing + Diagonal, random, point =>
                {
                    var tile = new Vector2Int(inner.xMin + Mathf.FloorToInt(point.x), inner.yMin + Mathf.FloorToInt(point.y));
                    if (!isOpen(tile)) return false;
                    foreach (Vector2Int entrance in entrances)
                        if (Vector2.Distance(tile, entrance) < spacing) return false;
                    return true;
                });
                for (int i = 0; i < points.Count && i < sites; i++)
                    nodes.Add(new Vector2Int(inner.xMin + Mathf.FloorToInt(points[i].x), inner.yMin + Mathf.FloorToInt(points[i].y)));
            }
            return new HighlandSkeleton(nodes, entrances.Count, Join(nodes, loops));
        }

        // This skeleton with site `site` moved to `centre` and without the sites whose centres
        // stand within `clearance` tiles of it (either way, a square), its paths joined again with
        // `loops` extra links: room round one site for a great plateau. `kept`: that site's index
        // among the sites left.
        public HighlandSkeleton ClearedRound(int site, Vector2Int centre, int clearance, int loops, out int kept)
        {
            var nodes = new List<Vector2Int>(Nodes.Count);
            kept = -1;
            for (int i = 0; i < Nodes.Count; i++)
            {
                bool isSite = i >= EntranceCount;
                if (isSite && i - EntranceCount == site)
                {
                    kept = nodes.Count - EntranceCount;
                    nodes.Add(centre);
                    continue;
                }
                if (isSite && Mathf.Max(Mathf.Abs(Nodes[i].x - centre.x), Mathf.Abs(Nodes[i].y - centre.y)) <= clearance) continue;
                nodes.Add(Nodes[i]);
            }
            return new HighlandSkeleton(nodes, EntranceCount, Join(nodes, loops));
        }

        // The spanning tree's links, then the `loops` shortest links it left out.
        private static List<(int a, int b)> Join(List<Vector2Int> nodes, int loops)
        {
            var edges = new List<GraphEdge>();
            for (int a = 0; a < nodes.Count; a++)
                for (int b = a + 1; b < nodes.Count; b++)
                    edges.Add(new GraphEdge(a, b, Vector2Int.Distance(nodes[a], nodes[b])));

            var paths = new List<(int a, int b)>();
            var tree = new HashSet<(int, int)>();
            foreach (GraphEdge edge in MinimumSpanningTree.Kruskal(nodes.Count, edges))
            {
                paths.Add((edge.A, edge.B));
                tree.Add((edge.A, edge.B));
            }
            edges.Sort((x, y) => x.Weight.CompareTo(y.Weight));
            foreach (GraphEdge edge in edges)
            {
                if (loops <= 0) break;
                if (tree.Contains((edge.A, edge.B))) continue;
                paths.Add((edge.A, edge.B));
                loops--;
            }
            return paths;
        }
    }
}
