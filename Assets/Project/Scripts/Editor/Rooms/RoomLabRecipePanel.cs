using CGD.Level;
using CGD.Map;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // The Room Lab's left panel: what room to build. A made-up room is set up with the room
    // generator scene's own fields (RoomChoiceFields) — anything left on Any is rolled by the
    // seed, as there — and a map room is picked from a saved graph. Returns true when the recipe
    // changed.
    public class RoomLabRecipePanel
    {
        private static readonly string[] Sources = { "Made up", "From a map" };

        private Vector2 _scroll;
        private RoomChoiceFields _fields;
        private SerializedObject _fieldsOf;

        // `window`: the Room Lab window serialized, whose recipe's room the fields edit.
        public bool Draw(Rect rect, ref RoomLabRecipe recipe, SerializedObject window)
        {
            EditorGUI.BeginChangeCheck();
            GUILayout.BeginArea(rect);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUIUtility.labelWidth = 90f;

            recipe.Source = (RoomLabRecipe.SourceKind)GUILayout.Toolbar((int)recipe.Source, Sources);
            EditorGUILayout.Space(4f);
            recipe.BuildSettings = (LevelBuildSettings)EditorGUILayout.ObjectField(
                new GUIContent("Build with", "The Level Build Settings a level would use: room size, shapes, functions, faction designs"),
                recipe.BuildSettings, typeof(LevelBuildSettings), false);
            recipe.BuildWorlds = EditorGUILayout.Toggle(PreviewBuildSettings.Label, recipe.BuildWorlds);
            EditorGUILayout.Space(4f);

            if (recipe.Source == RoomLabRecipe.SourceKind.MapRoom) DrawMapRoom(ref recipe);
            else DrawRecipe(recipe, window);

            EditorGUIUtility.labelWidth = 0f;
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
            return EditorGUI.EndChangeCheck();
        }

        private void DrawRecipe(RoomLabRecipe recipe, SerializedObject window)
        {
            recipe.Content = (MapContentSettings)EditorGUILayout.ObjectField(
                new GUIContent("Content", "The map content whose factions and ship sections the room can be given"),
                recipe.Content, typeof(MapContentSettings), false);

            window.Update();
            if (_fieldsOf != window)
            {
                _fields = new RoomChoiceFields(window.FindProperty("_recipe").FindPropertyRelative(nameof(RoomLabRecipe.Room)))
                {
                    ShowSeed       = false,   // the toolbar's
                    ShowOvergrowth = false,   // grown in a built level only
                };
                _fieldsOf = window;
            }
            _fields.Draw(recipe.Settings, recipe.Content);
            window.ApplyModifiedProperties();
            RoomChoiceFields.WarnIfPlaceMissing(recipe.Room, recipe.BuildSettings);

            EditorGUILayout.Space(6f);
            if (recipe.Settings != null)
                EditorGUILayout.HelpBox($"Seed {recipe.Seed} rolls: {RoomChoiceFields.Describe(recipe.Resolve(recipe.Seed), recipe.Content)}", MessageType.None);
            RoomChoiceFields.DrawRandomizeAll(window.targetObject, recipe.Room);
        }

        private static void DrawMapRoom(ref RoomLabRecipe recipe)
        {
            recipe.Graph = (MapGraphAsset)EditorGUILayout.ObjectField("Map graph", recipe.Graph, typeof(MapGraphAsset), false);
            MapGraph graph = recipe.Graph != null ? recipe.Graph.Graph : null;
            if (graph == null || graph.Nodes.Count == 0)
            {
                EditorGUILayout.HelpBox("Pick a Map Graph asset that has been generated (Window › CGD › Map Graph).", MessageType.Info);
                return;
            }

            var ids = new int[graph.Nodes.Count];
            var names = new string[graph.Nodes.Count];
            for (int i = 0; i < graph.Nodes.Count; i++)
            {
                MapNode node = graph.Nodes[i];
                ids[i]   = node.Id;
                names[i] = $"#{node.Id} {node.Type}{(node.Place != null ? $" — {node.Place.DisplayName}" : "")}";
            }
            int current = System.Array.IndexOf(ids, recipe.NodeId);
            recipe.NodeId = ids[Mathf.Max(0, EditorGUILayout.Popup("Room", Mathf.Max(0, current), names))];

            EditorGUILayout.HelpBox($"Built exactly as the level builds it: the whole graph laid out with its seed ({recipe.Graph.SeedText}), its corridors and neighbours included.",
                                    MessageType.None);
            if (GUILayout.Button(new GUIContent("Try variations of this room", "Copy this room into a made-up recipe: same type, place, faction, tier, doorway sides and how each is joined, free to change")))
            {
                if (graph.TryGetNode(recipe.NodeId, out MapNode node))
                {
                    RoomLabRecipe copy = RoomLabRecipe.FromMapNode(recipe.Graph, node, recipe.BuildSettings, recipe.BuildWorlds);
                    copy.Graph  = recipe.Graph;
                    copy.NodeId = recipe.NodeId;
                    recipe = copy;
                    GUI.changed = true;
                }
            }
        }
    }
}
