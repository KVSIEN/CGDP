using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Fills the air of the rooms a faction holds as its design says (FactionDesign › Ambient
    // Effects): one particle system per layer of its profile, emitted over the room's own floor
    // (AmbientEmitterMesh), as many particles as the floor's area, the layer's share and the
    // room's design strength give (fewer toward the frontier). A Burst layer instead gets a few
    // spots under the ceiling, one for every handful of particles it would hold. Each room draws
    // from its own branch of the level's seed, so its air never moves another random roll. A room
    // without a design, or whose design has no effects, gets none. Every room's effects sit under
    // one object, handed to the RoomCuller so they hide with the room.
    public class AmbientEffectsBuilder
    {
        // Particles a Burst layer counts for one spot, and the most spots a room gets.
        private const int ParticlesPerBurstSpot = 20;
        private const int MaxBurstSpots = 6;
        // How far under the top of the walls a burst spot hangs.
        private const float BurstBelowCeiling = 0.3f;

        private readonly LevelBuildSettings _settings;
        private readonly GeneratedAssets _assets;
        private readonly Seed _seed;
        private readonly Dictionary<int, GameObject> _rooms = new();

        public AmbientEffectsBuilder(LevelBuildSettings settings, GeneratedAssets assets, Seed seed)
        {
            _settings = settings;
            _assets   = assets;
            _seed     = seed;
        }

        // Each room's effects, by room id, for the RoomCuller.
        public IReadOnlyDictionary<int, GameObject> Rooms => _rooms;

        // `layout` is one deck's view, built under `parent` at that deck's height.
        public void Build(LevelLayout layout, Transform parent)
        {
            if (_settings.AmbientEffectMaterial == null) return;

            GameObject effects = null;
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                FactionStyle style = _settings.StyleFor(room);
                AmbientEffectsProfile profile = style.AmbientEffects;
                if (profile == null || profile.Layers.Count == 0) continue;

                if (effects == null)
                {
                    effects = new GameObject("AmbientEffects");
                    effects.transform.SetParent(parent, false);
                }
                GameObject built = FillRoom(layout, room, profile, style.Strength, effects.transform);
                if (built != null) _rooms[room.Node.Id] = built;
            }
        }

        private GameObject FillRoom(LevelLayout layout, LevelRoom room, AmbientEffectsProfile profile, float strength, Transform parent)
        {
            var floors = new List<Vector3>(room.Footprint.Tiles.Count);
            foreach (Vector2Int tile in room.Footprint.Tiles) floors.Add(layout.TileToFloor(tile));
            float area = floors.Count * layout.TileSize * layout.TileSize;
            float? ceiling = room.Outdoors ? (float?)null : room.WallHeight;

            Seed roomSeed = _seed.Derive(room.Node.Id);
            GameObject group = null;
            for (int i = 0; i < profile.Layers.Count; i++)
            {
                AmbientEffectLayer layer = profile.Layers[i];
                int count = profile.CountFor(layer, area, strength);
                if (count <= 0) continue;

                if (group == null)
                {
                    group = new GameObject($"Effects {room.Node.Id}");
                    group.transform.SetParent(parent, false);
                }
                Seed layerSeed = roomSeed.Derive(i);
                if (layer.Motion == AmbientMotion.Burst) AddBurstSpots(layout, room, layer, count, layerSeed, group.transform);
                else AddVolume(layout, floors, ceiling, layer, count, layerSeed, group.transform);
            }
            return group;
        }

        private void AddVolume(LevelLayout layout, List<Vector3> floors, float? ceiling, AmbientEffectLayer layer, int count,
                               Seed seed, Transform parent)
        {
            Mesh emitter = AmbientEmitterMesh.Build(floors, layout.TileSize, layer.LowestHeight, layer.HighestHeight, ceiling, seed.Stream());
            if (emitter == null) return;
            _assets.Track(emitter);

            var host = new GameObject(layer.Name);
            host.transform.SetParent(parent, false);
            AmbientParticles.AddVolume(host, layer, emitter, count, SeedOf(seed), _settings.AmbientEffectMaterial);
        }

        // Spots under the ceiling over random floor tiles. Over a room open to the sky they hang at the
        // layer's highest height instead.
        private void AddBurstSpots(LevelLayout layout, LevelRoom room, AmbientEffectLayer layer, int count, Seed seed, Transform parent)
        {
            IReadOnlyList<Vector2Int> tiles = room.Footprint.Tiles;
            int spots = Mathf.Clamp(Mathf.CeilToInt(count / (float)ParticlesPerBurstSpot), 1, MaxBurstSpots);
            RandomStream random = seed.Stream();
            for (int i = 0; i < spots; i++)
            {
                Vector3 floor = layout.TileToFloor(tiles[random.Range(0, tiles.Count)]);
                float height = room.Outdoors ? floor.y + layer.HighestHeight : room.WallHeight - BurstBelowCeiling;
                if (height <= floor.y) continue;

                var host = new GameObject($"{layer.Name} {i}");
                host.transform.SetParent(parent, false);
                host.transform.localPosition = new Vector3(floor.x, height, floor.z);
                AmbientParticles.AddBurstSpot(host, layer, SeedOf(seed.Derive(i)), _settings.AmbientEffectMaterial);
            }
        }

        private static uint SeedOf(Seed seed) => unchecked((uint)seed.Value);
    }
}
