using UnityEngine;

namespace CGD.Combat
{
    // What something is, as other systems see it: a Machine, Flammable, Insulated... Compared by
    // asset, so making a new tag is making a new asset. For now a tag only changes how its holder
    // takes each kind of status; reactions between statuses and tags come later.
    [CreateAssetMenu(fileName = "GameplayTag", menuName = "CGD/Combat/Gameplay Tag")]
    public class GameplayTag : ScriptableObject
    {
        [TextArea] public string Description;
        [Tooltip("How its holder takes each kind of status. Kinds left out are taken as dealt")]
        public StatusAffinity[] Affinities = System.Array.Empty<StatusAffinity>();

        // Its effect on how `element` lands, added to what earlier tags made of it.
        public StatusResponse Shape(StatusResponse response, StatusElement element)
        {
            if (Affinities == null) return response;
            foreach (StatusAffinity affinity in Affinities)
                if (affinity != null && affinity.Element == element) response = response.With(affinity);
            return response;
        }
    }
}
