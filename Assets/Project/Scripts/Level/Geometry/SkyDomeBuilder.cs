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
    // VOID's dark sky) gets that world's colours, and a world whose atmosphere breaks its rim
    // (Atmosphere › Rim Fracture: BIO's highlands) shows shards of hull through the lowest band
    // (SkyRimPattern). One texture and material serve every dome of one sky.
    public class SkyDomeBuilder
    {
        private const int Segments = 48, Rings = 10, GradientSteps = 32;
        // The texture of a broken sky: once round the dome, and up it.
        private const int FracturedWidth = 512, FracturedHeight = 128;

        // Everything that makes one sky look as it does.
        private readonly struct Sky
        {
            public Sky(Color horizon, Color zenith, float fracture, Color hull, Color seam)
            {
                Horizon  = horizon;
                Zenith   = zenith;
                Fracture = fracture;
                Hull     = hull;
                Seam     = seam;
            }

            public Color Horizon  { get; }
            public Color Zenith   { get; }
            public float Fracture { get; }
            public Color Hull     { get; }
            public Color Seam     { get; }
        }

        private readonly LevelBuildSettings _settings;
        private readonly GeneratedAssets _assets;

        public SkyDomeBuilder(LevelBuildSettings settings, GeneratedAssets assets)
        {
            _settings = settings;
            _assets   = assets;
        }

        // `shells`: given, each dome joins its room's shell (RoomShells), closing the room overhead where it covers it.
        public void Build(LevelLayout layout, Transform parent, RoomShells shells = null)
        {
            var skies = new Dictionary<Sky, Material>();
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (!layout.IsOpenToTheSky(room)) continue;
                Sky look = SkyOf(room);
                if (!skies.TryGetValue(look, out Material sky)) skies[look] = sky = MakeSkyMaterial(look);
                MeshRenderer dome = BuildDome(layout, room, sky, parent);
                if (shells == null) continue;
                shells.Add(room.Node.Id, dome);
                if (ClosesOver(room)) shells.CloseOver(room);
            }
        }

        // The dome rises from the walls round the room's bounds: nothing shows over its walls when its
        // floor fills them (an L-shaped room's notch, under the dome, could hold a taller neighbour)
        // and it stands alone, not in an area whose open thresholds run out from under it.
        private static bool ClosesOver(LevelRoom room)
        {
            RectInt bounds = room.Footprint.Bounds;
            return room.Area == null && room.Footprint.Count == bounds.width * bounds.height;
        }

        private MeshRenderer BuildDome(LevelLayout layout, LevelRoom room, Material sky, Transform parent)
        {
            RectInt bounds = room.Footprint.Bounds;
            float tile = layout.TileSize;
            var shape = new SkyDomeShape(new Vector2(bounds.width, bounds.height) * tile, _settings.SkyDomeHeight, Segments, Rings);

            var uvs = new Vector2[shape.Vertices.Length];
            for (int i = 0; i < uvs.Length; i++) uvs[i] = new Vector2(shape.Around[i], shape.Elevation[i]);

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
            return renderer;
        }

        // The room's world's sky, or the build settings'; broken at the rim where the world says.
        private Sky SkyOf(LevelRoom room)
        {
            AtmosphereProfile atmosphere = room.Form != null ? room.Form.Atmosphere : null;
            (Color horizon, Color zenith) = atmosphere != null && atmosphere.OwnSky
                ? (atmosphere.SkyHorizon, atmosphere.SkyZenith)
                : (_settings.SkyHorizon, _settings.SkyZenith);
            return atmosphere != null && atmosphere.RimFracture > 0f
                ? new Sky(horizon, zenith, atmosphere.RimFracture, atmosphere.HullColor, atmosphere.SeamColor)
                : new Sky(horizon, zenith, 0f, Color.clear, Color.clear);
        }

        // The settings' sky material with the sky as its texture: the dome's uv is (around,
        // elevation), so a gradient (or a broken rim) needs no special shader.
        private Material MakeSkyMaterial(Sky sky)
        {
            Texture2D texture = sky.Fracture > 0f ? Fractured(sky) : Gradient(sky);
            _assets.Track(texture);

            var material = _assets.Track(new Material(_settings.SkyDomeMaterial) { name = "SkyDome (gradient)" });
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            return material;
        }

        // One column, horizon to zenith.
        private static Texture2D Gradient(Sky sky)
        {
            var gradient = new Texture2D(1, GradientSteps, TextureFormat.RGBA32, false)
            {
                name = "SkyDomeGradient",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            for (int y = 0; y < GradientSteps; y++) gradient.SetPixel(0, y, SkyAt(sky, (float)y / (GradientSteps - 1)));
            gradient.Apply(false, true);
            return gradient;
        }

        // Once round the dome: the gradient, broken into shards at the rim.
        private static Texture2D Fractured(Sky sky)
        {
            var texture = new Texture2D(FracturedWidth, FracturedHeight, TextureFormat.RGBA32, false)
            {
                name = "SkyDomeFractured",
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pattern = new SkyRimPattern(sky.Fracture, seed: 1);
            var pixels = new Color[FracturedWidth * FracturedHeight];
            for (int y = 0; y < FracturedHeight; y++)
            {
                float elevation = (float)y / (FracturedHeight - 1);
                Color own = SkyAt(sky, elevation);
                for (int x = 0; x < FracturedWidth; x++)
                    pixels[y * FracturedWidth + x] = pattern.ColourAt((x + 0.5f) / FracturedWidth, elevation, own, sky.Hull, sky.Seam);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        // Eased, so the haze hugs the horizon and the zenith takes over quickly.
        private static Color SkyAt(Sky sky, float elevation) => Color.Lerp(sky.Horizon, sky.Zenith, Mathf.Sqrt(elevation));
    }
}
