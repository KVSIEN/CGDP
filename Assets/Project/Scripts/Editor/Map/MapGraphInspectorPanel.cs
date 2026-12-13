using System.Collections.Generic;
using CGD.Level;
using CGD.Map;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // Side panel of the Map Graph window: the selected node or connection, then a
    // summary of the whole graph with rule counts, validation issues and generator
    // warnings.
    public class MapGraphInspectorPanel
    {
        private const int NoRoom = -1;

        private static readonly MapNodeType[] NodeTypes = (MapNodeType[])System.Enum.GetValues(typeof(MapNodeType));

        private readonly List<int> _neighbors = new();
        private Vector2 _scroll;

        // "None", then "#id Type" per node: the key room popups' options, built once per graph change.
        private string[] _roomOptions;
        private int      _roomOptionsVersion = -1;

        public void Draw(Rect rect, MapGraphEditorSession session)
        {
            GUILayout.BeginArea(rect, EditorStyles.helpBox);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            if (session.SelectedNode is { } node)
                DrawNode(node, session);
            else if (session.SelectedConnection is { } connection)
                DrawConnection(connection, session);
            else
                EditorGUILayout.HelpBox(
                    "Click a node or connection to inspect it.\n" +
                    "Shift-drag between nodes to connect them. Right-click for more.",
                    MessageType.None);

            EditorGUILayout.Space();
            DrawSummary(session);

            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // --- Node ------------------------------------------------------------------

        private void DrawNode(MapNode node, MapGraphEditorSession session)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"Node #{node.Id}", EditorStyles.boldLabel);
                if (GUILayout.Button(new GUIContent("Room Lab", "Open the room this node becomes in the Room Lab: its plan, furniture, sightlines and checks"),
                                     EditorStyles.miniButton, GUILayout.Width(70f)))
                    RoomLabWindow.OpenMapRoom(session.Asset, node.Id, session.BuildSettings, session.BuildWorlds);
                using (new EditorGUI.DisabledScope(!MapGraphPlayLauncher.CanPlay(session.Asset)))
                {
                    if (GUILayout.Button(new GUIContent("Play from here", "Play this graph in the MapGenerator scene, starting in this room"),
                                         EditorStyles.miniButton, GUILayout.Width(96f)))
                    {
                        MapGraphPlayLauncher.Play(session.Asset, node.Id);
                        GUIUtility.ExitGUI();
                    }
                }
            }
            if (session.IsEdited(node))
                EditorGUILayout.LabelField("Edited since generation", EditorStyles.miniLabel);

            EditorGUI.BeginChangeCheck();
            var type = (MapNodeType)EditorGUILayout.EnumPopup("Type", node.Type);
            if (EditorGUI.EndChangeCheck()) session.SetType(node, type);

            EditorGUI.BeginChangeCheck();
            bool locked = EditorGUILayout.Toggle(
                new GUIContent("Locked", "Kept (type, depth, intensity, category and pinned place) when the map is regenerated"),
                session.Asset.IsLocked(node.Id));
            if (EditorGUI.EndChangeCheck()) session.SetLocked(node, locked);

            EditorGUI.BeginChangeCheck();
            float intensity = EditorGUILayout.Slider("Intensity", node.Intensity, 0f, 1f);
            if (EditorGUI.EndChangeCheck()) session.SetIntensity(node, intensity);

            EditorGUI.BeginChangeCheck();
            int tier = EditorGUILayout.IntSlider(
                new GUIContent("Tier", "Room tier: tougher enemies, rarer resources and slightly better loot higher up"),
                node.Tier, 1, 3);
            if (EditorGUI.EndChangeCheck()) session.SetTier(node, tier);

            EditorGUI.BeginChangeCheck();
            var category = (RoomCategory)EditorGUILayout.EnumPopup(
                new GUIContent("Category", "What kind of ship space this room is. None = the level builder picks any fitting room function"),
                node.Category);
            if (EditorGUI.EndChangeCheck()) session.SetCategory(node, category);

            DrawPlace(node, session);
            DrawLayout(node, session);
            DrawFaction(node, session);
            DrawForm(node, session);
            DrawSection(node, session);

            EditorGUI.BeginChangeCheck();
            int deck = EditorGUILayout.IntField(
                new GUIContent("Deck", "The ship deck the room stands on: 0 the Start room's, 1 above, -1 below. Keep linked rooms a deck apart at most; a link between decks is a stairwell"),
                node.Deck);
            if (EditorGUI.EndChangeCheck()) session.SetDeck(node, deck);

            EditorGUI.BeginChangeCheck();
            Vector2 position = EditorGUILayout.Vector2Field("Position", node.Position);
            if (EditorGUI.EndChangeCheck()) session.SetPosition(node, position);

            DrawNodeAnalysis(node, session);
            DrawNodeConnections(node, session);
        }

        // Pins the place (a Room Function) the level builds here; "Pin current" keeps the one
        // the level would pick now, so a place you like survives a new seed.
        private static void DrawPlace(MapNode node, MapGraphEditorSession session)
        {
            using var row = new EditorGUILayout.HorizontalScope();

            EditorGUI.BeginChangeCheck();
            var place = (RoomFunction)EditorGUILayout.ObjectField(
                new GUIContent("Place", "Pin the place the level builds here (sets the category to match). Empty = picked from the category"),
                node.Place as RoomFunction, typeof(RoomFunction), false);
            if (EditorGUI.EndChangeCheck()) session.SetPlace(node, place);

            if (node.Place != null) return;
            if (!session.Rooms.TryGetRoom(session, node.Id, out LevelRoom room) || room.Function == null) return;

            if (GUILayout.Button(new GUIContent("Pin current", $"Pin {room.Function.DisplayName}, the place this room gets now"),
                                 EditorStyles.miniButton, GUILayout.Width(76f)))
                session.SetPlace(node, room.Function);
        }

        // Only under a pinned place with layouts: which arrangement the level builds.
        private static void DrawLayout(MapNode node, MapGraphEditorSession session)
        {
            if (node.Place is not RoomFunction place || place.Layouts.Count == 0) return;

            var layouts = new List<RoomLayout> { null };
            var labels  = new List<string> { "(pick by weight)" };
            foreach (RoomLayout layout in place.Layouts)
            {
                if (layout == null) continue;
                layouts.Add(layout);
                labels.Add(layout.DisplayName);
            }

            EditorGUI.BeginChangeCheck();
            int index = EditorGUILayout.Popup(new GUIContent("Layout", "Pin which of the place's arrangements the level builds. Pick = by weight from the seed"),
                                              Mathf.Max(0, layouts.IndexOf(node.Layout as RoomLayout)), labels.ToArray());
            if (EditorGUI.EndChangeCheck()) session.SetLayout(node, layouts[Mathf.Max(0, index)]);
        }

        // Only for a room held by a faction whose design has worlds: which one the room is built
        // as, and whether it is an interior or out in the world's outside (streets, a city plaza).
        private static void DrawForm(MapNode node, MapGraphEditorSession session)
        {
            MapContentSettings content = session.Asset.Content;
            LevelBuildSettings settings = session.PreviewSettings;
            if (!node.HasFaction || content == null || settings == null || node.Faction >= content.Factions.Count) return;
            FactionDesign design = settings.DesignFor(content.Factions[node.Faction]);
            if (design == null || design.Forms.Count == 0) return;

            var forms  = new List<WorldForm> { null };
            var labels = new List<string> { settings.BuildWorldForms ? "(pick by weight)" : "(none: forms off)" };
            foreach (FormPreference preference in design.Forms)
            {
                if (preference?.Form == null) continue;
                forms.Add(preference.Form);
                labels.Add(preference.Form.DisplayName);
            }

            EditorGUI.BeginChangeCheck();
            int index = EditorGUILayout.Popup(new GUIContent("Form", "Pin which of the faction's worlds the room is built as. Pinned forms are built even with the build settings' Build World Forms off"),
                                              Mathf.Max(0, forms.IndexOf(node.Form as WorldForm)), labels.ToArray());
            var setting = (FormSetting)EditorGUILayout.EnumPopup(new GUIContent("Setting", "One of the world's interiors, or out in its outside (streets, a city plaza) with its place as one of the sites there, with or without a pocket of the reality's other world. Any = as the level builder picks"),
                                                                 node.FormSetting);
            if (EditorGUI.EndChangeCheck()) session.SetForm(node, forms[Mathf.Max(0, index)], setting);
        }

        private static void DrawFaction(MapNode node, MapGraphEditorSession session)
        {
            MapContentSettings content = session.Asset.Content;
            int factionCount = content != null ? content.Factions.Count : 0;

            var options = new string[factionCount + 1];
            options[0] = "None";
            for (int i = 0; i < factionCount; i++)
                options[i + 1] = content.FactionName(i);

            EditorGUI.BeginChangeCheck();
            int faction = EditorGUILayout.Popup("Faction", node.Faction + 1, options) - 1;
            float influence = node.HasFaction
                ? EditorGUILayout.Slider("Influence", node.FactionInfluence, 0f, 1f)
                : 1f;
            if (EditorGUI.EndChangeCheck()) session.SetFaction(node, faction, influence);

            if (!node.Type.HasSecondFaction()) return;
            EditorGUI.BeginChangeCheck();
            int breach = EditorGUILayout.Popup("Breaching faction", node.BreachFaction + 1, options) - 1;
            if (EditorGUI.EndChangeCheck()) session.SetBreachFaction(node, breach);
        }

        private static void DrawSection(MapNode node, MapGraphEditorSession session)
        {
            MapContentSettings content = session.Asset.Content;
            int count = content != null ? content.Sections.Count : 0;
            if (count == 0) return;

            var options = new string[count + 1];
            options[0] = "None";
            for (int i = 0; i < count; i++)
                options[i + 1] = content.SectionName(i);

            EditorGUI.BeginChangeCheck();
            int section = EditorGUILayout.Popup("Section", node.Section + 1, options) - 1;
            if (EditorGUI.EndChangeCheck()) session.SetSection(node, section);
        }

        private static void DrawNodeAnalysis(MapNode node, MapGraphEditorSession session)
        {
            MapGraphAnalysis analysis = session.Analysis;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Analysis", EditorStyles.miniBoldLabel);

            if (!analysis.IsReachable(node.Id))
            {
                EditorGUILayout.LabelField("Unreachable from Start");
                return;
            }

            int branch = analysis.BranchOf(node.Id);
            EditorGUILayout.LabelField("Depth", $"{analysis.Depth(node.Id)}  ({analysis.Progress(node.Id):0%})");
            EditorGUILayout.LabelField("Route", analysis.IsRequired(node.Id) ? "Required" : "Optional");
            EditorGUILayout.LabelField("Placement", branch == MapGraphAnalysis.MainPathBranch ? "Main path" : $"Branch {branch + 1}");
            if (analysis.IsBehindGate(node.Id))
                EditorGUILayout.LabelField("Access", "Behind a Locked or Secret gate");

            foreach (MapConnection connection in session.Graph.Connections)
                if (connection.Type == ConnectionType.Locked && connection.HoldsKey(node.Id))
                    EditorGUILayout.LabelField(connection.UsesSingleKey ? "Holds key for" : "Holds terminal for", $"#{connection.A} ↔ #{connection.B}");
        }

        private void DrawNodeConnections(MapNode node, MapGraphEditorSession session)
        {
            session.Graph.GetNeighbors(node.Id, _neighbors);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Connections ({_neighbors.Count})", EditorStyles.miniBoldLabel);

            foreach (int neighborId in _neighbors)
            {
                MapConnection connection = session.Graph.GetConnection(node.Id, neighborId);
                string label = session.Graph.TryGetNode(neighborId, out MapNode neighbor)
                    ? $"#{neighborId} {neighbor.Type}"
                    : $"#{neighborId}";

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(label, EditorStyles.linkLabel, GUILayout.Width(110f)))
                        session.SelectNode(neighborId);

                    DrawConnectionTypePopup(connection, session);

                    if (GUILayout.Button("×", GUILayout.Width(20f)))
                    {
                        session.Disconnect(node.Id, neighborId);
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        // --- Connection ------------------------------------------------------------

        private void DrawConnection(MapConnection connection, MapGraphEditorSession session)
        {
            EditorGUILayout.LabelField($"Connection #{connection.A} ↔ #{connection.B}", EditorStyles.boldLabel);
            DrawConnectionTypePopup(connection, session);
            if (connection.Type == ConnectionType.Locked)
                DrawLock(connection, session);

            if (GUILayout.Button("Delete Connection"))
            {
                session.Disconnect(connection.A, connection.B);
                GUIUtility.ExitGUI();
            }
        }

        // A Keycard lock has one key room; a Terminal lock lists a room per terminal.
        private void DrawLock(MapConnection connection, MapGraphEditorSession session)
        {
            EditorGUI.BeginChangeCheck();
            var kind = (MapLockKind)EditorGUILayout.EnumPopup(new GUIContent("Lock", "What opens this door"), connection.Lock);
            if (EditorGUI.EndChangeCheck()) session.SetLockKind(connection, kind);

            if (connection.UsesSingleKey)
            {
                int key = connection.HasKey ? connection.KeyNodeIds[0] : NoRoom;
                DrawKeyRoomPopup(connection, session, 0, key, new GUIContent("Key room", "Where the key that opens this door is placed"));
                return;
            }

            for (int i = 0; i < connection.KeyNodeIds.Count; i++)
                DrawKeyRoomPopup(connection, session, i, connection.KeyNodeIds[i], new GUIContent($"Terminal {i + 1}", "A room holding one of the terminals; all must be switched on"));
            DrawKeyRoomPopup(connection, session, connection.KeyNodeIds.Count, NoRoom, new GUIContent("Add terminal"));
        }

        // Any node can be picked; the validator flags a key or terminal the player can't reach.
        // Picking None removes the room.
        private void DrawKeyRoomPopup(MapConnection connection, MapGraphEditorSession session, int index, int current, GUIContent label)
        {
            IReadOnlyList<MapNode> nodes = session.Graph.Nodes;
            int selected = 0;
            for (int i = 0; i < nodes.Count; i++)
                if (nodes[i].Id == current) selected = i + 1;

            EditorGUI.BeginChangeCheck();
            int picked = EditorGUILayout.Popup(label, selected, RoomOptions(session));
            if (!EditorGUI.EndChangeCheck()) return;

            if (picked == 0)
            {
                if (current != NoRoom) session.RemoveKeyRoom(connection, current);
            }
            else
            {
                session.SetKeyRoom(connection, index, nodes[picked - 1].Id);
            }
        }

        private string[] RoomOptions(MapGraphEditorSession session)
        {
            if (_roomOptions != null && _roomOptionsVersion == session.Version) return _roomOptions;

            IReadOnlyList<MapNode> nodes = session.Graph.Nodes;
            _roomOptions = new string[nodes.Count + 1];
            _roomOptions[0] = "None";
            for (int i = 0; i < nodes.Count; i++)
                _roomOptions[i + 1] = $"#{nodes[i].Id} {nodes[i].Type}";
            _roomOptionsVersion = session.Version;
            return _roomOptions;
        }

        private static void DrawConnectionTypePopup(MapConnection connection, MapGraphEditorSession session)
        {
            EditorGUI.BeginChangeCheck();
            var type = (ConnectionType)EditorGUILayout.EnumPopup(connection.Type);
            if (EditorGUI.EndChangeCheck()) session.SetConnectionType(connection, type);

            EditorGUI.BeginChangeCheck();
            bool direct = EditorGUILayout.Toggle(
                new GUIContent("Direct door", "The two rooms touch with a doorway between them instead of a hallway. Needs rooms in neighbouring grid cells; otherwise the level builds a hallway"),
                connection.Direct);
            if (EditorGUI.EndChangeCheck()) session.SetDirect(connection, direct);

            if (connection.IsGate) return;
            EditorGUI.BeginChangeCheck();
            bool oneWay = EditorGUILayout.Toggle(new GUIContent("One-way", "Opens only from the end further from Start"), connection.OneWay);
            if (EditorGUI.EndChangeCheck()) session.SetOneWay(connection, oneWay);
        }

        // --- Summary ---------------------------------------------------------------

        private static void DrawSummary(MapGraphEditorSession session)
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
