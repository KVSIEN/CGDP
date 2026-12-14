using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A ring of columns round the edge of its site, a spacing apart: a cloister's arcade round its
    // garth (an abbey, a CompoundFeature), a temple's peristyle. Each column takes its tile and is
    // cover round the ring; the tiles between stay open, so the ring is walked through anywhere and
    // divides nothing. A column stands only on floor of the site's level where the room stays whole.
    // In a compound it takes the compound's outline; on its own, the site's rectangle.
    [CreateAssetMenu(fileName = "ColonnadeFeature", menuName = "CGD/Level/Worlds/Features/Colonnade")]
    public class ColonnadeFeature : WorldFeature
    {
        [Tooltip("Tiles from one column to the next round the ring (2 leaves a tile open between)")]
        [SerializeField, Min(2)] private int _spacing = 2;
        [Tooltip("Metres tall (0 = the room's full wall height): high cover from 2.2 m")]
        [SerializeField, Min(0f)] private float _height = 3.5f;
        [Tooltip("Metres across a column")]
        [SerializeField, Min(0.2f)] private float _width = 0.6f;
        [Tooltip("Its look (a 1 m column prefab stretched to it). Empty = a plain box")]
        [SerializeField] private GameObject _prefab;

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            RoomStructure structure = site.Structure;
            int level = structure.LevelOf(site.Centre), stood = 0;
            List<Vector2Int> ring = Ring(site.Bounds);
            for (int i = 0; i < ring.Count; i += _spacing)
            {
                Vector2Int tile = ring[i];
                if (!structure.Contains(tile) || structure.LevelOf(tile) != level || structure.Has(tile, WorldSite.KeepOut)) continue;
                if (structure.TryAddPillar(tile + Vector2.one * 0.5f, _width, _prefab, freeStanding: true, _height)) stood++;
            }
            return stood > 0;
        }

        // The tiles round the inside edge of `outline` in order, from its corner nearest the origin
        // along the bottom, up the right, back along the top and down the left, each corner once.
        private static List<Vector2Int> Ring(RectInt outline)
        {
            var ring = new List<Vector2Int>();
            for (int x = outline.xMin; x < outline.xMax; x++) ring.Add(new Vector2Int(x, outline.yMin));
            for (int y = outline.yMin + 1; y < outline.yMax; y++) ring.Add(new Vector2Int(outline.xMax - 1, y));
            if (outline.height > 1)
                for (int x = outline.xMax - 2; x >= outline.xMin; x--) ring.Add(new Vector2Int(x, outline.yMax - 1));
            if (outline.width > 1)
                for (int y = outline.yMax - 2; y > outline.yMin; y--) ring.Add(new Vector2Int(outline.xMin, y));
            return ring;
        }
    }
}
