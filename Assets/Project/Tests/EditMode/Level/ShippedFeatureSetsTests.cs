using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // Every feature a shipped world lists (FeatureSet) stands in that world: built out on its own,
    // in place of the set, on the sites its world's builders hand out, it puts something up in a
    // few seeds. A feature too large for its world's sites, or listed under a kind of site the
    // world never hands out, would never be seen.
    public class ShippedFeatureSetsTests
    {
        private const string Data = "Assets/Project/Data/Level/";
        private const int Seeds = 8;

        private readonly List<Object> _made = new();

        [TearDown]
        public void DestroyMade()
        {
            foreach (Object made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        private static FieldInfo Field(System.Type type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null) return field;
            }
            return null;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Data + path);
            Assert.IsNotNull(asset, path);
            return asset;
        }

        // A world: its outside, the rules in it that read the set, and a room to build it in.
        private readonly struct World
        {
            public World(string set, string outside, Vector2Int size, float height, params string[] readers)
            {
                Set = set;
                Outside = outside;
                Size = size;
                Height = height;
                Readers = readers;
            }

            public string Set { get; }
            public string Outside { get; }
            public Vector2Int Size { get; }
            public float Height { get; }
            public string[] Readers { get; }
        }

        private static readonly World[] Worlds =
        {
            new("Worlds/Features/BioHighlandsFeatureSet.asset", "Structure/BioHighlandsStructureRule.asset", new Vector2Int(36, 24), 14f,
                "Structure/BioHighlandsStructureRule.asset"),
            // A wide highland too: its paths cross gullies a bridge spans far more often.
            new("Worlds/Features/BioHighlandsFeatureSet.asset", "Structure/BioHighlandsStructureRule.asset", new Vector2Int(48, 36), 14f,
                "Structure/BioHighlandsStructureRule.asset"),
            new("Worlds/Features/BioDepthsFeatureSet.asset", "Structure/BioCaveStructureRule.asset", new Vector2Int(30, 24), 6f,
                "Structure/BioCaveOpenGroundStructureRule.asset", "Structure/BioCaveWaysInStructureRule.asset"),
            new("Worlds/Features/BioDepthsFeatureSet.asset", "Structure/BioCryptBuildingStructureRule.asset", new Vector2Int(30, 24), 6f,
                "Structure/BioCryptBuildingStructureRule.asset"),
            new("Worlds/Features/TechShrineFeatureSet.asset", "Structure/TechShrineOutsideStructureRule.asset", new Vector2Int(26, 26), 8f,
                "Structure/TechShrineGroundsStructureRule.asset", "Structure/TechShrineOpenGroundStructureRule.asset"),
            new("Worlds/Features/TechCityFeatureSet.asset", "Structure/TechCityPlazaStructureRule.asset", new Vector2Int(30, 24), 10f,
                "Structure/TechCityLaneOpenGroundStructureRule.asset", "Structure/TechCityOpenGroundStructureRule.asset", "Structure/TechCityWaysInStructureRule.asset",
                "Structure/TechCityFrontagesStructureRule.asset"),
            // A wide plaza too: a small one's ways in climb onto its raised lane with no stair, so nothing lines them.
            new("Worlds/Features/TechCityFeatureSet.asset", "Structure/TechCityPlazaStructureRule.asset", new Vector2Int(36, 36), 10f,
                "Structure/TechCityLaneOpenGroundStructureRule.asset", "Structure/TechCityOpenGroundStructureRule.asset", "Structure/TechCityWaysInStructureRule.asset",
                "Structure/TechCityFrontagesStructureRule.asset"),
            new("Worlds/Features/VoidCityFeatureSet.asset", "Structure/VoidCityStreetsStructureRule.asset", new Vector2Int(36, 36), 12f,
                "Structure/VoidCityStreetsStructureRule.asset"),
            new("Worlds/Features/VoidTownFeatureSet.asset", "Structure/VoidTownStreetsStructureRule.asset", new Vector2Int(36, 36), 8f,
                "Structure/VoidTownStreetsStructureRule.asset"),
        };

        // A world with several outsides (BIO's depths: caves, and crypts) lists them once each
        // with the same set; a feature need only stand in one of them.
        [Test]
        public void EveryFeatureOfEveryShippedWorldStandsInIt()
        {
            var never = new List<string>();
            var checkedSets = new HashSet<string>();
            foreach (World world in Worlds)
            {
                if (!checkedSets.Add(world.Set)) continue;
                var set = Load<FeatureSet>(world.Set);
                var slots = (SlotFeatures[])Field(typeof(FeatureSet), "_slots").GetValue(set);
                Assert.IsNotEmpty(slots, world.Set);
                foreach (SlotFeatures slot in slots)
                    foreach (FeatureChoice choice in slot.Features)
                        if (!StandsInAny(world.Set, set, slot.Slot, choice.Feature))
                            never.Add($"{choice.Feature.name} ({slot.Slot}) in {world.Set}");
            }
            Assert.IsEmpty(never, "never stood: " + string.Join(", ", never));
        }

        private bool StandsInAny(string setPath, FeatureSet set, SiteSlot slot, WorldFeature feature)
        {
            foreach (World world in Worlds)
            {
                if (world.Set != setPath) continue;
                var outside = Load<RoomStructureRule>(world.Outside);
                var readers = new List<RoomStructureRule>();
                foreach (string reader in world.Readers) readers.Add(Load<RoomStructureRule>(reader));
                if (Stands(world, outside, readers, set, slot, feature)) return true;
            }
            return false;
        }

        // Whether the world, built with `feature` alone on its `slot` sites, builds more than with
        // nothing on them in any of a few seeds. The readers get their set back afterwards.
        private bool Stands(World world, RoomStructureRule outside, List<RoomStructureRule> readers, FeatureSet shipped, SiteSlot slot, WorldFeature feature)
        {
            FeatureSet alone = Only(slot, feature), none = Only(slot, null);
            try
            {
                for (int seed = 1; seed <= Seeds; seed++)
                    if (Built(world, outside, readers, alone, seed) > Built(world, outside, readers, none, seed)) return true;
                return false;
            }
            finally
            {
                foreach (RoomStructureRule reader in readers) Field(reader.GetType(), "_features").SetValue(reader, shipped);
            }
        }

        private int Built(World world, RoomStructureRule outside, List<RoomStructureRule> readers, FeatureSet set, int seed)
        {
            foreach (RoomStructureRule reader in readers) Field(reader.GetType(), "_features").SetValue(reader, set);
            Vector2Int[] doors = { new(0, world.Size.y / 2), new(world.Size.x - 1, world.Size.y / 3) };
            RoomStructure room = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(Vector2Int.zero, world.Size)), world.Height, doors);
            room.AllowLevels(RoomElevation.AnyLowest, RoomElevation.AnyHighest);
            room.SetArrival(doors[0]);
            room.AssignZones();
            outside.Apply(room, new RandomStream(new Seed((ulong)seed)));
            return room.Fixtures.Count + room.Partitions.Count + room.Pillars.Count + room.Spaces.Count + room.Elevations.Count + room.LedgeLadders.Count
                 + room.Overpasses.Count;
        }

        private FeatureSet Only(SiteSlot slot, WorldFeature feature)
        {
            var set = ScriptableObject.CreateInstance<FeatureSet>();
            _made.Add(set);
            var features = feature != null ? new[] { new FeatureChoice { Feature = feature, Weight = 1f } } : System.Array.Empty<FeatureChoice>();
            Field(typeof(FeatureSet), "_slots").SetValue(set, new[] { new SlotFeatures { Slot = slot, Features = features } });
            return set;
        }
    }
}
