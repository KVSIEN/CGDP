using System.Collections.Generic;
using CGD.Level;
using CGD.Map;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // The selected node in the Map Graph window's side panel: its type, place, layout, world, faction,
    // section and analysis, then its connections.
    internal sealed class MapNodeInspector
    {
        private readonly List<int> _neighbors = new();

        public void Draw(MapNode node, MapGraphEditorSession session)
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

                    MapConnectionInspector.DrawTypePopup(connection, session);

                    if (GUILayout.Button("×", GUILayout.Width(20f)))
                    {
                        session.Disconnect(node.Id, neighborId);
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }
    }
}
