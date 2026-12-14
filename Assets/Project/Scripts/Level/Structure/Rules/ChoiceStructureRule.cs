using System;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // One of several structure rules, picked by weight for each room: a world whose outside
    // comes in kinds (BIO's depths: a cave, a dungeon or a castle's halls). As a host
    // (IPlaceHost) the room's place goes to the picked rule when it can host it; otherwise the
    // rule builds as it always does and the place is furnished over the open floor.
    [CreateAssetMenu(fileName = "ChoiceStructureRule", menuName = "CGD/Level/Structure/Choice")]
    public class ChoiceStructureRule : RoomStructureRule, IPlaceHost
    {
        [Tooltip("The rules to pick from, one per room, by weight")]
        [SerializeField] private StructureRuleChoice[] _choices = Array.Empty<StructureRuleChoice>();

        public override void Apply(RoomStructure structure, RandomStream random) => Pick(random)?.Apply(structure, random);

        // Whether any rule it may pick can host. One of terrace profiles alone can't, so a layered
        // world (TECH's city plaza) passes the place on to the layer after it.
        public bool CanHost
        {
            get
            {
                foreach (StructureRuleChoice choice in _choices)
                    if (choice.Weight > 0f && choice.Rule is IPlaceHost { CanHost: true }) return true;
                return false;
            }
        }

        public void Apply(RoomStructure structure, RandomStream random, HostedPlace place)
        {
            RoomStructureRule rule = Pick(random);
            if (rule is IPlaceHost { CanHost: true } host) host.Apply(structure, random, place);
            else if (rule != null) rule.Apply(structure, random);
        }

        private RoomStructureRule Pick(RandomStream random)
        {
            if (_choices.Length == 0) return null;
            return random.PickWeighted(_choices, choice => choice.Rule != null ? choice.Weight : 0f).Rule;
        }
    }
}
