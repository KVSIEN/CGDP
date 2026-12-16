using System.Collections.Generic;
using CGD.Level;
using CGD.Map;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // The selected connection in the Map Graph window's side panel: its type, whether it is a direct
    // door or one-way, and its lock with the rooms that hold the key or terminals.
    internal sealed class MapConnectionInspector
    {
        private const int NoRoom = -1;

        // "None", then "#id Type" per node: the key room popups' options, built once per graph change.
        private string[] _roomOptions;
        private int      _roomOptionsVersion = -1;

        public void Draw(MapConnection connection, MapGraphEditorSession session)
        {
            EditorGUILayout.LabelField($"Connection #{connection.A} ↔ #{connection.B}", EditorStyles.boldLabel);
            DrawTypePopup(connection, session);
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

        public static void DrawTypePopup(MapConnection connection, MapGraphEditorSession session)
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
    }
}
