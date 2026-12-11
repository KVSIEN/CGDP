using System;
using System.Collections.Generic;
using CGD.Factions;
using CGD.Level;
using CGD.Map;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // The fields of one made-up room (RoomChoice), drawn the same in the room generator scene's
    // Inspector and the Room Lab: every part a dropdown or a field starting on Any (rolled by the
    // seed), the places listed those of the build settings. The caller updates and applies the
    // serialized object around Draw.
    public sealed class RoomChoiceFields
    {
        private const string AnyLabel = "Any";
        private static readonly string[] TierLabels = { AnyLabel, "1", "2", "3" };

        // In RoomDoorwayLink's order.
        private static readonly string[] LinkLabels =
        {
            AnyLabel, "Direct", "Corridor", "Stairs up (outside)", "Stairs down (outside)", "Stairs up (inside)", "Stairs down (inside)",
            "Stairs up (this room)", "Stairs down (room below)",
        };

        private readonly List<RoomFunction> _places = new();
        private readonly List<RoomLayout> _layouts = new();
        private readonly List<WorldForm> _forms = new();

        private readonly SerializedProperty _seed, _anyType, _type, _category, _place, _layout, _form, _setting;
        private readonly SerializedProperty _faction, _second, _section, _influence, _tier, _intensity;
        private readonly SerializedProperty _lowest, _highest, _north, _east, _south, _west;
        private readonly SerializedProperty _linkNorth, _linkEast, _linkSouth, _linkWest;
        private readonly SerializedProperty _overgrowth, _overgrowthProfile;

        // `choice`: a serialized RoomChoice.
        public RoomChoiceFields(SerializedProperty choice)
        {
            _seed      = choice.FindPropertyRelative(nameof(RoomChoice.SeedText));
            _anyType   = choice.FindPropertyRelative(nameof(RoomChoice.AnyType));
            _type      = choice.FindPropertyRelative(nameof(RoomChoice.Type));
            _category  = choice.FindPropertyRelative(nameof(RoomChoice.Category));
            _place     = choice.FindPropertyRelative(nameof(RoomChoice.Place));
            _layout    = choice.FindPropertyRelative(nameof(RoomChoice.Layout));
            _form      = choice.FindPropertyRelative(nameof(RoomChoice.Form));
            _setting   = choice.FindPropertyRelative(nameof(RoomChoice.Setting));
            _faction   = choice.FindPropertyRelative(nameof(RoomChoice.Faction));
            _second    = choice.FindPropertyRelative(nameof(RoomChoice.SecondFaction));
            _section   = choice.FindPropertyRelative(nameof(RoomChoice.Section));
            _influence = choice.FindPropertyRelative(nameof(RoomChoice.Influence));
            _tier      = choice.FindPropertyRelative(nameof(RoomChoice.Tier));
            _intensity = choice.FindPropertyRelative(nameof(RoomChoice.Intensity));
            _lowest    = choice.FindPropertyRelative(nameof(RoomChoice.LowestLevel));
            _highest   = choice.FindPropertyRelative(nameof(RoomChoice.HighestLevel));
            _north     = choice.FindPropertyRelative(nameof(RoomChoice.DoorNorth));
            _east      = choice.FindPropertyRelative(nameof(RoomChoice.DoorEast));
            _south     = choice.FindPropertyRelative(nameof(RoomChoice.DoorSouth));
            _west      = choice.FindPropertyRelative(nameof(RoomChoice.DoorWest));
            _linkNorth = choice.FindPropertyRelative(nameof(RoomChoice.LinkNorth));
            _linkEast  = choice.FindPropertyRelative(nameof(RoomChoice.LinkEast));
            _linkSouth = choice.FindPropertyRelative(nameof(RoomChoice.LinkSouth));
            _linkWest  = choice.FindPropertyRelative(nameof(RoomChoice.LinkWest));
            _overgrowth        = choice.FindPropertyRelative(nameof(RoomChoice.Overgrowth));
            _overgrowthProfile = choice.FindPropertyRelative(nameof(RoomChoice.OvergrowthProfile));
        }

        // The room generator scene keeps its seed in the choice; the Room Lab has a seed of its own.
        public bool ShowSeed { get; set; } = true;
        // Overgrowth is grown in a built level only; the Room Lab's plan doesn't show it.
        public bool ShowOvergrowth { get; set; } = true;
        // Whether rooms left on Any form are built as a world where these choices are used; empty =
        // as the build settings say (a RoomGenerator scene's LevelBuilder › Build Worlds overrides them).
        public bool? BuildsForms { get; set; }

        public void Draw(LevelBuildSettings settings, MapContentSettings content)
        {
            if (ShowSeed) DrawSeed();

            Section("Room");
            DrawCategory();
            DrawPlace(settings);
            DrawLayout(settings);
            DrawType();

            Section("Faction");
            DrawFactions(content);
            DrawForm(settings, content);
            EditorGUILayout.Slider(_influence, 0f, 1f, new GUIContent("Faction hold", "How firmly the faction holds the room: 1 its full design, toward 0.35 its frontier, where more of the plain ship shows"));
            _section.intValue = Popup("Ship section", "Which side of the ship the room is on: first class, below decks…", _section.intValue,
                                      SectionNames(content), RoomChoice.Any, RoomChoice.None);

            Section("Difficulty");
            _tier.intValue = EditorGUILayout.Popup(new GUIContent("Tier", "1 ordinary – 3 toughest"), Mathf.Clamp(_tier.intValue, 0, 3), TierLabels);
            EditorGUILayout.Slider(_intensity, 0f, 1f, new GUIContent("Intensity", "0 calm – 1 peak: how many enemies"));

            Section("Elevation");
            DrawElevation(settings);

            if (ShowOvergrowth)
            {
                Section("Ground");
                DrawOvergrowth();
            }

            Section("Doorways");
            DrawDoorways();
        }

        // "Set everything to Any" on the choice `owner` serializes; call outside the property's update.
        public static void DrawRandomizeAll(UnityEngine.Object owner, RoomChoice choice)
        {
            if (!GUILayout.Button(new GUIContent("Set everything to Any", "Every choice rolled by the seed, elevation as broad as the build allows")))
                return;
            Undo.RecordObject(owner, "Randomize room");
            choice.RandomizeAll();
            EditorUtility.SetDirty(owner);
        }

        // What a choice rolled to, its Any choices filled in, as lines for a help box.
        public static string Describe(RoomRecipe room, MapContentSettings content)
        {
            string place = room.Place != null ? NameOf(room.Place) : room.Category != RoomCategory.None ? $"any {room.Category} place" : "any place";
            if (room.Place != null && room.Layout != null) place += $": {room.Layout.DisplayName}";
            if (room.Form != null) place += $", built as {room.Form.DisplayName}";
            if (room.Form != null && room.Setting != FormSetting.Any)
                place += room.Setting switch
                {
                    FormSetting.Indoors            => " (indoors)",
                    FormSetting.OutdoorsWithPocket => " (outdoors, with a pocket)",
                    _                              => " (outdoors)",
                };
            string second = room.BreachFaction >= 0 ? $" and {FactionName(content, room.BreachFaction)}" : string.Empty;
            return $"{ObjectNames.NicifyVariableName(room.Type.ToString())}, {place}\n" +
                   $"Held by {FactionName(content, room.Faction)}{second} · {SectionName(content, room.Section)} section\n" +
                   $"Tier {room.Tier} · intensity {room.Intensity:0.00} · levels {room.LowestLevel} to {room.HighestLevel}\n" +
                   $"Doorways: {Links(room)}";
        }

        // A warning when the pinned place isn't one the build settings offer: the room would roll another.
        public static void WarnIfPlaceMissing(RoomChoice choice, LevelBuildSettings settings)
        {
            if (string.IsNullOrEmpty(choice.Place) || settings == null || choice.FindPlace(settings) != null) return;
            EditorGUILayout.HelpBox($"'{choice.Place}' is not among the build settings' places, so a place is rolled instead. Add it to the settings' Functions.",
                                    MessageType.Warning);
        }

        // --- Rows ------------------------------------------------------------------------

        private void DrawSeed()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(_seed, new GUIContent("Seed", "A number or any text: the same seed and choices always build the same room. Empty = a new room every play"));
                if (GUILayout.Button(new GUIContent("Roll", "Type a new random seed in"), EditorStyles.miniButton, GUILayout.Width(40f)))
                    _seed.stringValue = RoomChoice.NewSeedText();
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(_seed.stringValue)))
                    if (GUILayout.Button(new GUIContent("Clear", "A new room every play"), EditorStyles.miniButton, GUILayout.Width(44f)))
                        _seed.stringValue = string.Empty;
            }
        }

        private void DrawCategory()
        {
            string[] labels = Enum.GetNames(typeof(RoomCategory));
            labels[0] = AnyLabel;
            int chosen = EditorGUILayout.Popup(new GUIContent("Room type", "The kind of ship space: commercial, recreation, medical…"), _category.enumValueIndex, labels);
            if (chosen == _category.enumValueIndex) return;
            _category.enumValueIndex = chosen;
            _place.stringValue = _layout.stringValue = string.Empty;
        }

        // Only the places of the chosen room type are listed.
        private void DrawPlace(LevelBuildSettings settings)
        {
            var category = (RoomCategory)_category.enumValueIndex;
            _places.Clear();
            if (settings != null)
                foreach (RoomFunction function in settings.Functions)
                    if (function != null && (category == RoomCategory.None || function.Category == category))
                        _places.Add(function);
            _places.Sort((a, b) => string.Compare(NameOf(a), NameOf(b), StringComparison.OrdinalIgnoreCase));

            var labels = new List<string> { AnyLabel };
            foreach (RoomFunction place in _places)
                labels.Add(category == RoomCategory.None ? $"{NameOf(place)}  ({place.Category})" : NameOf(place));

            int selected = _places.FindIndex(p => p.name == _place.stringValue) + 1;
            using (new EditorGUILayout.HorizontalScope())
            {
                int chosen = EditorGUILayout.Popup(new GUIContent("Place", "Which place of that type: a bar, a pool, the bridge… Any = as a level would pick"), selected, labels.ToArray());
                if (chosen != selected)
                {
                    _place.stringValue = chosen == 0 ? string.Empty : _places[chosen - 1].name;
                    _layout.stringValue = string.Empty;
                }
                EditButton(FindPlace(settings), "Select the room function asset");
            }
        }

        // Only for a place with layouts.
        private void DrawLayout(LevelBuildSettings settings)
        {
            RoomFunction place = FindPlace(settings);
            _layouts.Clear();
            if (place != null)
                foreach (RoomLayout layout in place.Layouts)
                    if (layout != null) _layouts.Add(layout);
            if (_layouts.Count == 0) return;

            var labels = new List<string> { AnyLabel };
            foreach (RoomLayout layout in _layouts)
                labels.Add(string.IsNullOrEmpty(layout.DisplayName) ? layout.name : layout.DisplayName);

            int selected = _layouts.FindIndex(l => l.name == _layout.stringValue) + 1;
            using (new EditorGUILayout.HorizontalScope())
            {
                int chosen = EditorGUILayout.Popup(new GUIContent("Layout", "How the place is laid out and furnished. Any = by weight, as a level picks"), selected, labels.ToArray());
                _layout.stringValue = chosen == 0 ? string.Empty : _layouts[chosen - 1].name;
                EditButton(chosen == 0 ? null : _layouts[chosen - 1], "Select the room layout asset");
            }
        }

        // Selects the asset, so it can be tuned in the Inspector while the room is on show.
        private static void EditButton(UnityEngine.Object asset, string tooltip)
        {
            using (new EditorGUI.DisabledScope(asset == null))
                if (GUILayout.Button(new GUIContent("Edit", tooltip), EditorStyles.miniButton, GUILayout.Width(36f)))
                    Selection.activeObject = asset;
        }

        private void DrawType()
        {
            var labels = new List<string> { AnyLabel };
            foreach (MapNodeType type in RoomChoice.ChoosableTypes) labels.Add(ObjectNames.NicifyVariableName(type.ToString()));

            int selected = _anyType.boolValue ? 0 : Array.IndexOf(RoomChoice.ChoosableTypes, (MapNodeType)_type.intValue) + 1;
            int chosen = EditorGUILayout.Popup(new GUIContent("Encounter", "What happens in the room: a fight, a stealth room, a breach, a shop…"), Mathf.Max(0, selected), labels.ToArray());
            _anyType.boolValue = chosen == 0;
            if (chosen > 0) _type.intValue = (int)RoomChoice.ChoosableTypes[chosen - 1];
        }

        private void DrawFactions(MapContentSettings content)
        {
            var names = new List<string> { AnyLabel, "Mixed", "None (plain ship)" };
            names.AddRange(FactionNames(content));
            _faction.intValue = Popup("Faction", "Who holds the room. Any: one faction, rolled. Mixed: two factions share it, each holding a side. None: no faction, the plain ship",
                                      _faction.intValue, names.ToArray(), RoomChoice.Any, RoomChoice.Mixed, RoomChoice.None);

            bool mixed = _faction.intValue == RoomChoice.Mixed;
            bool twoHeld = !_anyType.boolValue && ((MapNodeType)_type.intValue).HasSecondFaction();
            if (!mixed && !twoHeld) return;

            var seconds = new List<string> { AnyLabel };
            seconds.AddRange(FactionNames(content));
            string label = mixed ? "Mixed with" : "Breached by";
            _second.intValue = Popup(label, "The faction sharing the room; it comes in through the first doorway. Any = rolled, never the holder",
                                     _second.intValue, seconds.ToArray(), RoomChoice.Any);
        }

        // The worlds of the chosen faction's design, or of every design while the faction is Any
        // (a pinned form then rolls its own faction). Hidden while no design has forms.
        private void DrawForm(LevelBuildSettings settings, MapContentSettings content)
        {
            _forms.Clear();
            int faction = _faction.intValue;
            if (settings != null)
                foreach (FactionDesign design in settings.FactionDesigns)
                {
                    if (design == null) continue;
                    if (faction >= 0 && (content == null || faction >= content.Factions.Count || design.Faction != content.Factions[faction])) continue;
                    foreach (FormPreference preference in design.Forms)
                        if (preference?.Form != null && !_forms.Contains(preference.Form)) _forms.Add(preference.Form);
                }
            if (_forms.Count == 0) return;

            bool buildsForms = BuildsForms ?? settings.BuildWorldForms;
            var labels = new List<string> { buildsForms ? AnyLabel : $"{AnyLabel} (forms off: the ship's place)" };
            foreach (WorldForm form in _forms) labels.Add(form.DisplayName);

            int selected = _forms.FindIndex(f => f.name == _form.stringValue) + 1;
            using (new EditorGUILayout.HorizontalScope())
            {
                int chosen = EditorGUILayout.Popup(new GUIContent("Form", "Which of the faction's worlds the room is built as: highlands, a vertical city, a misty street… Any = by weight, as a level picks when the build settings' Build World Forms is on"),
                                                   selected, labels.ToArray());
                _form.stringValue = chosen == 0 ? string.Empty : _forms[chosen - 1].name;
                EditButton(chosen == 0 ? null : _forms[chosen - 1], "Select the world form asset");
            }
            EditorGUILayout.PropertyField(_setting, new GUIContent("Setting", "Whether the room is one of its world's interiors or out in its outside (World Form › Outside: streets, a city plaza), its place one of its sites. Outdoors With Pocket: with a part built as the reality's other world (World Form › Pocket) where the world has one. Any = as a level picks"));
        }

        private void DrawElevation(LevelBuildSettings settings)
        {
            _lowest.intValue = FloorLevelFields.Lowest(new GUIContent("Lowest level", "How far the floor may sink below the doorways' level (0): sunken floors and craters at -1, stepped pits and deeper tiers below, as deep as wanted. Starts on the build settings' Lowest Level"),
                                                       _lowest.intValue, settings);
            _highest.intValue = FloorLevelFields.Highest(new GUIContent("Highest level", "How far the floor may rise above the doorways' level (0): platforms and mounds at 1, second tiers at 2, taller tiers above, as high as wanted where the ceiling allows. Starts on the build settings' Highest Level. Footbridges stand over the floor whatever this says"),
                                                         _highest.intValue, settings);
            if (FloorLevelFields.IsFlat(_lowest.intValue, _highest.intValue, settings))
                EditorGUILayout.LabelField(" ", "Flat: the whole floor at the doorways' level", EditorStyles.miniLabel);
            else
                EditorGUILayout.LabelField(" ", "Used by places whose layouts raise or sink floor", EditorStyles.miniLabel);
        }

        private void DrawOvergrowth()
        {
            EditorGUILayout.PropertyField(_overgrowth, new GUIContent("Overgrowth",
                "Faction: what the room's factions grow (Faction Design › Overgrowth), none for most. None: bare floor. Profile: the profile below, all over the room, whoever holds it"));
            if ((RoomOvergrowth)_overgrowth.enumValueIndex != RoomOvergrowth.Profile) return;

            EditorGUILayout.PropertyField(_overgrowthProfile, new GUIContent("Profile", "An Overgrowth Profile asset (Create › CGD › Level › Overgrowth Profile)"));
            if (_overgrowthProfile.objectReferenceValue == null)
                EditorGUILayout.HelpBox("With no profile the floor stays bare.", MessageType.Info);
        }

        private void DrawDoorways()
        {
            Door(_north, _linkNorth, "North");
            Door(_east, _linkEast, "East");
            Door(_south, _linkSouth, "South");
            Door(_west, _linkWest, "West");
            EditorGUILayout.HelpBox("Each doorway leads to a room of its own, rolled by the seed. The first is the way in; none of them has a doorway but this one. " +
                                    "Direct: the rooms share the doorway. Corridor: a hallway between them, which can climb to a raised entrance. " +
                                    "Stairs up / down: the neighbour stands right over or under the room, a deck away. Outside: a stairwell beside the two rooms, " +
                                    "a short corridor to each. Inside: a stair core in both rooms, a doorway into each, with a walk all round it.", MessageType.None);
            if (!_north.boolValue && !_east.boolValue && !_south.boolValue && !_west.boolValue)
                EditorGUILayout.HelpBox("With no doorway the room has no way in: it is built with its walls closed.", MessageType.Warning);
        }

        // A side's toggle, and how its neighbour is joined while it has a doorway.
        private static void Door(SerializedProperty door, SerializedProperty link, string label)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                door.boolValue = GUILayout.Toggle(door.boolValue, label, EditorStyles.miniButton, GUILayout.Width(EditorGUIUtility.labelWidth - 4f));
                using (new EditorGUI.DisabledScope(!door.boolValue))
                    link.enumValueIndex = EditorGUILayout.Popup(link.enumValueIndex, LinkLabels);
            }
        }

        // How each doorway's neighbour came out joined, e.g. "N stairs up (outside) · E direct".
        private static string Links(RoomRecipe room)
        {
            var parts = new List<string>();
            if (room.DoorNorth) parts.Add("N " + LinkLabels[(int)room.LinkNorth].ToLowerInvariant());
            if (room.DoorEast)  parts.Add("E " + LinkLabels[(int)room.LinkEast].ToLowerInvariant());
            if (room.DoorSouth) parts.Add("S " + LinkLabels[(int)room.LinkSouth].ToLowerInvariant());
            if (room.DoorWest)  parts.Add("W " + LinkLabels[(int)room.LinkWest].ToLowerInvariant());
            return parts.Count == 0 ? "none" : string.Join(" · ", parts);
        }

        // --- Helpers ---------------------------------------------------------------------

        private static void Section(string title)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        // A popup whose first options stand for the given special values, then one per index from 0.
        private static int Popup(string label, string tooltip, int value, string[] options, params int[] specials)
        {
            int selected = Array.IndexOf(specials, value);
            if (selected < 0) selected = value >= 0 && value + specials.Length < options.Length ? value + specials.Length : 0;
            int chosen = EditorGUILayout.Popup(new GUIContent(label, tooltip), selected, options);
            return chosen < specials.Length ? specials[chosen] : chosen - specials.Length;
        }

        private RoomFunction FindPlace(LevelBuildSettings settings)
        {
            if (settings == null || string.IsNullOrEmpty(_place.stringValue)) return null;
            foreach (RoomFunction function in settings.Functions)
                if (function != null && function.name == _place.stringValue) return function;
            return null;
        }

        private static string NameOf(RoomFunction function) =>
            string.IsNullOrEmpty(function.DisplayName) ? function.name : function.DisplayName;

        private static List<string> FactionNames(MapContentSettings content)
        {
            var names = new List<string>();
            if (content != null)
                for (int i = 0; i < content.Factions.Count; i++) names.Add(FactionName(content, i));
            return names;
        }

        // Each section with the side of the ship it puts the room on.
        private static string[] SectionNames(MapContentSettings content)
        {
            var names = new List<string> { AnyLabel, "None (the place's usual side)" };
            if (content != null)
                for (int i = 0; i < content.Sections.Count; i++)
                {
                    MapSectionDefinition section = content.Sections[i];
                    names.Add(section != null ? $"{section.DisplayName} ({RoomSampleChecks.SideName(section.Side)})" : $"Section {i}");
                }
            return names.ToArray();
        }

        private static string FactionName(MapContentSettings content, int index)
        {
            if (content == null || index < 0 || index >= content.Factions.Count) return "no faction";
            FactionDefinition faction = content.Factions[index];
            return faction != null ? faction.DisplayName : $"Faction {index}";
        }

        private static string SectionName(MapContentSettings content, int index)
        {
            if (content == null || index < 0 || index >= content.Sections.Count) return "no";
            MapSectionDefinition section = content.Sections[index];
            return section != null ? section.DisplayName : $"Section {index}";
        }
    }
}
