using UnityEngine;
using TMPro;

namespace CGD.Level
{
    // What makes a stairwell read from its corridor: a light with a glowing fixture over the foot
    // and the head of its flights and over a switchback's landing, so the way up is lit ahead of
    // the player; and on the wall across a switchback's landing, which both flights face, the two
    // decks it joins painted large ("UP · UPPER DECK", "DOWN · MAIN DECK"). Built with the deck at
    // the stairwell's foot, like its flights (StairwellGeometryBuilder). Lights cast no shadows,
    // so a level of stairwells stays cheap.
    public sealed class StairwellSignsBuilder
    {
        private const float LightBelowCeiling = 0.4f;
        private const float LightOverLanding  = 3f;
        private const float LightRangeTiles   = 2.5f;
        private static readonly Vector3 FixtureSize = new(0.9f, 0.06f, 0.15f);

        private const float MarkerOverLanding = 2.2f;
        private const float MarkerHeight      = 1.4f;
        private const float MarkerFontSize    = 8f;
        private static readonly Color MarkerColor = new(1f, 1f, 1f, 0.85f);
        // The shaft's walls stand just outside it, so its inner face is the shaft's edge.
        private const float MarkerOffWall = 0.02f;

        private readonly LevelBuildSettings _settings;
        private readonly GeneratedAssets _assets;

        public StairwellSignsBuilder(LevelBuildSettings settings, GeneratedAssets assets)
        {
            _settings = settings;
            _assets   = assets;
        }

        public void Build(LevelLayout layout, Transform parent)
        {
            var fixtures = new BoxMeshBuilder();
            bool any = false;
            foreach (LevelStairwell stairwell in layout.Stairwells)
            {
                if (stairwell.LowerDeck != layout.PlanDeck) continue;
                any = true;
                float low = layout.DeckBase(stairwell.LowerDeck), tile = layout.TileSize;

                AddLight(Over(layout, stairwell.LowerEntry + stairwell.Inward, low + _settings.WallHeight - LightBelowCeiling), tile, fixtures, parent);
                Vector2Int head = stairwell.Switchback ? stairwell.UpperEntry + stairwell.Inward : stairwell.UpperEntry - stairwell.Inward;
                AddLight(Over(layout, head, low + layout.DeckHeight + _settings.WallHeight - LightBelowCeiling), tile, fixtures, parent);
                if (!stairwell.Switchback) continue;

                float landing = low + layout.DeckHeight * stairwell.LaneLength / stairwell.ClimbTiles;
                Vector2 middle = stairwell.Landing.center * tile;
                AddLight(new Vector3(middle.x, landing + LightOverLanding, middle.y), tile, fixtures, parent);
                AddMarker(layout, stairwell, landing, parent);
            }

            Material template = _settings.DoorSignMaterial;
            if (any && template != null && _settings.StairwellLightColor.maxColorComponent > 0f)
                GlowingPart.Create("StairwellLights", fixtures, template, _settings.StairwellLightColor, "stairwell light", _assets, parent);
        }

        private static Vector3 Over(LevelLayout layout, Vector2Int tile, float height) => layout.TileToLocal(tile) + Vector3.up * height;

        private void AddLight(Vector3 local, float tile, BoxMeshBuilder fixtures, Transform parent)
        {
            if (_settings.StairwellLightColor.maxColorComponent <= 0f || _settings.StairwellLightIntensity <= 0f) return;

            var go = new GameObject("StairwellLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var light = go.AddComponent<Light>();
            light.type      = LightType.Point;
            light.color     = _settings.StairwellLightColor;
            light.intensity = _settings.StairwellLightIntensity;
            light.range     = tile * LightRangeTiles;
            light.shadows   = LightShadows.None;
            fixtures.AddBox(local + Vector3.up * (FixtureSize.y * 0.5f + 0.05f), FixtureSize);
        }

        // On the wall across the landing's far side, facing back down the shaft, as wide as the shaft.
        private void AddMarker(LevelLayout layout, LevelStairwell stairwell, float landing, Transform parent)
        {
            float tile = layout.TileSize;
            var inward = new Vector3(stairwell.Inward.x, 0f, stairwell.Inward.y);
            Vector2 middle = stairwell.Landing.center * tile;
            Vector3 wall = new Vector3(middle.x, landing + MarkerOverLanding, middle.y) + inward * (tile * 0.5f - MarkerOffWall);
            float across = (stairwell.Inward.x != 0 ? stairwell.Shaft.height : stairwell.Shaft.width) * tile;

            var label = new GameObject("StairwellDeckMarker", typeof(TextMeshPro));
            label.transform.SetParent(parent, false);
            // TextMeshPro faces -Z: turned to look the way the reader looks, it reads the right way round.
            label.transform.SetLocalPositionAndRotation(wall, Quaternion.LookRotation(inward));

            var text = label.GetComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(across * 0.9f, MarkerHeight);
            text.text = $"UP · {LevelLayout.DeckName(stairwell.UpperDeck).ToUpperInvariant()}\n" +
                        $"DOWN · {LevelLayout.DeckName(stairwell.LowerDeck).ToUpperInvariant()}";
            text.fontSize         = MarkerFontSize;
            text.enableAutoSizing = true;
            text.fontSizeMin      = 1f;
            text.fontSizeMax      = MarkerFontSize;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.alignment        = TextAlignmentOptions.Center;
            text.color            = MarkerColor;
        }
    }
}
