using System.Collections.Generic;
using UnityEngine;
using TMPro;
using CGD.Map;

namespace CGD.Level
{
    // A glowing bar across the top of every doorway, on the room side, in the colour of the
    // room the doorway leads to (MapNodeColors, as on the maps) — so a route is a choice the
    // player can read before committing to it. Doorways into dangerous rooms (an Elite, the
    // Boss, a Lockdown, Holdout or Rift, or high intensity) get a red marker under the bar.
    // With labels on, the room beyond is named under the sign, with its faction and tier. A
    // doorway onto a stairwell also says, labels on or off, which way the stairs go and to which
    // deck (LevelLayout.DeckName). Secret passages get none.
    //
    // A dangerous room also glows red just inside each of its doorways (Danger Glow Intensity), so
    // the threat shows from the corridor, before its sign over the door can be read.
    //
    // One mesh per colour, no colliders: signs are decoration, not geometry.
    public class DoorwaySignBuilder
    {
        private static readonly Color DangerColor = new(0.95f, 0.15f, 0.1f);
        private static readonly Color LabelColor  = new(1f, 1f, 1f, 0.9f);

        private const float BarHeight    = 0.15f;
        private const float BarDepth     = 0.08f;
        private const float BarWidth     = 0.7f;   // of a tile
        private const float MarkerSize   = 0.25f;
        // The danger glow: how far into the room and how high it hangs, and how far it reaches, in tiles.
        private const float GlowInside = 0.6f;
        private const float GlowHeight = 2.2f;
        private const float GlowRange  = 1.5f;

        // The label hangs under the bar (and its danger marker), as wide as the doorway.
        private const float LabelGap      = 0.08f;
        private const float LabelHeight   = 0.7f;
        private const float LabelFontSize = 2.4f;
        private const float LabelMinFont  = 1.2f;

        private readonly LevelBuildSettings _settings;
        private readonly GeneratedAssets _assets;

        public DoorwaySignBuilder(LevelBuildSettings settings, GeneratedAssets assets)
        {
            _settings = settings;
            _assets   = assets;
        }

        public void Build(LevelLayout layout, Transform parent)
        {
            Material template = _settings.DoorSignMaterial;
            if (!_settings.BuildDoorSigns || template == null) return;

            var meshes = new Dictionary<Color, BoxMeshBuilder>();
            Transform labels = null;
            Transform Labels()
            {
                if (labels != null) return labels;
                labels = new GameObject("DoorLabels").transform;
                labels.SetParent(parent, false);
                return labels;
            }

            foreach (LevelDoorway doorway in layout.Doorways)
            {
                // An area's threshold is no doorway to sign: its rooms read as one space.
                if (doorway.Connection.Type == ConnectionType.Secret || doorway.IsThreshold) continue;
                if (IsDangerous(doorway.Room.Node)) AddDangerGlow(layout, doorway, parent);
                if (!layout.Rooms.TryGetValue(doorway.Connection.Other(doorway.Room.Node.Id), out LevelRoom beyond)) continue;

                bool dangerous = IsDangerous(beyond.Node);
                Pose sign = SignPose(layout, doorway);
                AddSign(layout, sign, doorway.Width, MeshFor(meshes, MapNodeColors.Of(beyond.Node.Type.SignType())),
                        dangerous ? MeshFor(meshes, DangerColor) : null);
                string stairs = beyond.Deck != doorway.Room.Deck ? StairsLine(beyond.Deck > doorway.Room.Deck, beyond.Deck) : null;
                if (_settings.DoorSignLabels || stairs != null)
                    AddLabel(layout, sign, doorway.Width, beyond, dangerous, _settings.DoorSignLabels, stairs, Labels());
            }

            foreach (var (color, mesh) in meshes)
                CreateSign(color, mesh, template, parent);
        }

        private void AddDangerGlow(LevelLayout layout, LevelDoorway doorway, Transform parent)
        {
            if (_settings.DangerGlowIntensity <= 0f) return;

            var go = new GameObject($"DangerGlow_{doorway.Room.Node.Id}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = layout.DoorwayMiddle(doorway) - LevelLayout.DoorwayOutward(doorway) * (layout.TileSize * GlowInside)
                                       + Vector3.up * GlowHeight;
            var light = go.AddComponent<Light>();
            light.type      = LightType.Point;
            light.color     = DangerColor;
            light.intensity = _settings.DangerGlowIntensity;
            light.range     = layout.TileSize * GlowRange;
            light.shadows   = LightShadows.None;
        }

        // An Ambush gives nothing away: it signs as the Treasure room it pretends to be.
        private bool IsDangerous(MapNode node) => node.Type switch
        {
            MapNodeType.Boss or MapNodeType.Lockdown or MapNodeType.Holdout or MapNodeType.Rift
                or MapNodeType.Siege or MapNodeType.Gauntlet or MapNodeType.Haunt => true,
            MapNodeType.Ambush => false,
            _ => node.EffectiveTier >= 3 || node.Intensity >= _settings.DangerIntensity,
        };

        // Just inside the room, hanging from the top of the doorway (corridor height, or the room's
        // ceiling where that comes lower); level-local, facing out of the room.
        private Pose SignPose(LevelLayout layout, LevelDoorway doorway)
        {
            Vector3 outward = LevelLayout.DoorwayOutward(doorway);
            Vector3 edge    = layout.DoorwayMiddle(doorway);
            Vector3 top     = edge - outward * (_settings.WallThickness * 0.5f + BarDepth)
                            + Vector3.up * (LevelLayout.DoorwayClearHeight(doorway, _settings.WallHeight) - BarHeight * 0.5f);
            return new Pose(top, Quaternion.LookRotation(outward));
        }

        // `width`: the doorway's, in tiles (LevelDoorway.Width).
        private static void AddSign(LevelLayout layout, Pose sign, float width, BoxMeshBuilder bar, BoxMeshBuilder danger)
        {
            bar.AddBox(sign.position, new Vector3(layout.TileSize * width * BarWidth, BarHeight, BarDepth), sign.rotation);
            danger?.AddBox(sign.position + Vector3.down * (BarHeight + MarkerSize) * 0.5f,
                           new Vector3(MarkerSize, MarkerSize, BarDepth), sign.rotation);
        }

        private static string StairsLine(bool up, int deck) => $"STAIRS {(up ? "UP" : "DOWN")} · {LevelLayout.DeckName(deck).ToUpperInvariant()}";

        // Read from inside the room, looking at the doorway: TextMeshPro faces -Z, so a label
        // turned like the sign (+Z out of the room) reads the right way round. `named`: the room
        // beyond is named; `stairs`: the line saying where a stairwell leads, or null.
        private static void AddLabel(LevelLayout layout, Pose sign, float width, LevelRoom beyond, bool dangerous, bool named, string stairs,
                                     Transform parent)
        {
            float drop = BarHeight * 0.5f + (dangerous ? MarkerSize : 0f) + LabelGap + LabelHeight * 0.5f;
            var label = new GameObject($"DoorLabel_{beyond.Node.Id}", typeof(TextMeshPro));
            label.transform.SetParent(parent, false);
            label.transform.SetLocalPositionAndRotation(sign.position + Vector3.down * drop, sign.rotation);

            var text = label.GetComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(layout.TileSize * width * 0.9f, LabelHeight);
            string room = named ? $"{RoomLabel.Name(beyond).ToUpperInvariant()}\n<size=65%>{RoomLabel.Details(beyond)}</size>" : null;
            string deck = stairs != null ? $"<size=65%>{stairs}</size>" : null;
            text.text             = room != null && deck != null ? $"{room}\n{deck}" : room ?? deck;
            text.fontSize         = LabelFontSize;
            text.enableAutoSizing = true;
            text.fontSizeMin      = LabelMinFont;
            text.fontSizeMax      = LabelFontSize;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.alignment        = TextAlignmentOptions.Center;
            text.color            = LabelColor;
        }

        private BoxMeshBuilder MeshFor(Dictionary<Color, BoxMeshBuilder> meshes, Color color)
        {
            if (!meshes.TryGetValue(color, out BoxMeshBuilder mesh))
                meshes[color] = mesh = new BoxMeshBuilder(_settings.GeometryChunkSize);
            return mesh;
        }

        private void CreateSign(Color color, BoxMeshBuilder builder, Material template, Transform parent) =>
            GlowingPart.Create("DoorSigns", builder, template, color, "sign", _assets, parent);
    }
}
