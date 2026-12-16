using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Fitting the world map and the blueprint map to the built level.
    public partial class LevelBuilder
    {
        private void FitWorldMap()
        {
            if (_worldMap == null) return;
            if (_blueprintMap)
            {
                FitBlueprintMap();
                return;
            }

            Rect bounds = Layout.LocalBounds();
            const float Margin = 10f;
            _worldMap.SetBounds(
                transform.TransformPoint(new Vector3(bounds.center.x, 0f, bounds.center.y)),
                bounds.size + Vector2.one * Margin * 2f);
        }

        // The map covers exactly what the blueprint image does, so the image needs no scaling. A
        // level of several decks gets a plan of each, in one frame, and shows the plan of the deck
        // the player is on (DeckMapFollower).
        private void FitBlueprintMap()
        {
            RectInt frame = LevelBlueprint.TileBoundsOfEveryDeck(Layout);
            var plans = new Dictionary<int, Texture>();
            Vector2 frameSize = default, frameCentre = default;
            foreach (int deck in Layout.Decks)
                plans[deck] = RenderPlan(Layout.ViewOf(deck), frame, out frameSize, out frameCentre);
            _worldMap.SetBounds(transform.TransformPoint(new Vector3(frameCentre.x, 0f, frameCentre.y)), frameSize);
            _worldMap.SetBackground(plans[LevelLayout.StartDeck]);
            if (Layout.HasSeveralDecks && _player != null)
                gameObject.AddComponent<DeckMapFollower>().Begin(Layout, transform, _player, _worldMap, plans);
        }

        // One floor plan as a texture, framed on `frame`'s tiles; `size` and `centre`: the ground
        // it covers, in the level's space.
        private Texture2D RenderPlan(LevelLayout layout, RectInt frame, out Vector2 size, out Vector2 centre)
        {
            Color32[] pixels = LevelBlueprint.Render(layout, Settings, LevelBlueprint.Fill.RoomType,
                                                     out int width, out int height, out Vector2Int tileOrigin, fitTo: frame);
            var texture = _assets.Track(new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name       = layout.PlanDeck == LevelLayout.StartDeck ? "LevelBlueprint" : $"LevelBlueprint_Deck{layout.PlanDeck}",
                filterMode = FilterMode.Bilinear,
                wrapMode   = TextureWrapMode.Clamp,
            });
            texture.SetPixels32(pixels);
            texture.Apply(false);

            float tile = layout.TileSize;
            size = new Vector2(width, height) / LevelBlueprint.PixelsPerTile * tile;
            centre = (Vector2)tileOrigin * tile + size * 0.5f;
            return texture;
        }
    }
}
