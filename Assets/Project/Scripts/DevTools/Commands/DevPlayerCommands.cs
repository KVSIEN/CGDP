using UnityEngine;
using CGD.Player;
using CGD.Stealth;
using CGD.Stats;

namespace CGD.DevTools
{
    // /god, /heal, /restrain, /free, /cloak, /buff and /dodge: what the player can be made to be.
    // The parts that sit on the Player object are looked for when a command runs, so one added
    // after start-up is still found.
    internal sealed class DevPlayerCommands
    {
        private readonly DevCatalog      _catalog;
        private readonly GameObject      _player;
        private readonly PlayerHealth    _health;
        private readonly CharacterStats  _stats;

        public DevPlayerCommands(DevCatalog catalog, GameObject player, PlayerHealth health, CharacterStats stats)
        {
            _catalog = catalog;
            _player  = player;
            _health  = health;
            _stats   = stats;
        }

        public void Register(DevConsole console)
        {
            console.Register("god",      "[on|off]", "Toggle taking no damage", God,
                complete: (_, i) => i == 0 ? DevArgs.OnOffWords : null);
            console.Register("heal",     "",         "Restore full health", _ => Heal());
            console.Register("restrain", "[taps]",   "Hold the player in place until they mash Interact (placeholder grab)", Restrain,
                example: "/restrain 10");
            console.Register("free",     "",         "Let go of the player", _ => Free());
            console.Register("cloak",    "[seconds]", "Become hidden anywhere for a while", Cloak,
                example: "/cloak 60");
            console.Register("buff",     "<preset> [seconds]", "Apply a stat modifier preset for a while", Buff,
                example: "/buff damage 10",
                complete: (_, i) => i == 0 ? DevCatalog.Tokens(_catalog != null ? _catalog.Buffs : null, null) : null);
            console.Register("dodge",    "[type]",   "Show or switch the dodge type", Dodge,
                example: "/dodge roll",
                complete: (_, i) => i == 0 ? DevCatalog.Tokens(_catalog != null ? _catalog.Dodges : null, d => d.DisplayName) : null);
        }

        private string God(string[] args)
        {
            if (!DevArgs.Need(_health, "PlayerHealth", out string missing)) return missing;

            _health.IsInvulnerable = args.Length > 0 ? DevArgs.OnOff(args[0]) : !_health.IsInvulnerable;
            return _health.IsInvulnerable ? "God mode on." : "God mode off.";
        }

        private string Heal()
        {
            if (!DevArgs.Need(_health, "PlayerHealth", out string missing)) return missing;

            _health.Heal(_health.MaxHealth);
            return "Healed.";
        }

        private string Restrain(string[] args)
        {
            if (!_player.TryGetComponent(out PlayerRestraint restraint)) return "Needs a PlayerRestraint on the Player.";

            int taps = args.Length > 0 ? Mathf.RoundToInt(DevArgs.Float(args[0])) : 0;
            restraint.Restrain("Break free", taps);
            return "Restrained. Mash Interact to break free.";
        }

        private string Free()
        {
            if (!_player.TryGetComponent(out PlayerRestraint restraint)) return "Needs a PlayerRestraint on the Player.";

            restraint.Release();
            return "Released.";
        }

        private string Cloak(string[] args)
        {
            if (!_player.TryGetComponent(out Stealthable stealth)) return "Needs a Stealthable on the Player.";

            float seconds = args.Length > 0 ? DevArgs.Float(args[0]) : 30f;
            stealth.Cloak(seconds, breaksOnAttack: false);
            return $"Cloaked for {seconds:0.#}s.";
        }

        private string Buff(string[] args)
        {
            if (args.Length < 1) throw new UsageException();
            if (!DevArgs.Need(_stats, "CharacterStats", out string missing)) return missing;

            StatModifierPreset preset = DevArgs.Find(_catalog != null ? _catalog.Buffs : null, args[0], null, "buffs", out string error);
            if (preset == null) return error;

            float seconds = args.Length > 1 ? DevArgs.Float(args[1]) : 30f;
            _stats.AddTimed(preset, seconds);
            return $"{preset.name} for {seconds:0.#}s.";
        }

        private string Dodge(string[] args)
        {
            if (!_player.TryGetComponent(out PlayerDodge dodge)) return "No PlayerDodge on this object.";
            if (args.Length == 0)
                return dodge.Definition != null ? $"Dodge: {dodge.Definition.name}. Switch with dodge <type> (see list dodges)." : "No dodge type set.";

            DodgeDefinition definition = DevArgs.Find(_catalog != null ? _catalog.Dodges : null, args[0], d => d.DisplayName, "dodges", out string error);
            if (definition == null) return error;

            dodge.Definition = definition;
            return $"Dodge: {definition.name}.";
        }
    }
}
