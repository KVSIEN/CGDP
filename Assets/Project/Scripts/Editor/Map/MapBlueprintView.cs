using System.Collections.Generic;
using CGD.Core;
using CGD.Level;
using CGD.Map;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // The Map Graph window's Blueprint mode: the graph run through LevelLayoutBuilder —
    // exactly what LevelBuilder lays out, with the graph's seed and the session's build
    // settings — and drawn as a floor
    // plan (LevelBlueprint), with each room's furniture when Props is on (RoomFurnisher, the
    // level's own seeds). Rebuilt whenever the graph changes. Scroll to zoom, drag to pan, F
    // to frame; clicking a room selects its node, so the side panel works as in Graph mode,
    // and double-clicking one opens it in the Room Lab. A map of several decks shows one deck's
    // plan at a time, all in one frame: the selected room's, or PgUp / PgDn for the next one.
    public class MapBlueprintView
    {
        private const float LabelMinZoom = 1.2f;

        private LevelBuildSettings _builtWith;
        private LevelBlueprint.Fill _builtFill;
        private bool        _builtProps;
        private int         _builtVersion = -1;
        private MapGraphAsset _builtAsset;
        private Seed        _builtSeed;
        private LevelLayout _layout;
        // The deck drawn, and its view of the layout (LevelLayout.ViewOf).
        private int         _deck = LevelLayout.StartDeck;
        private int         _builtDeck;
        private LevelLayout _plan;
        private int         _followedNode = -1;
        private Texture2D   _texture;
        private Vector2Int  _tileOrigin;
        private Vector2     _pan;
        private float       _zoom = 1f;
        private bool        _needsFrame = true;
        private GUIStyle    _labelStyle;

        public LevelBlueprint.Fill Fill { get; set; }
        public bool ShowProps { get; set; }

        public void Draw(Rect rect, MapGraphEditorSession session)
        {
            LevelBuildSettings settings = session.PreviewSettings;
            EditorGUI.DrawRect(rect, LevelBlueprint.Background);
            if (settings == null)
            {
                DrawMessage(rect, "Pick the Level Build Settings to lay the graph out with.");
                return;
            }

            FollowSelection(session);
            Rebuild(session, settings);
            if (_texture == null) return;
            if (_needsFrame) Frame(rect.size);

            GUI.BeginClip(rect);
            var local = new Rect(Vector2.zero, rect.size);
            Rect image = ImageRect(local);
            GUI.DrawTexture(image, _texture, ScaleMode.StretchToFill);
            DrawSelection(image, session);
            if (_zoom >= LabelMinZoom) DrawLabels(image);
            DrawFooter(local);
            HandleInput(local, image, session);
            GUI.EndClip();
        }

        public void Frame(Vector2 viewSize)
        {
            if (_texture == null) return;
            _zoom = Mathf.Min(viewSize.x / _texture.width, viewSize.y / _texture.height) * 0.95f;
            _pan  = Vector2.zero;
            _needsFrame = false;
        }

        private void Rebuild(MapGraphEditorSession session, LevelBuildSettings settings)
        {
            MapGraphAsset asset = session.Asset;
            bool sameGraph = _texture != null && _builtVersion == session.Version && _builtWith == settings && _builtAsset == asset && _builtSeed == asset.Seed;
            if (sameGraph && _builtFill == Fill && _builtProps == ShowProps && _builtDeck == _deck) return;

            if (_builtAsset != asset) _needsFrame = true;
            _builtVersion = session.Version;
            _builtWith    = settings;
            _builtFill    = Fill;
            _builtProps   = ShowProps;
            _builtAsset   = asset;
            _builtSeed    = asset.Seed;

            if (!sameGraph) _layout = new LevelLayoutBuilder(settings).Build(session.Graph, asset.NodeSpacing, asset.Seed, asset.Content);
            if (!_layout.HasDeck(_deck)) _deck = LevelLayout.StartDeck;
            _builtDeck = _deck;
            _plan = _layout.ViewOf(_deck);

            Color32[] pixels = LevelBlueprint.Render(_plan, settings, Fill, out int width, out int height, out _tileOrigin,
                                                     ShowProps ? Furnish(_layout, settings, asset.Seed, _deck) : null,
                                                     LevelBlueprint.TileBoundsOfEveryDeck(_layout));
            if (_texture == null || _texture.width != width || _texture.height != height)
            {
                if (_texture != null) Object.DestroyImmediate(_texture);
                _texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode   = TextureWrapMode.Clamp,
                    hideFlags  = HideFlags.HideAndDontSave,
                };
            }
            _texture.SetPixels32(pixels);
            _texture.Apply();
        }

        // The furniture of every room on `deck`, from the seeds LevelBuilder uses with the graph's
        // seed (every room is furnished in the level's order, so each gets the furniture it has there).
        private static List<PlannedProp> Furnish(LevelLayout layout, LevelBuildSettings settings, Seed seed, int deck)
        {
            var furnisher = new RoomFurnisher(settings, LevelSeeds.Contents(seed));
            var props = new List<PlannedProp>();
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                RoomFurnishing furnishing = furnisher.Furnish(room);
                if (room.Deck == deck) props.AddRange(furnishing.Props);
            }
            return props;
        }

        // Shows the deck of a room newly selected (in this view or the graph).
        private void FollowSelection(MapGraphEditorSession session)
        {
            int selected = session.SelectedNodeId;
            if (_layout == null || selected == _followedNode) return;
            _followedNode = selected;
            if (_layout.Rooms.TryGetValue(selected, out LevelRoom room)) _deck = room.Deck;
        }

        // The deck above or below the one shown, if the map has one.
        private void StepDeck(int direction)
        {
            var decks = new List<int>(_layout.Decks);
            int next = decks.IndexOf(_deck) + direction;
            if (next >= 0 && next < decks.Count) _deck = decks[next];
        }

        private Rect ImageRect(Rect local)
        {
            Vector2 size = new Vector2(_texture.width, _texture.height) * _zoom;
            return new Rect(local.center + _pan - size * 0.5f, size);
        }

        // Texture pixel (y up) under a GUI point (y down), and back.
        private Vector2 ToPixel(Rect image, Vector2 point) =>
            new((point.x - image.x) / _zoom, (image.yMax - point.y) / _zoom);

        private Vector2 ToGui(Rect image, Vector2 tile)
        {
            Vector2 pixel = (tile - _tileOrigin) * LevelBlueprint.PixelsPerTile;
            return new Vector2(image.x + pixel.x * _zoom, image.yMax - pixel.y * _zoom);
        }

        private void DrawSelection(Rect image, MapGraphEditorSession session)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!_plan.Rooms.TryGetValue(session.SelectedNodeId, out LevelRoom room)) return;

            RectInt bounds = room.Footprint.Bounds;
            Vector2 min = ToGui(image, bounds.min), max = ToGui(image, bounds.max);
            var outline = Rect.MinMaxRect(min.x, max.y, max.x, min.y);
            Handles.DrawSolidRectangleWithOutline(outline, Color.clear, MapGraphStyle.Selection);
        }

        private void DrawLabels(Rect image)
        {
            if (Event.current.type != EventType.Repaint) return;
            _labelStyle ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };

            foreach (LevelRoom room in _plan.Rooms.Values)
            {
                Vector2 at = ToGui(image, room.Anchor);
                GUI.Label(new Rect(at.x - 70f, at.y - 9f, 140f, 18f), $"#{room.Node.Id} {room.DisplayName}", _labelStyle);
            }
        }

        private void DrawFooter(Rect local)
        {
            string decks = _layout.HasSeveralDecks ? $"{LevelLayout.DeckName(_deck)}, {_plan.Rooms.Count} of {_layout.Rooms.Count} rooms (PgUp / PgDn for the others)" : $"{_layout.Rooms.Count} rooms";
            string text = $"Seed {_builtAsset.SeedText} · {decks} · yellow = locked, purple = secret, cyan = one-way · double-click a room for the Room Lab";
            if (_layout.Warnings.Count > 0) text += $" · {_layout.Warnings.Count} layout warning(s): {_layout.Warnings[0]}";
            GUI.Label(new Rect(6f, local.height - 20f, local.width - 12f, 18f), text, EditorStyles.whiteMiniLabel);
        }

        private void HandleInput(Rect local, Rect image, MapGraphEditorSession session)
        {
            Event e = Event.current;
            if (!local.Contains(e.mousePosition)) return;

            switch (e.type)
            {
                case EventType.ScrollWheel:
                    float factor = e.delta.y > 0f ? 1f / 1.1f : 1.1f;
                    Vector2 fromCentre = e.mousePosition - local.center - _pan;
                    _zoom = Mathf.Clamp(_zoom * factor, 0.1f, 20f);
                    _pan -= fromCentre * (factor - 1f);
                    e.Use();
                    break;

                case EventType.MouseDrag when e.button == 0 || e.button == 2:
                    _pan += e.delta;
                    e.Use();
                    break;

                case EventType.MouseDown when e.button == 0 && e.clickCount == 1:
                    LevelRoom room = LevelBlueprint.RoomAtPixel(_plan, _tileOrigin, ToPixel(image, e.mousePosition));
                    if (room != null) session.SelectNode(room.Node.Id);
                    else session.ClearSelection();
                    break;

                case EventType.MouseDown when e.button == 0 && e.clickCount == 2:
                    LevelRoom opened = LevelBlueprint.RoomAtPixel(_plan, _tileOrigin, ToPixel(image, e.mousePosition));
                    if (opened == null) break;
                    RoomLabWindow.OpenMapRoom(session.Asset, opened.Node.Id, session.BuildSettings, session.BuildWorlds);
                    e.Use();
                    break;

                case EventType.KeyDown when (e.keyCode == KeyCode.PageUp || e.keyCode == KeyCode.PageDown) && _layout.HasSeveralDecks && !EditorGUIUtility.editingTextField:
                    StepDeck(e.keyCode == KeyCode.PageUp ? 1 : -1);
                    e.Use();
                    break;

                case EventType.KeyDown when e.keyCode == KeyCode.F && !EditorGUIUtility.editingTextField:
                    Frame(local.size);
                    e.Use();
                    break;
            }
        }

        private static void DrawMessage(Rect rect, string message)
        {
            GUILayout.BeginArea(new Rect(rect.center.x - 170f, rect.center.y - 25f, 340f, 50f));
            EditorGUILayout.HelpBox(message, MessageType.Info);
            GUILayout.EndArea();
        }
    }
}
