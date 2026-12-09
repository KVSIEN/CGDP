using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // Place Coverage (Room Lab › Coverage…): every place out in every world's outside over a run
    // of seeds (PlaceCoverage), summarised with the gaps first (PlaceCoverageReport), with a button
    // to copy it. See Documentation/Plans/faction_room_rework.md › Step 9.
    public class PlaceCoverageWindow : EditorWindow
    {
        private const int DefaultSeeds = 3;

        private RoomLabRecipe _recipe;
        private int _seeds = DefaultSeeds;
        private int _ranSeeds;
        private PlaceCoverage _coverage;
        private string _report = "";
        private Vector2 _scroll;

        public static void Open(RoomLabRecipe recipe)
        {
            var window = GetWindow<PlaceCoverageWindow>();
            window.titleContent = new GUIContent("Place Coverage");
            window._recipe   = recipe.Clone();
            window._coverage = null;
            window._report   = "";
        }

        private void OnEnable()  => EditorApplication.update += Step;
        private void OnDisable() => EditorApplication.update -= Step;

        private void Step()
        {
            if (_coverage == null || !_coverage.Step()) return;
            if (_coverage.IsFinished) _report = PlaceCoverageReport.Write(_coverage, _ranSeeds);
            Repaint();
        }

        private void OnGUI()
        {
            if (_recipe == null || _recipe.BuildSettings == null || _recipe.Content == null)
            {
                EditorGUILayout.HelpBox("Open the coverage from the Room Lab (Coverage… in its toolbar), with Level Build Settings and Content picked.", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("Recipe", RoomSweep.Describe(_recipe));
            EditorGUILayout.LabelField("Rooms", "every place but the landmarks × every world of the content's factions, outdoors × the seeds");
            _seeds = EditorGUILayout.IntSlider(new GUIContent("Seeds", "Rooms built per place and world"), _seeds, 1, 20);

            using (new EditorGUILayout.HorizontalScope())
            {
                bool running = _coverage != null && !_coverage.IsFinished;
                if (GUILayout.Button(running ? "Restart" : "Run"))
                {
                    _coverage = new PlaceCoverage(_recipe, _seeds);
                    _ranSeeds = _seeds;
                    _report   = _coverage.IsFinished ? PlaceCoverageReport.Write(_coverage, _ranSeeds) : "";
                }
                using (new EditorGUI.DisabledScope(!running))
                    if (GUILayout.Button("Stop"))
                    {
                        // Reports what was built so far.
                        _report   = PlaceCoverageReport.Write(_coverage, _ranSeeds);
                        _coverage = null;
                    }
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(_report)))
                    if (GUILayout.Button("Copy report")) EditorGUIUtility.systemCopyBuffer = _report;
            }

            if (_coverage != null && !_coverage.IsFinished)
            {
                Rect bar = EditorGUILayout.GetControlRect(false, 18f);
                EditorGUI.ProgressBar(bar, _coverage.Total > 0 ? _coverage.Done / (float)_coverage.Total : 1f, $"{_coverage.Done} of {_coverage.Total} rooms");
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.SelectableLabel(_report, EditorStyles.textArea, GUILayout.ExpandHeight(true),
                                            GUILayout.MinHeight(EditorStyles.textArea.CalcHeight(new GUIContent(_report), position.width - 30f)));
            EditorGUILayout.EndScrollView();
        }
    }
}
