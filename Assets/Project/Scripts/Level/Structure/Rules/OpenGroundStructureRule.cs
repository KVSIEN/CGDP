using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Features on the open ground a world's other rules leave (OpenGround): a fountain in a plaza's
    // corner, a den in a cave's chambers, a stone circle in a clearing, a platform down a terrace's
    // lane. A layer that goes last in a world's outside (LayeredStructureRule), so it sees what the
    // others built; its sites are of one kind (Slot) and one shape (squares or strips), built on by
    // the world's features from a stream of its own, so the other layers build as they would
    // without it.
    [CreateAssetMenu(fileName = "OpenGroundStructureRule", menuName = "CGD/Level/Structure/Open Ground")]
    public class OpenGroundStructureRule : RoomStructureRule
    {
        [Tooltip("What stands on the open ground: the set's features for this rule's Slot")]
        [SerializeField] private FeatureSet _features;
        [Tooltip("The kind of site the open ground is: Gap among buildings, Chamber in rock, Plot for a set piece, Lane down a strip")]
        [SerializeField] private SiteSlot _slot = SiteSlot.Gap;
        [Tooltip("Squares round a centre (courtyards, chambers) or long strips with a path down them (a lane's middle)")]
        [SerializeField] private OpenGroundShape _shape = OpenGroundShape.Squares;

        [Header("Squares")]
        [Tooltip("Tiles round its centre a site's square of open ground reaches, at least and at most")]
        [SerializeField, Min(1)] private int _minRadius = 1;
        [SerializeField, Min(1)] private int _maxRadius = 3;

        [Header("Strips")]
        [Tooltip("Tiles across a strip")]
        [SerializeField, Min(1)] private int _stripWidth = 2;
        [Tooltip("Tiles along a strip, at least and at most")]
        [SerializeField, Min(1)] private int _minLength = 5;
        [SerializeField, Min(1)] private int _maxLength = 9;

        public override void Apply(RoomStructure structure, RandomStream random)
        {
            if (_features == null || !_features.Builds(_slot)) return;
            var sites = _shape == OpenGroundShape.Strips
                ? OpenGround.Strips(structure, _slot, _stripWidth, _minLength, Mathf.Max(_minLength, _maxLength))
                : OpenGround.Sites(structure, _slot, _minRadius, Mathf.Max(_minRadius, _maxRadius));
            _features.BuildOn(_slot, sites, random.Fork("open ground"));
        }
    }
}
