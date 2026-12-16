using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // Side panel of the Map Graph window: the selected node or connection, then a
    // summary of the whole graph with rule counts, validation issues and generator
    // warnings. Each part is its own inspector.
    public class MapGraphInspectorPanel
    {
        private readonly MapNodeInspector       _node       = new();
        private readonly MapConnectionInspector _connection = new();
        private Vector2 _scroll;

        public void Draw(Rect rect, MapGraphEditorSession session)
        {
            GUILayout.BeginArea(rect, EditorStyles.helpBox);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            if (session.SelectedNode is { } node)
                _node.Draw(node, session);
            else if (session.SelectedConnection is { } connection)
                _connection.Draw(connection, session);
            else
                EditorGUILayout.HelpBox(
                    "Click a node or connection to inspect it.\n" +
                    "Shift-drag between nodes to connect them. Right-click for more.",
                    MessageType.None);

            EditorGUILayout.Space();
            MapSummaryInspector.Draw(session);

            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
