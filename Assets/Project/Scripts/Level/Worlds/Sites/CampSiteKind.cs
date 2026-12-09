using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A camp: a fire in the middle of the site and tents round it, their open ends toward it, on
    // ground left open. Each stands at its tile (StructureFixture) and takes it as a prop of its
    // height would, so the fire is seen over and a tent is cover.
    [CreateAssetMenu(fileName = "CampSiteKind", menuName = "CGD/Level/Worlds/Sites/Camp")]
    public class CampSiteKind : HighlandSiteKind
    {
        // How far from the fire the tents stand, in tiles.
        private const int TentRing = 2;

        [SerializeField] private GameObject _fire;
        [Tooltip("Metres tall the fire stands, for sight over it")]
        [SerializeField, Min(0f)] private float _fireHeight = 0.5f;
        [SerializeField] private GameObject _tent;
        [Tooltip("Metres tall a tent stands")]
        [SerializeField, Min(0f)] private float _tentHeight = 1.8f;
        [SerializeField] private IntRange _tents = new(2, 3);

        public override bool TryBuild(HighlandSite site, HostedPlace? place, RandomStream random)
        {
            if (_fire == null || !TryStand(site, site.Centre, Vector2Int.up, _fire, _fireHeight)) return false;

            var spots = new List<Vector2Int>();
            foreach (Vector2Int step in new[] { new Vector2Int(1, 0), new Vector2Int(1, 1), new Vector2Int(0, 1), new Vector2Int(-1, 1),
                                                new Vector2Int(-1, 0), new Vector2Int(-1, -1), new Vector2Int(0, -1), new Vector2Int(1, -1) })
                spots.Add(site.Centre + step * TentRing);
            random.Shuffle(spots);

            int wanted = _tent != null ? _tents.Evaluate(random) : 0, stood = 0;
            foreach (Vector2Int spot in spots)
            {
                if (stood >= wanted) break;
                // Its open end toward the fire.
                if (TryStand(site, spot, site.Centre - spot, _tent, _tentHeight)) stood++;
            }
            site.AddBuilt(site.Middle(Vector2Int.one * (TentRing * 2 + 1)));
            return true;
        }

        // On flat free ground of the fire's level, leaving the room whole.
        private static bool TryStand(HighlandSite site, Vector2Int tile, Vector2Int facing, GameObject prefab, float height)
        {
            RoomStructure structure = site.Structure;
            if (!site.IsFlatAndClear(new RectInt(tile, Vector2Int.one)) || structure.LevelOf(tile) != structure.LevelOf(site.Centre)) return false;
            if (!structure.TryClaim(new[] { tile }, RoomTileTags.Prop)) return false;
            structure.SetPropHeight(tile, height);
            structure.AddFixture(new StructureFixture(tile + Vector2.one * 0.5f, facing, prefab));
            return true;
        }
    }
}
