using System.Collections.Generic;

namespace CGD.Level
{
    // Hides the faces no one can ever see, as block games do: where two solid pieces are pressed
    // together, the face of each against the other lies exactly where the other's does, facing it,
    // so both are left out of the meshes. Works across builders, so a room's floor and the corridor
    // floor beside it (different meshes, different materials) still lose the faces between them.
    //
    // Only faces that cover exactly the same patch count: one that is only partly covered (a wall's
    // end pushed into another wall) is kept, as cutting it up would cost more than it saves.
    // Removing a face from a solid's collider as well is safe: no one can reach it to hit it.
    // Pass only builders that are drawn: hiding a face against an invisible piece opens a hole.
    public static class HiddenFaceCuller
    {
        // Returns how many faces were hidden.
        public static int Cull(IEnumerable<BoxMeshBuilder> builders)
        {
            var byPlace = new Dictionary<FacePlace, List<(BoxMeshBuilder Builder, int Index)>>();
            foreach (BoxMeshBuilder builder in builders)
            {
                IReadOnlyList<BoxFace> faces = builder.Faces;
                for (int i = 0; i < faces.Count; i++)
                {
                    var place = new FacePlace(faces[i]);
                    if (!byPlace.TryGetValue(place, out var sharing)) byPlace[place] = sharing = new List<(BoxMeshBuilder, int)>(1);
                    sharing.Add((builder, i));
                }
            }

            int hidden = 0;
            foreach (List<(BoxMeshBuilder Builder, int Index)> sharing in byPlace.Values)
                if (sharing.Count > 1) hidden += HidePairs(sharing);
            return hidden;
        }

        // Pairs off the faces in one place that face each other and hides both of each pair. A face
        // left without a partner (three pieces meeting, or two facing the same way) stays.
        private static int HidePairs(List<(BoxMeshBuilder Builder, int Index)> sharing)
        {
            int hidden = 0;
            var paired = new bool[sharing.Count];
            for (int i = 0; i < sharing.Count; i++)
            {
                if (paired[i]) continue;
                BoxFace face = sharing[i].Builder.Faces[sharing[i].Index];
                for (int j = i + 1; j < sharing.Count; j++)
                {
                    if (paired[j] || !face.FacesAway(sharing[j].Builder.Faces[sharing[j].Index])) continue;

                    paired[i] = paired[j] = true;
                    sharing[i].Builder.Hide(sharing[i].Index);
                    sharing[j].Builder.Hide(sharing[j].Index);
                    hidden += 2;
                    break;
                }
            }
            return hidden;
        }
    }
}
