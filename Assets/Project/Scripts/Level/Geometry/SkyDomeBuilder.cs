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
    // (SkyRimPattern). A world with a vista (Atmosphere › Vista) shows it in front of its sky: the
    // sea and far layers beyond the room, drawn by the sky vista shader (VistaMaterials). One
    // texture serves every dome of one sky, and one material every dome of one sky and vista.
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
        private readonly VistaMaterials _vistas;
        private readonly Dictionary<Sky, Texture2D> _textures = new();
        private readonly Dictionary<Sky, Material> _plain = new();
        // The vistas already checked on this deck (Check), so each problem is reported once.
        private readonly HashSet<VistaProfile> _checked = new();
        // The middle of the deck's rooms, in the world, at its floor: what vistas are centred on;
        // and how far from it, in metres, the farthest room corner lies.
        private Vector3 _middle;
        private float _reach;

        // `vistas`: the level's vista materials, shared by every deck (null: no vista is drawn).
        public SkyDomeBuilder(LevelBuildSettings settings, GeneratedAssets assets, VistaMaterials vistas = null)
        {
            _settings = settings;
            _assets   = assets;
            _vistas   = vistas;
        }

        // `shells`: given, each dome joins its room's shell (RoomShells), closing the room overhead where it covers it.
        public void Build(LevelLayout layout, Transform parent, RoomShells shells = null)
        {
            MeasureRooms(layout, parent);
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (!layout.IsOpenToTheSky(room)) continue;
                MeshRenderer dome = BuildDome(layout, room, MaterialOf(layout, room), parent);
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

        private void MeasureRooms(LevelLayout layout, Transform parent)
        {
            bool any = false;
            var box = new Rect();
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                RectInt b = room.Footprint.Bounds;
                var r = Rect.MinMaxRect(b.xMin, b.yMin, b.xMax, b.yMax);
                box = any ? Rect.MinMaxRect(Mathf.Min(box.xMin, r.xMin), Mathf.Min(box.yMin, r.yMin), Mathf.Max(box.xMax, r.xMax), Mathf.Max(box.yMax, r.yMax)) : r;
                any = true;
            }
            _middle = parent.TransformPoint(new Vector3(box.center.x, 0f, box.center.y) * layout.TileSize);
            _reach  = box.size.magnitude * 0.5f * layout.TileSize;
        }

        // The room's sky alone, or with its world's vista in front of it (all of a vista's domes on
        // one deck share the middle of its rooms, so their view runs on unbroken).
        private Material MaterialOf(LevelLayout layout, LevelRoom room)
        {
            Sky look = SkyOf(room);
            VistaProfile vista = room.Form != null && room.Form.Atmosphere != null ? room.Form.Atmosphere.Vista : null;
            if (vista == null) return PlainMaterial(look);
            if (_checked.Add(vista)) Check(layout, vista);
            return _vistas != null ? _vistas.For(SkyTexture(look), vista, _middle, look.Horizon) : PlainMaterial(look);
        }

        // What would keep a vista from showing as set: no material to draw it, or a layer nearer
        // the middle than a room's far corner (from beyond its ring, a layer isn't drawn).
        private void Check(LevelLayout layout, VistaProfile vista)
        {
            if (_vistas == null)
            {
                layout.Warnings.Add($"{vista.name} is not drawn: Level Build Settings › Sky Vista Material is empty.");
                return;
            }
            foreach (VistaLayer layer in vista.DrawnLayers())
                if (layer.Distance <= _reach)
                    layout.Warnings.Add($"{vista.name} › {layer.Name} stands {layer.Distance:0} m out, inside the level ({_reach:0} m from its middle): it vanishes from rooms beyond it.");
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
        private Material PlainMaterial(Sky sky)
        {
            if (_plain.TryGetValue(sky, out Material made)) return made;

            var material = _assets.Track(new Material(_settings.SkyDomeMaterial) { name = "SkyDome (gradient)" });
            material.SetTexture("_BaseMap", SkyTexture(sky));
            material.SetColor("_BaseColor", Color.white);
            return _plain[sky] = material;
        }

        private Texture2D SkyTexture(Sky sky)
        {
            if (!_textures.TryGetValue(sky, out Texture2D texture))
                _textures[sky] = texture = _assets.Track(sky.Fracture > 0f ? Fractured(sky) : Gradient(sky));
            return texture;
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
                {
                    float around = (x + 0.5f) / FracturedWidth;
                    Color colour = pattern.ColourAt(around, elevation, own, sky.Hull, sky.Seam);
                    // Alpha marks the projection (1) from the ship (0): a vista shows only through the projection.
                    colour.a = pattern.ShowsShip(around, elevation) ? 0f : 1f;
                    pixels[y * FracturedWidth + x] = colour;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        // Eased, so the haze hugs the horizon and the zenith takes over quickly. Opaque: all projection.
        private static Color SkyAt(Sky sky, float elevation)
        {
            Color colour = Color.Lerp(sky.Horizon, sky.Zenith, Mathf.Sqrt(elevation));
            colour.a = 1f;
            return colour;
        }
    }
}
