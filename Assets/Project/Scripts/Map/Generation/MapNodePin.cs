using UnityEngine;

namespace CGD.Map
{
    // A locked node carried into a regeneration: the new map gets a node of this type
    // at the closest matching depth, with the same intensity, category and pinned place (and layout,
    // world form and setting; a form is built only if the new map's holder has it). Pins describe *what*
    // the node is and roughly *where* in the run it sits, not its id — ids and layout
    // change with every seed.
    public readonly struct MapNodePin
    {
        public MapNodePin(MapNodeType type, float progress, bool onMainPath, float intensity,
                          RoomCategory category = RoomCategory.None, IRoomPlace place = null, ScriptableObject layout = null,
                          ScriptableObject form = null, FormSetting setting = FormSetting.Any)
        {
            Type       = type;
            Progress   = progress;
            OnMainPath = onMainPath;
            Intensity  = intensity;
            Category   = category;
            Place      = place;
            Layout     = layout;
            Form       = form;
            Setting    = setting;
        }

        public MapNodeType Type       { get; }
        public float       Progress   { get; }
        public bool        OnMainPath { get; }
        public float       Intensity  { get; }
        public RoomCategory Category  { get; }
        public IRoomPlace  Place      { get; }
        // The place's pinned layout, if any (MapNode.Layout).
        public ScriptableObject Layout { get; }
        // The pinned world and whether the room is out in it (MapNode.Form, MapNode.FormSetting).
        public ScriptableObject Form { get; }
        public FormSetting Setting { get; }
    }
}
