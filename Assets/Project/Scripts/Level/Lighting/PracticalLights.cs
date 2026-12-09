using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Switches on the props' own lights (PracticalLight) in every room whose world is lit by them
    // (AtmosphereProfile › Lit By Props): VOID's street lamps, candles and fires. Run once the
    // rooms are furnished; a room of any other world keeps its lamps dark.
    public static class PracticalLights
    {
        private static readonly List<PracticalLight> Found = new();

        // `roomObjects`: what was placed in each room, by room id. Returns how many came on.
        public static int SwitchOn(LevelLayout layout, IReadOnlyDictionary<int, List<GameObject>> roomObjects)
        {
            int count = 0;
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                AtmosphereProfile atmosphere = room.Form != null ? room.Form.Atmosphere : null;
                if (atmosphere == null || !atmosphere.LitByProps || !roomObjects.TryGetValue(room.Node.Id, out List<GameObject> placed)) continue;

                foreach (GameObject prop in placed)
                {
                    if (prop == null) continue;
                    prop.GetComponentsInChildren(true, Found);
                    foreach (PracticalLight light in Found) light.SwitchOn();
                    count += Found.Count;
                }
            }
            Found.Clear();
            return count;
        }
    }
}
