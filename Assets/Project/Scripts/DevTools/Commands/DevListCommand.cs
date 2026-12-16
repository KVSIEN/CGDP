using System;
using System.Collections.Generic;

namespace CGD.DevTools
{
    // /list: what the catalog can hand out, in the words the other commands take.
    internal sealed class DevListCommand
    {
        private static readonly string[] Kinds = { "items", "weapons", "enemies", "buffs", "dodges", "projectiles", "profiles" };

        private readonly DevCatalog _catalog;

        public DevListCommand(DevCatalog catalog) => _catalog = catalog;

        public void Register(DevConsole console) =>
            console.Register("list", "items|weapons|enemies|buffs|dodges|projectiles|profiles", "Show what the catalog can hand out — the names printed are what you type", Run,
                example: "/list weapons", complete: (_, i) => i == 0 ? Kinds : null);

        private string Run(string[] args)
        {
            if (args.Length < 1) return $"Pick one: {string.Join(", ", Kinds)}. Try /list weapons.";
            if (_catalog == null) return "Assign a DevCatalog to DevCommands.";

            List<string> names =
                DevArgs.Is(args[0], "items")   ? Names(_catalog.Items, i => i.DisplayName)
                : DevArgs.Is(args[0], "weapons") ? Names(_catalog.Weapons, w => w.DisplayName)
                : DevArgs.Is(args[0], "enemies") ? Names(_catalog.Enemies, null)
                : DevArgs.Is(args[0], "buffs")   ? Names(_catalog.Buffs, null)
                : DevArgs.Is(args[0], "dodges")  ? Names(_catalog.Dodges, d => d.DisplayName)
                : DevArgs.Is(args[0], "projectiles") ? Names(_catalog.Projectiles, null)
                : DevArgs.Is(args[0], "profiles")    ? Names(_catalog.ProjectileProfiles, null)
                : throw new UsageException();

            return names.Count > 0 ? string.Join("\n", names) : "(empty)";
        }

        // One line per entry: the word to type, and the display name when it differs.
        private static List<string> Names<T>(IReadOnlyList<T> options, Func<T, string> displayName) where T : UnityEngine.Object
        {
            var lines = new List<string>();
            foreach (T option in options)
            {
                if (option == null) continue;

                string token   = DevCatalog.Token(option, displayName);
                string display = displayName?.Invoke(option);
                lines.Add(string.IsNullOrEmpty(display) || display == token ? token : $"{token}  ({display})");
            }
            return lines;
        }
    }
}
