using System.Collections.Generic;
using CGD.Level;
using CGD.Map;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // The side panel's summary of the whole graph: rule counts, objectives, layers, run modifiers,
    // validation issues and the generator's warnings.
    internal static class MapSummaryInspector
    {
        private static readonly MapNodeType[] NodeTypes = (MapNodeType[])System.Enum.GetValues(typeof(MapNodeType));

        public static void Draw(MapGraphEditorSession session)
        {
            MapGraph              graph    = session.Graph;
            MapGraphAnalysis      analysis = session.Analysis;
            MapContentSettings    content  = session.Asset.Content;
            MapLayoutSettings     layout   = session.Asset.Layout;

            EditorGUILayout.LabelField("Graph", EditorStyles.boldLabel);
            session.BuildSettings = (LevelBuildSettings)EditorGUILayout.ObjectField(
                new GUIContent("Preview with", "The level build settings every preview uses: room places and enemies on the cards, objectives and the blueprint"),
                session.BuildSettings, typeof(LevelBuildSettings), false);
            session.BuildWorlds = EditorGUILayout.Toggle(PreviewBuildSettings.Label, session.BuildWorlds);
            EditorGUILayout.LabelField("Seed", session.Asset.SeedText);
            EditorGUILayout.LabelField("Layout", layout != null
                ? $"{layout.name}  ({layout.MinRoomCount}–{layout.MaxRoomCount} rooms)"
                : "—");
            EditorGUILayout.LabelField("Nodes / Connections", $"{graph.Nodes.Count} / {graph.Connections.Count}");
            EditorGUILayout.LabelField("Main path", analysis.ExitReachable ? $"{analysis.MainPath.Count} nodes" : "Exit unreachable");
            EditorGUILayout.LabelField("Branches", analysis.BranchCount.ToString());
            MapRunTuning tuning = session.Tuning;
            DrawModifiers(session, tuning);
            MapFactionMix factionMix = session.FactionMix;
            EditorGUILayout.LabelField("Faction mix", factionMix != null ? factionMix.DisplayName : "—");

            DrawObjectives(session);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Node types", EditorStyles.miniBoldLabel);
            foreach (MapNodeType type in NodeTypes)
            {
                MapNodeTypeRule rule = content != null ? content.GetRule(type) : null;
                string limits = rule != null ? $"  ({tuning.Min(rule)}–{tuning.Max(rule)})" : "";
                EditorGUILayout.LabelField(type.ToString(), $"{graph.CountOf(type)}{limits}");
            }

            DrawLayers(session);
            DrawIssues(session);
            DrawMessages("Last generation", session.Asset.GenerationWarnings, MessageType.Info, null);
        }

        // The objectives a level built from this graph would get, each step a link that
        // selects and centres its room.
        private static void DrawObjectives(MapGraphEditorSession session)
        {
            MapObjectivePreview preview = session.Objectives;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Objectives", EditorStyles.miniBoldLabel);
            preview.Settings = (MapObjectiveSettings)EditorGUILayout.ObjectField(
                new GUIContent("Settings", "The objective settings the level would use"), preview.Settings, typeof(MapObjectiveSettings), false);
            if (preview.Settings == null) return;

            IReadOnlyList<PlannedObjective> plan = preview.PlanFor(session);
            if (plan.Count == 0)
            {
                EditorGUILayout.LabelField("None fit this map.", EditorStyles.miniLabel);
                return;
            }

            for (int i = 0; i < plan.Count; i++)
            {
                PlannedObjective objective = plan[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    Rect swatch = GUILayoutUtility.GetRect(10f, 10f, GUILayout.Width(10f));
                    EditorGUI.DrawRect(new Rect(swatch.x, swatch.y + 3f, 10f, 10f), MapObjectivePreview.ColorOf(plan, i));
                    EditorGUILayout.LabelField($"{MapObjectivePreview.Letter(i)}  {objective.Template.Title}",
                                               objective.IsMain ? "main" : "side");
                }

                for (int s = 0; s < objective.NodeIds.Count; s++)
                {
                    int id = objective.NodeIds[s];
                    if (!session.Graph.TryGetNode(id, out MapNode node)) continue;

                    ObjectiveStepTemplate step = objective.Template.Steps[s];
                    if (GUILayout.Button($"    {s + 1}. {step.Action} in #{id} {node.Type} (tier {node.EffectiveTier})", EditorStyles.linkLabel))
                    {
                        session.SelectNode(id);
                        session.Focus(node.Position);
                    }
                }
            }
        }

        // Each generation layer can be rerolled on its own; everything else keeps its
        // numbers. Later layers still react to a changed layout.
        private static void DrawLayers(MapGraphEditorSession session)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Seed layers", EditorStyles.miniBoldLabel);

            using (new EditorGUI.DisabledScope(!session.Asset.CanGenerate))
            {
                foreach (string layer in MapGenerator.Layers)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(layer, $"variant {session.Asset.LayerVariant(layer)}");
                        if (!GUILayout.Button("Reroll", GUILayout.Width(60f))) continue;
                        if (session.ConfirmDiscardEdits()) session.RerollLayer(layer);
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        // Stored with the map: what the level announces and pays out, and what limits are
        // checked against. Regenerating rolls them afresh from the style.
        private static void DrawModifiers(MapGraphEditorSession session, MapRunTuning tuning)
        {
            var modifiers = new List<MapRunModifier>(tuning.Modifiers);
            EditorGUILayout.LabelField("Run modifiers", modifiers.Count == 0 ? "none" : "");

            for (int i = 0; i < modifiers.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                var picked = (MapRunModifier)EditorGUILayout.ObjectField(modifiers[i], typeof(MapRunModifier), false);
                bool remove = GUILayout.Button("×", GUILayout.Width(20f));
                EditorGUILayout.EndHorizontal();
                if (!EditorGUI.EndChangeCheck() && !remove) continue;

                if (remove || picked == null) modifiers.RemoveAt(i);
                else modifiers[i] = picked;
                session.SetModifiers(modifiers);
                return;
            }

            var added = (MapRunModifier)EditorGUILayout.ObjectField("Add modifier", null, typeof(MapRunModifier), false);
            if (added != null && !modifiers.Contains(added))
            {
                modifiers.Add(added);
                session.SetModifiers(modifiers);
            }
        }

        // Each issue that names a room or connection selects and centres it when clicked.
        private static void DrawIssues(MapGraphEditorSession session)
        {
            IReadOnlyList<MapGraphIssue> issues = session.Issues;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Validation", EditorStyles.miniBoldLabel);
            if (issues.Count == 0)
            {
                EditorGUILayout.LabelField("No issues.", EditorStyles.miniLabel);
                return;
            }

            foreach (MapGraphIssue issue in issues)
            {
                EditorGUILayout.HelpBox(issue.Text, MessageType.Warning);
                if (!issue.HasTarget) continue;

                Rect box = GUILayoutUtility.GetLastRect();
                EditorGUIUtility.AddCursorRect(box, MouseCursor.Link);
                if (Event.current.type != EventType.MouseDown || !box.Contains(Event.current.mousePosition)) continue;

                if (issue.Connection != null)
                {
                    session.SelectConnection(issue.Connection);
                    session.Focus(SelectionCentre(session.Graph, issue.Connection));
                }
                else
                {
                    session.SelectNode(issue.Node.Id);
                    session.Focus(issue.Node.Position);
                }
                Event.current.Use();
            }
        }

        private static Vector2 SelectionCentre(MapGraph graph, MapConnection connection)
        {
            graph.TryGetNode(connection.A, out MapNode a);
            graph.TryGetNode(connection.B, out MapNode b);
            return (a.Position + b.Position) * 0.5f;
        }

        private static void DrawMessages(string title, IReadOnlyList<string> messages, MessageType type, string emptyText)
        {
            if (messages.Count == 0 && emptyText == null) return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);

            if (messages.Count == 0)
            {
                EditorGUILayout.LabelField(emptyText, EditorStyles.miniLabel);
                return;
            }

            foreach (string message in messages)
                EditorGUILayout.HelpBox(message, type);
        }
    }
}
