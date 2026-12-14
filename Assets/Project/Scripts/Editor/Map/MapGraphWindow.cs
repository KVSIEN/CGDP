using System.Globalization;
using CGD.Level;
using CGD.Map;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // Editor for MapGraphAsset: generate from a seed, then inspect and hand-edit the
    // result. Drawing and input live in MapGraphCanvas, the side panel in
    // MapGraphInspectorPanel, and all edits go through MapGraphEditorSession. Blueprint
    // mode (MapBlueprintView) shows the same graph laid out as the level's floor plan.
    public class MapGraphWindow : EditorWindow
    {
        private const float PanelWidth    = 300f;
        private const string DefaultFolder = "Assets/Project/Data/Map";

        [SerializeField] private MapGraphEditorSession _session = new();
        [SerializeField] private bool _blueprint;

        private readonly MapGraphCanvas         _canvas = new();
        private readonly MapGraphInspectorPanel _panel  = new();
        private readonly MapBlueprintView       _blueprintView = new();

        // The toolbar edits the asset's style and seed through this; kept rather than rebuilt
        // on every repaint, and replaced when another asset is opened.
        private SerializedObject _serializedAsset;

        [MenuItem("Window/CGD/Map Graph")]
        public static void Open() => GetWindow<MapGraphWindow>();

        public static void Open(MapGraphAsset asset)
        {
            var window = GetWindow<MapGraphWindow>();
            window._session.Asset = asset;
            window._session.Invalidate();
            window.Repaint();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Map Graph");
            wantsMouseMove = true; // hovering a node shows everything about it
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        private void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;

        private void OnUndoRedo()
        {
            _session.Invalidate();
            Repaint();
        }

        private void OnGUI()
        {
            DrawToolbar();

            float top = EditorStyles.toolbar.fixedHeight;
            float panelWidth = _session.HasGraph ? PanelWidth : 0f;
            var canvasRect = new Rect(0f, top, position.width - panelWidth, position.height - top);

            if (_blueprint && _session.HasGraph) _blueprintView.Draw(canvasRect, _session);
            else _canvas.Draw(canvasRect, _session);

            if (_session.HasGraph)
                _panel.Draw(new Rect(canvasRect.xMax, top, panelWidth, canvasRect.height), _session);
            else
                DrawEmptyState(canvasRect);

            if (GUI.changed) Repaint();
        }

        private void DrawToolbar()
        {
            using var toolbar = new EditorGUILayout.HorizontalScope(EditorStyles.toolbar);

            _session.Asset = (MapGraphAsset)EditorGUILayout.ObjectField(
                _session.Asset, typeof(MapGraphAsset), false, GUILayout.Width(200f));

            if (!_session.HasGraph)
            {
                GUILayout.FlexibleSpace();
                return;
            }

            DrawGenerationControls(_session.Asset);

            GUILayout.FlexibleSpace();

            _blueprint = GUILayout.Toggle(_blueprint,
                new GUIContent("Blueprint", "Show the graph laid out as the level's floor plan"), EditorStyles.toolbarButton);
            if (_blueprint) DrawBlueprintControls();
            else DrawGraphControls();

            if (GUILayout.Button(new GUIContent("Frame", "Fit the view (F)"), EditorStyles.toolbarButton))
            {
                var view = new Vector2(position.width - PanelWidth, position.height);
                if (_blueprint) _blueprintView.Frame(view);
                else _canvas.Frame(_session, view);
            }
        }

        private void DrawGraphControls()
        {
            _session.ViewMode = (MapGraphViewMode)EditorGUILayout.EnumPopup(
                _session.ViewMode, EditorStyles.toolbarPopup, GUILayout.Width(120f));
            _session.HighlightPath = GUILayout.Toggle(_session.HighlightPath,
                new GUIContent("Path", "Highlight the route from Start to the selected node"), EditorStyles.toolbarButton);
            _session.HighlightBranch = GUILayout.Toggle(_session.HighlightBranch,
                new GUIContent("Branch", "Dim everything outside the selected node's branch"), EditorStyles.toolbarButton);
            _session.ShowObjectives = GUILayout.Toggle(_session.ShowObjectives,
                new GUIContent("Objectives", "Show where a level built from this graph would put its objectives"), EditorStyles.toolbarButton);
            _session.ShowDetails = GUILayout.Toggle(_session.ShowDetails,
                new GUIContent("Details", "Room cards show tier, intensity, place, route, links and issues; hover a room for everything"), EditorStyles.toolbarButton);
            _session.SnapToGrid = GUILayout.Toggle(_session.SnapToGrid,
                new GUIContent("Snap", "Drop moved and added nodes into the level's room grid, one node per cell"), EditorStyles.toolbarButton);
        }

        // The build settings every preview uses (the session's; also in the side panel).
        private void DrawBlueprintControls()
        {
            _session.BuildSettings = (LevelBuildSettings)EditorGUILayout.ObjectField(
                _session.BuildSettings, typeof(LevelBuildSettings), false, GUILayout.Width(180f));
            _session.BuildWorlds = GUILayout.Toggle(_session.BuildWorlds, PreviewBuildSettings.Label, EditorStyles.toolbarButton);
            _blueprintView.Fill = (LevelBlueprint.Fill)EditorGUILayout.EnumPopup(
                _blueprintView.Fill, EditorStyles.toolbarPopup, GUILayout.Width(90f));
            _blueprintView.ShowProps = GUILayout.Toggle(_blueprintView.ShowProps,
                new GUIContent("Props", "Show each room's furniture and cover, as the level places it"), EditorStyles.toolbarButton);
        }

        // Settings and seed are plain serialized fields on the asset, edited through
        // SerializedObject so they get undo and prefab-style dirtying for free.
        private void DrawGenerationControls(MapGraphAsset asset)
        {
            if (_serializedAsset == null || _serializedAsset.targetObject != asset) _serializedAsset = new SerializedObject(asset);
            SerializedObject serialized = _serializedAsset;
            serialized.Update();
            SerializedProperty settings = serialized.FindProperty("_settings");
            SerializedProperty seed     = serialized.FindProperty("_seed");

            EditorGUILayout.PropertyField(settings, GUIContent.none, GUILayout.Width(180f));
            EditorGUIUtility.labelWidth = 34f;
            seed.stringValue = EditorGUILayout.TextField(new GUIContent("Seed", "A number or any text"), seed.stringValue,
                                                         EditorStyles.toolbarTextField, GUILayout.Width(150f));
            EditorGUIUtility.labelWidth = 0f;
            // A new style changes what the graph is checked and coloured against.
            if (serialized.ApplyModifiedProperties()) _session.Invalidate();

            using (new EditorGUI.DisabledScope(!asset.CanGenerate))
            {
                if (GUILayout.Button(new GUIContent("Generate", "Rebuild the map from this seed"), EditorStyles.toolbarButton))
                    TryRegenerate(asset.SeedText);

                if (GUILayout.Button(new GUIContent("New Seed", "Pick a random seed and generate"), EditorStyles.toolbarButton))
                    TryRegenerate(Random.Range(0, int.MaxValue).ToString(CultureInfo.InvariantCulture));

                if (GUILayout.Button(new GUIContent("Analyze", "Generate this style for many seeds and sum up what it produces"), EditorStyles.toolbarButton))
                    MapStyleReportWindow.Open(asset.Settings);
                if (GUILayout.Button(new GUIContent("Gallery", "Browse small previews of many seeds and pick one"), EditorStyles.toolbarButton))
                    MapSeedGalleryWindow.Open(asset);
            }

            using (new EditorGUI.DisabledScope(!MapGraphPlayLauncher.CanPlay(asset)))
            {
                if (GUILayout.Button(new GUIContent("Play", "Play this graph in the MapGenerator scene (the scene file isn't changed). Select a room and use Play from here in the side panel to start there"),
                                     EditorStyles.toolbarButton))
                {
                    MapGraphPlayLauncher.Play(asset);
                    GUIUtility.ExitGUI();
                }
            }

            using (new EditorGUI.DisabledScope(!_session.HasEdits()))
            {
                if (GUILayout.Button(new GUIContent("Revert Edits", "Back to the last generated graph"), EditorStyles.toolbarButton))
                    _session.RevertEdits();
            }
        }

        private void TryRegenerate(string seed)
        {
            if (Regenerate(seed)) GUIUtility.ExitGUI();
        }

        // Generates `asset` from `seed` here (asking first when the graph has edits) — how the
        // seed gallery's Use button loads a seed.
        public static void UseSeed(MapGraphAsset asset, string seed)
        {
            var window = GetWindow<MapGraphWindow>();
            window._session.Asset = asset;
            window.Regenerate(seed);
            window.Repaint();
        }

        // False when the user kept their edits instead.
        private bool Regenerate(string seed)
        {
            if (!_session.ConfirmDiscardEdits()) return false;

            _session.Regenerate(seed);
            _canvas.Frame(_session, new Vector2(position.width - PanelWidth, position.height));
            return true;
        }

        private void DrawEmptyState(Rect rect)
        {
            GUILayout.BeginArea(new Rect(rect.center.x - 160f, rect.center.y - 50f, 320f, 100f));
            EditorGUILayout.HelpBox("Pick a Map Graph asset in the toolbar, or create one.", MessageType.Info);
            if (GUILayout.Button("Create Map Graph…")) CreateAsset();
            GUILayout.EndArea();
        }

        private void CreateAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "New Map Graph", "MapGraph", "asset", "Choose where to save the map graph.", DefaultFolder);
            if (string.IsNullOrEmpty(path)) return;

            var asset = CreateInstance<MapGraphAsset>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            _session.Asset = asset;
        }
    }
}
