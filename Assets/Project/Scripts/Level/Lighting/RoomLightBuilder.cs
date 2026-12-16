using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Lights the rooms a faction holds as its design says (FactionDesign › Lighting): downlights
    // under the ceiling, each a spot whose cone throws a pool of the profile's radius on the floor
    // below, enough of them to cover the Light leaning's share of the floor (RoomLightPlanner).
    // Spots rather than point lights, so the light stays on the room's floor instead of shining
    // through its walls. Each room draws from its own layer of the level's lighting seed, so the
    // lights never move another random roll; a room without a design, or whose design has no
    // lighting, gets none. Which lights are faulty (FaultyLight) draws from a branch of the room's
    // own, so faults never move where the lights hang or how bright they are.
    public class RoomLightBuilder
    {
        // The drop a profile's intensity is given for.
        private const float ReferenceDrop = 4f;
        // Floor closer than this under the lights (a high platform) gets no light over it.
        private const float LowestDrop = 1.5f;
        // Tiles between the fixtures down a building's hall.
        private const int HallLightSpacing = 3;

        private readonly LevelBuildSettings _settings;
        private readonly Seed _seed;
        private readonly Dictionary<int, List<Light>> _fixtures = new();

        // Every light built, by room id, so RoomCuller can switch a room's lights off with its shell.
        public IReadOnlyDictionary<int, List<Light>> Fixtures => _fixtures;

        public RoomLightBuilder(LevelBuildSettings settings, Seed seed)
        {
            _settings = settings;
            _seed     = seed;
        }

        // `layout` is one deck's view, built under `parent` at that deck's height.
        public void Build(LevelLayout layout, Transform parent)
        {
            GameObject lights = null;
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                FactionStyle style = _settings.StyleFor(room);
                RoomLightingProfile profile = style.Lighting;
                RoomLightingProfile inside = room.Form != null && room.Structure != null && room.Structure.HasRoofs ? room.Form.BuildingLighting : null;
                bool downlit = profile != null && style.LitShare > 0f;
                if (!downlit && inside == null) continue;

                if (lights == null)
                {
                    lights = new GameObject("RoomLights");
                    lights.transform.SetParent(parent, false);
                }
                if (downlit) LightRoom(layout, room, profile, style.LitShare, inside != null, lights.transform);
                if (inside != null) LightBuildings(layout, room, inside, lights.transform);
            }
        }

        private void LightRoom(LevelLayout layout, LevelRoom room, RoomLightingProfile profile, float litShare, bool buildingsLitApart, Transform parent)
        {
            var candidates = new List<Vector2Int>();
            // Under a building's roof its own lights do the work (LightBuildings).
            foreach (Vector2Int tile in room.Footprint.Tiles)
                if (!(buildingsLitApart && room.Structure.IsInRoofedSpace(tile)) && HangAt(room, tile, profile) - layout.TileToFloor(tile).y >= LowestDrop) candidates.Add(tile);

            RandomStream random = _seed.Derive(room.Node.Id).Stream();
            int count = RoomLightPlanner.CountFor(room.Footprint.Tiles.Count, litShare, profile.PoolRadius);
            List<Vector2Int> spots = RoomLightPlanner.Pick(candidates, count, profile.Arrangement, profile.PoolRadius * 2f, random);
            if (spots.Count == 0) return;

            var group = new GameObject($"Lights {room.Node.Id}");
            group.transform.SetParent(parent, false);
            Seed faults = _seed.Derive(room.Node.Id).Derive("faults");
            for (int i = 0; i < spots.Count; i++)
            {
                Light light = AddLight(layout, spots[i], HangAt(room, spots[i], profile), profile.PoolRadius, profile, random, group.transform);
                Track(room.Node.Id, light);
                MaybeFault(light, profile, faults.Derive(i).Stream());
            }
        }

        // The inside of a world's buildings (WorldForm › Building Lighting): a fixture under each room's
        // roof, its pool wide enough for the room, and a row of them down a hall a few tiles apart, the
        // rhythm of a corridor's ceiling lights with now and then one that fails (profile › Faults).
        // Drawn from a layer of the room's own, apart from its downlights.
        private void LightBuildings(LevelLayout layout, LevelRoom room, RoomLightingProfile profile, Transform parent)
        {
            RoomStructure structure = room.Structure;
            RandomStream random = _seed.Derive(room.Node.Id).Derive("buildings").Stream();
            Seed faults = _seed.Derive(room.Node.Id).Derive("building faults");
            var group = new GameObject($"Building lights {room.Node.Id}");
            group.transform.SetParent(parent, false);

            int index = 0;
            foreach (StructureSpace space in structure.Spaces)
            {
                if (!space.Roofed || !structure.TryZoneBounds(space.Tile, out RectInt bounds)) continue;

                bool hall = space.Name == "Hall" && Mathf.Max(bounds.width, bounds.height) >= HallLightSpacing * 2;
                bool alongX = bounds.width >= bounds.height;
                int length = alongX ? bounds.width : bounds.height;
                int fixtures = hall ? length / HallLightSpacing : 1;
                float pool = hall ? profile.PoolRadius : Mathf.Max(profile.PoolRadius, Mathf.Max(bounds.width, bounds.height) * 0.4f);
                for (int i = 0; i < fixtures; i++)
                {
                    // Spread along the hall's middle line, one to each stretch of it.
                    float along = hall ? (i + 0.5f) * length / fixtures : length * 0.5f;
                    Vector2Int tile = alongX
                        ? new Vector2Int(bounds.xMin + Mathf.Min(Mathf.FloorToInt(along), bounds.width - 1), bounds.yMin + bounds.height / 2)
                        : new Vector2Int(bounds.xMin + bounds.width / 2, bounds.yMin + Mathf.Min(Mathf.FloorToInt(along), bounds.height - 1));
                    float hang = structure.RoofHeight(tile) - profile.HangBelowCeiling;
                    if (hang - layout.TileToFloor(tile).y < LowestDrop) continue;

                    Light light = AddLight(layout, tile, hang, pool, profile, random, group.transform);
                    Track(room.Node.Id, light);
                    MaybeFault(light, profile, faults.Derive(index++).Stream());
                }
            }
        }

        private void Track(int room, Light light)
        {
            if (!_fixtures.TryGetValue(room, out List<Light> lights)) _fixtures[room] = lights = new List<Light>();
            lights.Add(light);
        }

        // Lights hang under the ceiling over their tile: a building's own low roof in a tall open room.
        private static float HangAt(LevelRoom room, Vector2Int tile, RoomLightingProfile profile) =>
            (room.Structure != null ? room.Structure.RoofHeight(tile) : room.WallHeight) - profile.HangBelowCeiling;

        // `random`: the light's own stream, so whether it is faulty never moves another light's draws.
        private static void MaybeFault(Light light, RoomLightingProfile profile, RandomStream random)
        {
            if (profile.FaultyShare <= 0f || !random.Chance(profile.FaultyShare)) return;
            light.gameObject.AddComponent<FaultyLight>().Begin(new LightFault(random, profile.MinSteady, profile.MaxSteady));
        }

        private static Light AddLight(LevelLayout layout, Vector2Int tile, float hang, float poolTiles, RoomLightingProfile profile,
                                     RandomStream random, Transform parent)
        {
            Vector3 floor = layout.TileToFloor(tile);
            float drop = hang - floor.y;
            float poolRadius = poolTiles * layout.TileSize;
            float halfAngle = Mathf.Atan2(poolRadius, drop) * Mathf.Rad2Deg;
            float variation = profile.IntensityVariation > 0f ? random.Range(-profile.IntensityVariation, profile.IntensityVariation) : 0f;

            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(floor.x, hang, floor.z);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var light = go.AddComponent<Light>();
            light.type           = LightType.Spot;
            light.color          = profile.Color;
            light.spotAngle      = Mathf.Clamp(halfAngle * 2f, 1f, 170f);
            light.innerSpotAngle = light.spotAngle * (1f - profile.EdgeSoftness);
            // Reaches the floor at the pool's edge, and not much past it.
            light.range          = Mathf.Sqrt(drop * drop + poolRadius * poolRadius) * 1.1f;
            light.intensity      = profile.Intensity * (1f + variation) * (drop * drop) / (ReferenceDrop * ReferenceDrop);
            light.shadows        = profile.Shadows ? LightShadows.Hard : LightShadows.None;
            return light;
        }
    }
}
