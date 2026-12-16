using System;
using System.Collections.Generic;
using System.Globalization;
using CGD.Items;
using CGD.Core;

namespace CGD.DevTools
{
    // What every dev command does with what the player typed: parse a number or a word, find an
    // entry of the catalog, or say which part of the player a command still needs.
    internal static class DevArgs
    {
        public static readonly string[] OnOffWords = { "on", "off" };

        public static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        // Whether `dependency` is there; if not, `message` says what to add.
        public static bool Need(UnityEngine.Object dependency, string what, out string message)
        {
            message = dependency == null ? $"Needs a {what} (on the Player, or assigned on DevCommands)." : null;
            return dependency != null;
        }

        // On a miss, points at the matching /list so the player can see what is available.
        public static T Find<T>(IReadOnlyList<T> options, string query, Func<T, string> displayName, string listKind, out string error)
            where T : UnityEngine.Object
        {
            if (options == null)
            {
                error = "Assign a DevCatalog to DevCommands.";
                return null;
            }

            T found = DevCatalog.Find(options, query, displayName, out error);
            if (found == null) error += $" Type /list {listKind} to see them.";
            return found;
        }

        public static int Int(string text) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : throw new UsageException();

        public static float Float(string text) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : throw new UsageException();

        public static bool OnOff(string text) =>
            Is(text, "on") || Is(text, "1") || Is(text, "true") ? true
            : Is(text, "off") || Is(text, "0") || Is(text, "false") ? false
            : throw new UsageException();

        public static SeedVariants Variants(string text) =>
            SeedVariants.TryParse(text, out SeedVariants variants) ? variants : throw new UsageException();

        public static ItemTier Tier(string text) =>
            Enum.TryParse(text, true, out ItemTier tier) ? tier
            : int.TryParse(text, out int index) && index >= 0 && index < ItemTiers.TierCount ? (ItemTier)index
            : throw new UsageException();
    }
}
