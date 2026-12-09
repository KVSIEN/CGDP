using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Switches on the props' own lights (PracticalLight) wherever the world they stand in is lit by
    // them (AtmosphereProfile › Lit By Props): VOID's street lamps, candles and fires, the torches in
    // a cave mouth standing in the highlands (a pocket's world is its own, LevelRoom.FormAt). Run
    // once the rooms are furnished; props of any other world keep their lamps dark.
    public static class PracticalLights
    {
        private static readonly List<PracticalLight> Found = new();

        // `roomObjects`: what was placed in each room, by room id; `level`: the level's root, which
        // the layout's tiles are laid out in. Returns how many came on.
        public static int SwitchOn(LevelLayout layout, Transform level, IReadOnlyDictionary<int, List<GameObject>> roomObjects)
        {
            int count = 0;
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (!roomObjects.TryGetValue(room.Node.Id, out List<GameObject> placed)) continue;
                bool pockets = room.Structure != null && room.Structure.Pockets.Count > 0;
                if (!pockets && !IsLitByProps(room.Form)) continue;

                foreach (GameObject prop in placed)
                {
                    if (prop == null) continue;
                    WorldForm form = pockets ? room.FormAt(layout.TileAtLocal(level.InverseTransformPoint(prop.transform.position))) : room.Form;
                    if (!IsLitByProps(form)) continue;
                    prop.GetComponentsInChildren(true, Found);
                    foreach (PracticalLight light in Found) light.SwitchOn();
                    count += Found.Count;
                }
            }
            Found.Clear();
            return count;
        }

        private static bool IsLitByProps(WorldForm form) => form != null && form.Atmosphere != null && form.Atmosphere.LitByProps;
    }
}
