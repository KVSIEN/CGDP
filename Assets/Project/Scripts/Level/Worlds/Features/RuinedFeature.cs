using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Any feature, fallen: a ruined cottage, a ruined keep, a burnt-out house. The feature is
    // built as it would stand, on a copy of the room (WorldSite.TryOnCopy), and what it put up
    // (SitePieces) is stood again as its decay says: its walls, inner ones too, in broken runs
    // with ragged tops (low or high cover that divides nothing), its columns and corners as
    // stumps, its raised floor (a tower's top) cut down lower, some of its props. Doorways are left as gaps and the roof is gone, so it is no
    // longer a place of its own, only cover and lines of sight to fight through. The decay draws
    // from a stream of its own, so the feature underneath is the one its intact version would be.
    [CreateAssetMenu(fileName = "RuinedFeature", menuName = "CGD/Level/Worlds/Features/Ruined")]
    public class RuinedFeature : WorldFeature
    {
        [Tooltip("What fell: any feature, built as it would stand, then decayed")]
        [SerializeField] private WorldFeature _feature;
        [SerializeField] private RuinDecay _decay = new();

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            if (_feature == null || _feature == this) return false;
            SitePieces pieces = site.TryOnCopy(_feature, random);
            if (pieces == null) return false;

            RandomStream decay = random.Fork($"decay {site.Centre}");
            RoomStructure structure = site.Structure;
            int standing = _decay.StandWalls(structure, pieces.WallLines(), decay);
            foreach (StructurePillar pillar in pieces.Pillars)
                if (_decay.TryStump(structure, pillar.Position, pillar.Prefab, pillar.FreeStanding, decay)) standing++;
            // Raised floor before the stumps, which would otherwise take a top's corners.
            foreach ((ElevatedArea area, int floor) in pieces.Raised)
                if (_decay.TryStandRaised(structure, area, floor, decay)) standing++;
            foreach (RectInt outline in pieces.Built)
                standing += _decay.StandStumps(structure, outline, decay);
            foreach ((StructureFixture prop, float height) in pieces.Props)
                if (decay.Chance(_decay.Standing) && site.TryStandProp(Vector2Int.FloorToInt(prop.Position), prop.Facing, prop.Prefab, height)) standing++;

            foreach (RectInt outline in pieces.Built) site.AddBuilt(outline);
            return standing > 0;
        }
    }
}
