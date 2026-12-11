using CGD.Level;
using CGD.Map;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // The room generator's Inspector: the room's fields (RoomChoiceFields, drawn the same in
    // the Room Lab), each starting on Any (rolled by the seed), so pressing Play with nothing set
    // builds a random room and pinning a few builds the room wanted. The places listed are those
    // of the LevelBuilder on the same object. While playing it says what the room came out as.
    [CustomEditor(typeof(RoomGenerator))]
    public class RoomGeneratorEditor : UnityEditor.Editor
    {
        private SerializedProperty _playAs, _content, _player, _spectator;
        private RoomChoiceFields _fields;

        private void OnEnable()
        {
            _playAs    = serializedObject.FindProperty("_playAs");
            _content   = serializedObject.FindProperty("_content");
            _player    = serializedObject.FindProperty("_player");
            _spectator = serializedObject.FindProperty("_spectatorCamera");
            _fields    = new RoomChoiceFields(serializedObject.FindProperty("_room"));
        }

        public override void OnInspectorGUI()
        {
            var generator = (RoomGenerator)target;
            LevelBuildSettings settings = generator.TryGetComponent(out LevelBuilder builder) ? builder.SettingsAsset : null;
            var content = _content.objectReferenceValue as MapContentSettings;

            serializedObject.Update();
            if (Application.isPlaying) DrawBuilt(generator, content);

            EditorGUILayout.PropertyField(_playAs, new GUIContent("Play as", "Player: stand in the room. Spectator: the Player is switched off and the spectator camera looks round the room, as in the AI Simulator"));
            _fields.BuildsForms = builder != null ? builder.BuildsWorldForms : (bool?)null;
            _fields.Draw(settings, content);
            serializedObject.ApplyModifiedProperties();
            RoomChoiceFields.WarnIfPlaceMissing(generator.Choice, settings);

            EditorGUILayout.Space(8f);
            RoomChoiceFields.DrawRandomizeAll(generator, generator.Choice);
            using (new EditorGUI.DisabledScope(settings == null))
                if (GUILayout.Button(new GUIContent("Open in Room Lab", "The same room in the Room Lab: these choices and seed (while playing, the seed this room was built from), so its plan, checks and next seeds can be looked at")))
                    OpenInRoomLab(generator, builder, settings, content);

            serializedObject.Update();
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Scene", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_content);
            EditorGUILayout.PropertyField(_player);
            EditorGUILayout.PropertyField(_spectator);
            if (settings == null)
                EditorGUILayout.HelpBox("Put this on the same object as the LevelBuilder (with its Settings set) to list the places to choose from.", MessageType.Info);

            serializedObject.ApplyModifiedProperties();
        }

        // With no seed typed, a room built while playing hands over the seed it rolled, and before
        // Play a fresh one (the Lab needs a seed to show a room). The Lab builds with the settings
        // asset, so a room built as a world (LevelBuilder › Build Worlds) hands over its world and
        // setting pinned, and the Lab shows the same room.
        private static void OpenInRoomLab(RoomGenerator generator, LevelBuilder builder, LevelBuildSettings settings, MapContentSettings content)
        {
            RoomChoice choice = generator.Choice.Clone();
            bool built = Application.isPlaying && generator.Recipe != null;
            string seed = !string.IsNullOrWhiteSpace(choice.SeedText) ? choice.SeedText
                        : built ? generator.Seed.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        : RoomChoice.NewSeedText();
            if (built) PinBuiltWorld(choice, builder);
            RoomLabWindow.OpenChoice(choice, seed, settings, content);
            GUIUtility.ExitGUI();
        }

        private static void PinBuiltWorld(RoomChoice choice, LevelBuilder builder)
        {
            if (builder == null || builder.Layout == null || !builder.Layout.Rooms.TryGetValue(RoomRecipeGraph.RoomId, out LevelRoom room) || room.Form == null) return;
            choice.Form    = room.Form.name;
            choice.Setting = !room.Outdoors ? FormSetting.Indoors
                           : room.Pocket != null ? FormSetting.OutdoorsWithPocket
                           : FormSetting.Outdoors;
        }

        // What the room rolled to, while playing: the choices left to Any, filled in.
        private static void DrawBuilt(RoomGenerator generator, MapContentSettings content)
        {
            if (GUILayout.Button(new GUIContent("New room (F5)", "Builds the scene again with a new seed, keeping every pinned choice")))
            {
                generator.Regenerate();
                return;
            }

            RoomRecipe room = generator.Recipe;
            if (room == null) return;

            EditorGUILayout.HelpBox(
                $"Built (seed {generator.Seed.Value}): {RoomChoiceFields.Describe(room, content)}\n" +
                "Changes made while playing are lost when play stops; set the room up before pressing Play.",
                MessageType.None);
            DrawSubrooms(generator);
        }

        // The named places inside the built room (a kitchen's cooking area, prep area and walk-in fridge) and
        // the floor levels it climbs through; the same names float over them in the Scene view.
        private static void DrawSubrooms(RoomGenerator generator)
        {
            if (!generator.TryGetComponent(out LevelBuilder builder) || builder.Layout == null || !builder.Layout.Rooms.TryGetValue(RoomRecipeGraph.RoomId, out LevelRoom built) || built.Structure == null) return;

            var lines = new System.Text.StringBuilder();
            foreach (StructureSpace space in built.Structure.Spaces)
            {
                if (!space.HasArea || string.IsNullOrEmpty(space.Name)) continue;
                lines.Append("• ").Append(space.Name).Append(" · ").Append(space.Area.width).Append(" × ").Append(space.Area.height).Append(" tiles");
                if (space.Function != null) lines.Append(" · ").Append(space.Function.DisplayName);
                lines.Append('\n');
            }
            if (lines.Length == 0) lines.Append("No subrooms. ");
            int low = 0, high = 0;
            foreach (Vector2Int tile in built.Footprint.Tiles)
            {
                low = Mathf.Min(low, built.Structure.LevelOf(tile));
                high = Mathf.Max(high, built.Structure.LevelOf(tile));
            }
            lines.Append(low == 0 && high == 0 ? "Flat floor" : $"Floor levels {low} to {high}");
            lines.Append('\n').Append(RoomFits(built));
            EditorGUILayout.HelpBox("Subrooms\n" + lines, MessageType.None);
        }

        // How far the built room's floor could go, and what holds it there: the range asked for, a
        // deck below (DeckClearance) and its own ceiling (headroom).
        private static string RoomFits(LevelRoom built)
        {
            int lowest = built.Structure.LowestLevel;
            int highest = Mathf.Min(built.Structure.HighestLevel, RoomElevation.HighestUnder(built.WallHeight));
            string why = highest < built.Structure.HighestLevel ? $" (ceiling {built.WallHeight:0.#} m)" : string.Empty;
            return $"Room for levels {lowest} to {highest}{why}";
        }
    }
}
