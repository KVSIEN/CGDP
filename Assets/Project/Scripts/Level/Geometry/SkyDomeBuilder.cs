using System.Collections.Generic;
using UnityEngine;
using CGD.Core;
using Unity.AI.Navigation;

namespace CGD.Level
{
    // Puts a simulated sky over every open-air room (RoomFunction.OpenCeiling: parks, towns):
    // a dome rising from the room's wall height, shaded from a pale horizon to a deeper zenith,
    // as on the habitat decks of a colony ship. It is only to be seen: no collider, no shadows,
    // and out of the NavMesh. A room of a world with a sky of its own (World Form › Atmosphere:
    // VOID's dark sky) gets that world's colours; one gradient texture and material serve every
    // dome of one sky.
    public class SkyDomeBuilder
    {
        private const int Segments = 48, Rings = 10, GradientSteps = 32;

        private readonly LevelBuildSettings _settings;
        private readonly GeneratedAssets _assets;

        public SkyDomeBuilder(LevelBuildSettings settings, GeneratedAssets assets)
        {
            _settings = settings;
            _assets   = assets;
        }

        public void Build(LevelLayout layout, Transform parent)
        {
            var skies = new Dictionary<(Color, Color), Material>();
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (!layout.IsOpenToTheSky(room)) continue;
                (Color, Color) colours = SkyOf(room);
                if (!skies.TryGetValue(colours, out Material sky)) skies[colours] = sky = MakeSkyMaterial(colours.Item1, colours.Item2);
                BuildDome(layout, room, sky, parent);
            }
        }

        private void BuildDome(LevelLayout layout, LevelRoom room, Material sky, Transform parent)
        {
            RectInt bounds = room.Footprint.Bounds;
            float tile = layout.TileSize;
            var shape = new SkyDomeShape(new Vector2(bounds.width, bounds.height) * tile, _settings.SkyDomeHeight, Segments, Rings);

            var uvs = new Vector2[shape.Vertices.Length];
            for (int i = 0; i < uvs.Length; i++) uvs[i] = new Vector2(0.5f, shape.Elevation[i]);

            var mesh = new Mesh { name = $"SkyDome #{room.Node.Id}", vertices = shape.Vertices, triangles = shape.Triangles, uv = uvs };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _assets.Track(mesh);

            var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = _settings.CeilingLayer;
            go.isStatic = true;
            go.transform.SetParent(parent, false);
            // The rim sits on top of the room's walls, over the middle of its bounds.
            go.transform.localPosition = new Vector3((bounds.xMin + bounds.width * 0.5f) * tile, room.WallHeight, (bounds.yMin + bounds.height * 0.5f) * tile);

            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial    = sky;
            EffectParts.NoShadows(renderer);
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        }

        // Horizon and zenith: the room's world's, or the build settings'.
        private (Color, Color) SkyOf(LevelRoom room)
        {
            AtmosphereProfile atmosphere = room.Form != null ? room.Form.Atmosphere : null;
            return atmosphere != null && atmosphere.OwnSky
                ? (atmosphere.SkyHorizon, atmosphere.SkyZenith)
                : (_settings.SkyHorizon, _settings.SkyZenith);
        }

        // The settings' sky material with a horizon-to-zenith gradient as its texture: the dome's
        // uv.y is its elevation, so the gradient needs no special shader.
        private Material MakeSkyMaterial(Color horizon, Color zenith)
        {
            var gradient = new Texture2D(1, GradientSteps, TextureFormat.RGBA32, false)
            {
                name = "SkyDomeGradient",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            for (int y = 0; y < GradientSteps; y++)
            {
                // Eased, so the haze hugs the horizon and the zenith takes over quickly.
                float t = Mathf.Sqrt((float)y / (GradientSteps - 1));
                gradient.SetPixel(0, y, Color.Lerp(horizon, zenith, t));
            }
            gradient.Apply(false, true);
            _assets.Track(gradient);

            var material = _assets.Track(new Material(_settings.SkyDomeMaterial) { name = "SkyDome (gradient)" });
            material.SetTexture("_BaseMap", gradient);
            material.SetColor("_BaseColor", Color.white);
            return material;
        }
    }
}
