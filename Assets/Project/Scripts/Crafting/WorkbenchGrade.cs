using System;
using CGD.Items;

namespace CGD.Crafting
{
    // What a workbench is in a room of one tier: its name, and the highest recipe tier it crafts.
    [Serializable]
    public struct WorkbenchGrade
    {
        public string   Label;
        public ItemTier MaxTier;

        public WorkbenchGrade(string label, ItemTier maxTier)
        {
            Label   = label;
            MaxTier = maxTier;
        }
    }
}
