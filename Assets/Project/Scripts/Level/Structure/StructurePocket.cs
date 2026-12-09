using UnityEngine;

namespace CGD.Level
{
    // A part of a room built as another world (WorldPocketBuilder): a cave mouth in the highlands,
    // a town street in the city. Walled round, entered by one doorway, its floor built by its
    // world's outside, covered by its world's ground and dressed and lit by its world's props.
    public readonly struct StructurePocket
    {
        public StructurePocket(RectInt area, WorldForm form, Vector2Int door, Vector2Int mouth)
        {
            Area  = area;
            Form  = form;
            Door  = door;
            Mouth = mouth;
        }

        public RectInt    Area  { get; }
        public WorldForm  Form  { get; }
        // The floor tile inside its doorway, and the room's tile outside it.
        public Vector2Int Door  { get; }
        public Vector2Int Mouth { get; }

        // Under a roof of its own: its world's outside lies underground (BIO's caves and halls).
        public bool   Roofed => !Form.OutsideOpenToSky;
        public string Name   => Form.NameOf(outdoors: true);
    }
}
