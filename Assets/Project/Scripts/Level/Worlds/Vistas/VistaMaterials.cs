using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Makes the sky dome materials that show a vista (CGD/Level/Sky Vista) for one level, and keeps
    // them: every dome under one sky, with one vista, on one deck shares a material, which is what
    // keeps the view continuous from room to room (the layers are centred on the middle of the
    // deck's rooms, the sea at the deck's height). Each layer's generated ridgeline and the generated ripples are made once.
    // Everything made here goes into the level's GeneratedAssets and is freed with it.
    public sealed class VistaMaterials
    {
        private const int WaveSize = 64;

        private static readonly int BaseMap      = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColor    = Shader.PropertyToID("_BaseColor");
        private static readonly int Origin       = Shader.PropertyToID("_VistaOrigin");
        private static readonly int HazeColor    = Shader.PropertyToID("_HazeColor");
        private static readonly int HazeDensity  = Shader.PropertyToID("_HazeDensity");
        private static readonly int SeaOn        = Shader.PropertyToID("_SeaOn");
        private static readonly int SeaColor     = Shader.PropertyToID("_SeaColor");
        private static readonly int SeaShine     = Shader.PropertyToID("_SeaShine");
        private static readonly int WaveMap      = Shader.PropertyToID("_WaveMap");
        private static readonly int WaveShape    = Shader.PropertyToID("_WaveShape");
        private static readonly int[] LayerMaps   = Ids("_Layer{0}Map");
        private static readonly int[] LayerColors = Ids("_Layer{0}Color");
        private static readonly int[] LayerShapes = Ids("_Layer{0}Shape");

        private readonly Material _template;
        private readonly GeneratedAssets _assets;
        private readonly Dictionary<(Texture Sky, VistaProfile Vista, Vector3 Origin), Material> _materials = new();
        private readonly Dictionary<VistaLayer, Texture2D> _ridges = new();
        private Texture2D _waves;

        // `template`: a material with the sky vista shader (Level Build Settings › Sky Vista Material).
        public VistaMaterials(Material template, GeneratedAssets assets)
        {
            _template = template;
            _assets   = assets;
        }

        // The material for a dome showing `sky` (its gradient or broken rim, round the dome) with
        // `vista` beyond it. `middle`: what the vista is centred on, in the world, at the deck's
        // floor (the middle of the deck's rooms); `skyHorizon`: the sky's colour at the horizon,
        // which the haze takes by default.
        public Material For(Texture sky, VistaProfile vista, Vector3 middle, Color skyHorizon)
        {
            Vector3 origin = middle + Vector3.up * vista.SeaLevel;
            if (_materials.TryGetValue((sky, vista, origin), out Material made)) return made;

            var material = _assets.Track(new Material(_template) { name = $"SkyVista ({vista.name})" });
            material.SetTexture(BaseMap, sky);
            material.SetColor(BaseColor, Color.white);
            material.SetVector(Origin, origin);
            SetHaze(material, vista, skyHorizon);
            SetSea(material, vista);
            SetLayers(material, vista);
            return _materials[(sky, vista, origin)] = material;
        }

        private static void SetHaze(Material material, VistaProfile vista, Color skyHorizon)
        {
            material.SetColor(HazeColor, vista.HazeOver(skyHorizon));
            // Half hidden at HazeDistance: 1 - e^(-density * distance) = 0.5.
            material.SetFloat(HazeDensity, Mathf.Log(2f) / vista.HazeDistance);
        }

        private void SetSea(Material material, VistaProfile vista)
        {
            material.SetFloat(SeaOn, vista.Sea ? 1f : 0f);
            material.SetColor(SeaColor, vista.SeaColor);
            material.SetColor(SeaShine, vista.SeaShine);
            material.SetTexture(WaveMap, vista.Waves != null ? vista.Waves : Waves());
            material.SetVector(WaveShape, new Vector4(1f / vista.WaveScale, vista.WaveSpeed / vista.WaveScale, vista.WaveStrength, 0f));
        }

        // Slot 0 the nearest; an unused slot is fully clear (alpha 0) and skipped by the shader.
        private void SetLayers(Material material, VistaProfile vista)
        {
            List<VistaLayer> layers = vista.DrawnLayers();
            for (int i = 0; i < VistaProfile.MaxLayers; i++)
            {
                if (i >= layers.Count)
                {
                    material.SetColor(LayerColors[i], Color.clear);
                    continue;
                }
                VistaLayer layer = layers[i];
                material.SetTexture(LayerMaps[i], layer.Silhouette != null ? layer.Silhouette : Ridge(layer));
                material.SetColor(LayerColors[i], layer.Color);
                material.SetVector(LayerShapes[i], new Vector4(layer.Distance, layer.Base, layer.Height, layer.Repeats));
            }
        }

        private Texture2D Ridge(VistaLayer layer)
        {
            if (!_ridges.TryGetValue(layer, out Texture2D ridge)) _ridges[layer] = ridge = _assets.Track(VistaRidge.ToTexture(layer));
            return ridge;
        }

        // Ripples that tile: a few waves whose frequencies are whole numbers of the tile, crossing
        // at different angles, so the pattern meets itself at every edge.
        private Texture2D Waves()
        {
            if (_waves != null) return _waves;

            _waves = _assets.Track(new Texture2D(WaveSize, WaveSize, TextureFormat.R8, true)
            {
                name = "VistaWaves",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
            });
            var pixels = new Color[WaveSize * WaveSize];
            for (int y = 0; y < WaveSize; y++)
                for (int x = 0; x < WaveSize; x++)
                {
                    float u = 2f * Mathf.PI * x / WaveSize, v = 2f * Mathf.PI * y / WaveSize;
                    float h = Mathf.Sin(3f * u + 2f * v) * 0.4f + Mathf.Sin(5f * u - 4f * v + 1.3f) * 0.3f
                            + Mathf.Sin(-2f * u + 7f * v + 2.1f) * 0.2f + Mathf.Sin(11f * u + 9f * v + 0.7f) * 0.1f;
                    float grey = h * 0.5f + 0.5f;
                    pixels[y * WaveSize + x] = new Color(grey, grey, grey, 1f);
                }
            _waves.SetPixels(pixels);
            _waves.Apply(true, true);
            return _waves;
        }

        private static int[] Ids(string format)
        {
            var ids = new int[VistaProfile.MaxLayers];
            for (int i = 0; i < ids.Length; i++) ids[i] = Shader.PropertyToID(string.Format(format, i));
            return ids;
        }
    }
}
