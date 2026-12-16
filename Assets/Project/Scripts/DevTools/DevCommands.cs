using UnityEngine;
using CGD.Player;
using CGD.Quests;
using CGD.Stats;
using CGD.WorldMap;

namespace CGD.DevTools
{
    // The cheats behind the dev console. Lives on the Player and builds the console's
    // command set from whatever it is wired to — commands for missing systems explain
    // what to assign instead of failing. Off in release builds unless allowed. The
    // commands themselves live in Commands/, one class for each kind.
    public class DevCommands : MonoBehaviour
    {
        [SerializeField] private DevCatalog _catalog;
        [Tooltip("Where 'spawn' aims from — usually the Main Camera")]
        [SerializeField] private Transform _aim;
        [SerializeField] private QuestTracker _quests;
        [SerializeField] private WorldMapArea _map;
        [SerializeField] private bool _allowInReleaseBuilds;

        public DevConsole Console { get; } = new();

        public bool IsAvailable => Debug.isDebugBuild || _allowInReleaseBuilds;

        private void Awake()
        {
            TryGetComponent(out PlayerInventory inventory);
            TryGetComponent(out PlayerWeaponLoadout loadout);
            TryGetComponent(out PlayerHealth health);
            TryGetComponent(out CharacterStats stats);
            Transform aim = _aim != null ? _aim : transform;

            new DevItemCommands(_catalog, inventory, loadout).Register(Console);
            new DevWorldCommands(_catalog, aim, _map).Register(Console);
            new DevPlayerCommands(_catalog, gameObject, health, stats).Register(Console);
            new DevQuestCommand(_quests).Register(Console);
            new DevSaveCommand().Register(Console);
            new DevListCommand(_catalog).Register(Console);
            new DevProjectileCommand(_catalog, aim, gameObject).Register(Console);
        }
    }
}
