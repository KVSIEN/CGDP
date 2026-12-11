using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Features on the open ground a world's other rules leave (OpenGround): a fountain in a plaza's
    // corner, a den in a cave's chamber, a stone circle in a clearing. A layer that goes last in a
    // world's outside (LayeredStructureRule), so it sees what the others built; its sites are of
    // one kind (Slot), built on by the world's features from a stream of its own, so the other
    // layers build as they would without it.
    [CreateAssetMenu(fileName = "OpenGroundStructureRule", menuName = "CGD/Level/Structure/Open Ground")]
    public class OpenGroundStructureRule : RoomStructureRule
    {
        [Tooltip("What stands on the open ground: the set's features for this rule's Slot")]
        [SerializeField] private FeatureSet _features;
        [Tooltip("The kind of site the open ground is: Gap among buildings, Chamber in rock")]
        [SerializeField] private SiteSlot _slot = SiteSlot.Gap;
        [Tooltip("Tiles round its centre a site's square of open ground reaches, at least and at most")]
        [SerializeField, Min(1)] private int _minRadius = 1;
        [SerializeField, Min(1)] private int _maxRadius = 3;

        public override void Apply(RoomStructure structure, RandomStream random)
        {
            if (_features == null || !_features.Builds(_slot)) return;
            _features.BuildOn(OpenGround.Sites(structure, _slot, _minRadius, Mathf.Max(_minRadius, _maxRadius)), random.Fork("open ground"));
        }
    }
}
