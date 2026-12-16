using CGD.Expedition;

namespace CGD.DevTools
{
    // /save: the ship save, shown, written now or wiped.
    internal sealed class DevSaveCommand
    {
        private static readonly string[] Verbs = { "info", "write", "wipe" };

        public void Register(DevConsole console) =>
            console.Register("save", "[info|write|wipe]", "Show the ship save, write it now, or wipe it for a fresh start", Run,
                example: "/save wipe", complete: (_, i) => i == 0 ? Verbs : null);

        private static string Run(string[] args)
        {
            ExpeditionSession session = ExpeditionSession.Instance;
            if (session == null) return "No ExpeditionSession — the scene needs the GameFlow prefab.";

            ShipPersistence save = session.Persistence;
            if (save == null) return "Saving is off: assign an ItemCatalog on ExpeditionSession (and tick Save In Editor to save in the editor).";

            string verb = args.Length > 0 ? args[0] : "info";
            if (DevArgs.Is(verb, "write"))
                return save.Save() ? $"Saved to {save.Path}{SkippedNote(save.SkippedOnSave, "left out")}" : $"Couldn't write {save.Path}.";
            if (DevArgs.Is(verb, "wipe"))
            {
                save.Wipe();
                return "Ship hold and kit emptied, save deleted.";
            }
            if (!DevArgs.Is(verb, "info")) throw new UsageException();

            string loaded = save.LastLoad switch
            {
                ShipLoadResult.Loaded   => $"loaded at start{SkippedNote(save.SkippedOnLoad, "couldn't be restored")}",
                ShipLoadResult.SetAside => "unreadable at start, moved aside (*.unreadable)",
                _                       => "none at start",
            };
            return $"{save.Path}\nSave: {loaded}. {(save.IsDirty ? "Unsaved changes." : "Up to date.")}";
        }

        private static string SkippedNote(int skipped, string what) => skipped > 0 ? $" ({skipped} entries {what})" : string.Empty;
    }
}
