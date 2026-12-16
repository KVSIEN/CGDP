using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using CGD.Combat;

namespace CGD.Editor
{
    // The ActionTimeline inspector: its events as a list you can build — add any kind of event from
    // a menu (every IActionEvent in the project shows up on its own), reorder, fold and remove them —
    // with their frames in the header and a warning for an event that would never run.
    [CustomEditor(typeof(ActionTimeline))]
    public sealed class ActionTimelineEditor : UnityEditor.Editor
    {
        private static readonly string[] EventsAndScript = { "m_Script", "Events" };

        private SerializedProperty _events;
        private SerializedProperty _totalFrames;

        private void OnEnable()
        {
            _events      = serializedObject.FindProperty("Events");
            _totalFrames = serializedObject.FindProperty("TotalFrames");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawPropertiesExcluding(serializedObject, EventsAndScript);
            EditorGUILayout.LabelField("Length", $"{_totalFrames.intValue * Time.fixedDeltaTime:0.00} s  ({_totalFrames.intValue} physics frames)");

            EditorGUILayout.Space(8f);
            DrawEvents();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawEvents()
        {
            EditorGUILayout.LabelField("Events", EditorStyles.boldLabel);

            // Up to date with the serialized list: Update() ran at the top of OnInspectorGUI.
            IActionEvent[] events = ((ActionTimeline)target).Events;

            int removeAt = -1, moveFrom = -1, moveTo = -1;
            for (int i = 0; i < _events.arraySize; i++)
            {
                SerializedProperty element = _events.GetArrayElementAtIndex(i);
                IActionEvent evt = events != null && i < events.Length ? events[i] : null;

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        element.isExpanded = EditorGUILayout.Foldout(element.isExpanded, Header(i, evt), true);
                        using (new EditorGUI.DisabledScope(i == 0))
                            if (GUILayout.Button("▲", EditorStyles.miniButtonLeft, GUILayout.Width(24f))) { moveFrom = i; moveTo = i - 1; }
                        using (new EditorGUI.DisabledScope(i == _events.arraySize - 1))
                            if (GUILayout.Button("▼", EditorStyles.miniButtonMid, GUILayout.Width(24f))) { moveFrom = i; moveTo = i + 1; }
                        if (GUILayout.Button("✕", EditorStyles.miniButtonRight, GUILayout.Width(24f))) removeAt = i;
                    }

                    if (evt != null && evt.StartFrame >= _totalFrames.intValue)
                        EditorGUILayout.HelpBox("Starts after the timeline ends, so it never runs.", MessageType.Warning);

                    if (element.isExpanded && evt != null)
                    {
                        EditorGUI.indentLevel++;
                        EditorGUILayout.PropertyField(element, GUIContent.none, true);
                        EditorGUI.indentLevel--;
                    }
                }
            }

            if (removeAt >= 0) _events.DeleteArrayElementAtIndex(removeAt);
            else if (moveFrom >= 0) _events.MoveArrayElement(moveFrom, moveTo);

            if (GUILayout.Button("Add Event")) ShowAddMenu();
        }

        private static string Header(int index, IActionEvent evt)
        {
            if (evt == null) return $"{index}  (empty)";

            string frames = evt.EndFrame < 0 ? $"frame {evt.StartFrame}" : $"frames {evt.StartFrame}–{evt.EndFrame}";
            return $"{index}  {Nicify(evt.GetType().Name)}   ·   {frames}";
        }

        private static string Nicify(string typeName) =>
            ObjectNames.NicifyVariableName(typeName.EndsWith("Event") ? typeName[..^"Event".Length] : typeName);

        private void ShowAddMenu()
        {
            var menu = new GenericMenu();
            foreach (Type type in EventTypes())
                menu.AddItem(new GUIContent(Nicify(type.Name)), false, () => Add(type));
            menu.ShowAsContext();
        }

        private void Add(Type type)
        {
            serializedObject.Update();
            int index = _events.arraySize;
            _events.arraySize++;
            // A grown array repeats its last element's reference: give the new one its own event.
            _events.GetArrayElementAtIndex(index).managedReferenceValue = Activator.CreateInstance(type);
            _events.GetArrayElementAtIndex(index).isExpanded = true;
            serializedObject.ApplyModifiedProperties();
        }

        private static IEnumerable<Type> EventTypes() =>
            TypeCache.GetTypesDerivedFrom<IActionEvent>()
                .Where(type => !type.IsAbstract && !type.IsInterface && !type.IsGenericType
                               && type.GetConstructor(Type.EmptyTypes) != null)
                .OrderBy(type => type.Name);
    }
}
