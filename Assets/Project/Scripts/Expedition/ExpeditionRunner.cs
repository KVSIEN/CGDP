using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Combat;
using CGD.Core;
using CGD.Feedback;
using CGD.Flow;
using CGD.Input;
using CGD.Items;
using CGD.Level;
using CGD.Map;
using CGD.Player;
using CGD.Stats;
using CGD.Weapons;

namespace CGD.Expedition
{
    // Runs one expedition in a level scene, between the ship (ExpeditionSession) and the
    // player: at the start it hands over what was packed on the ship and stocks the starting
    // room with the run's random loadout (lockers and a supply table); when GameFlow reaches
    // Victory (the player extracted at the Exit) or GameOver (the player died) it settles the run — everything carried goes to
    // the ship's hold, or is lost; through an Emergency Exit's escape pod only part of it
    // makes it (ExpeditionLedger.ExtractEmergency). Without a session (no GameFlow in the scene) it keeps a
    // ledger of its own so the scene still plays.
    [DefaultExecutionOrder(100)]   // after the player's own setup (starting stacks, loadout)
    public class ExpeditionRunner : MonoBehaviour
    {
        [SerializeField] private PlayerInventory     _inventory;
        [SerializeField] private PlayerWeaponLoadout _weapons;
        [SerializeField] private PlayerEquipment     _equipment;
        [Tooltip("Locked when the run ends, so the end screen can be used")]
        [SerializeField] private PlayerInputHandler  _input;
        [SerializeField] private RunStarterKit       _starterKit;
        [Tooltip("Optional — rolls the starting loadout from the level's seed, so a kept seed keeps its loadout")]
        [SerializeField] private LevelBuilder        _level;

        [Header("Ship upgrades")]
        [Tooltip("Optional — the upgrades the ship screen offers. Empty = no upgrades")]
        [SerializeField] private ShipUpgradeCatalog  _upgrades;
        [Tooltip("The player's stats, which owned upgrades add their bonuses to")]
        [SerializeField] private CharacterStats      _stats;
        [Tooltip("The player's health, topped up after the upgrades raise its maximum")]
        [SerializeField] private HealthManager       _health;

        private readonly List<ShipUpgradeLevel> _bonuses = new();
        private ExpeditionLedger _localLedger;
        private GameFlow _flow;
        private bool _leftByEmergencyExit;

        public ExpeditionLedger Ledger =>
            ExpeditionSession.Instance != null ? ExpeditionSession.Instance.Ledger : _localLedger ??= new ExpeditionLedger();

        public ShipUpgradeCatalog Upgrades => _upgrades;

        // Raised once the run is settled, with what it kept or cost.
        public event Action<RunReport> RunEnded;

        private void Start()
        {
            // A spectator scene switches the Player off before it wakes: nothing to equip, carry or settle.
            if (_weapons != null && !_weapons.gameObject.activeInHierarchy) return;

            ApplyUpgrades();
            Give(Ledger.Deploy());
            GiveStarterKit();

            _flow = GameFlow.Instance;
            if (_flow != null) _flow.StateChanged += OnStateChanged;
            LevelExit.Used += OnExitUsed;
        }

        private void OnExitUsed(LevelExit exit) => _leftByEmergencyExit = exit.IsEmergency;

        // The ship's upgrades last for the whole run: permanent modifiers, gone with the level.
        private void ApplyUpgrades()
        {
            if (_stats == null) return;

            Ledger.Upgrades.CollectBonuses(_upgrades, _bonuses);
            if (_bonuses.Count == 0) return;

            foreach (ShipUpgradeLevel level in _bonuses) _stats.AddPermanent(level.Bonus, level);
            if (_health != null) _health.Heal(_health.MaxHealth);
        }

        private void OnDestroy()
        {
            if (_flow != null) _flow.StateChanged -= OnStateChanged;
            LevelExit.Used -= OnExitUsed;
            // Leaving mid-run (restart, main menu) is not making it out: the kit is gone.
            if (Ledger.IsRunning) Ledger.Die(new Inventory());
        }

        private void OnStateChanged(GameState previous, GameState next)
        {
            if (!Ledger.IsRunning) return;
            if (next != GameState.Victory && next != GameState.GameOver) return;

            RunReport report = next != GameState.Victory ? Ledger.Die(Carried())
                             : _leftByEmergencyExit   ? Ledger.ExtractEmergency(Worn(), Pack())
                             : Ledger.Extract(Carried());
            RunEnded?.Invoke(report);
            // After listeners: closing an open crafting window hands input back to the player.
            if (_input != null) _input.InputEnabled = false;
        }

        // Everything the player has on them: the pack, the weapon slots and worn armour.
        private Inventory Carried()
        {
            Inventory carried = Pack();
            ExpeditionLedger.TransferAll(Worn(), carried);
            return carried;
        }

        private Inventory Pack()
        {
            var pack = new Inventory();
            foreach (ItemStack stack in _inventory.Inventory.Stacks) pack.Add(stack.Definition, stack.Count);
            foreach (ItemInstance item in _inventory.Inventory.Items) pack.Add(item);
            return pack;
        }

        // Everything the loadout slots hold (mains and offhands, once each) and armour being worn.
        private Inventory Worn()
        {
            var worn = new Inventory();
            if (_weapons != null)
                foreach (ItemInstance item in _weapons.Equipped())
                    worn.Add(item);
            if (_equipment != null)
                foreach (ItemInstance piece in _equipment.Equipment.Worn)
                    worn.Add(piece);
            return worn;
        }

        // Weapons fill free slots, armour is worn where its slot is free; the rest goes in the pack.
        private void Give(Inventory kit)
        {
            foreach (ItemStack stack in kit.Stacks)
                _inventory.Inventory.Add(stack.Definition, stack.Count);
            foreach (ItemInstance item in kit.Items)
                GiveItem(item);
        }

        private void GiveItem(ItemInstance item)
        {
            if (item is WeaponItem weapon && _weapons != null && HasFreeWeaponSlot())
            {
                _weapons.AddWeapon(weapon);
                return;
            }

            // Wear and AssignOffhand take the item out of the pack, so it goes in first; if it can't
            // be worn or held it simply stays there.
            _inventory.Inventory.Add(item);
            if (item is not WeaponItem && _weapons != null && PlayerOffhand.CanHold(item) && _weapons.AssignOffhandToFreeSlot(item))
                return;
            if (item.Definition is ArmorDefinition armor && _equipment != null && _equipment.Equipment.Get(armor.Slot) == null)
                _equipment.Wear(item);
        }

        private bool HasFreeWeaponSlot()
        {
            foreach (WeaponItem slot in _weapons.Slots)
                if (slot == null) return true;
            return false;
        }

        // Each part of the kit waits in the Start room: the weapon and the gear in their lockers,
        // the supplies laid out on their table. A part whose fixture the room doesn't have (a
        // level without the Start room's fixtures, a scene without a level) is handed straight over.
        private void GiveStarterKit()
        {
            if (_starterKit == null) return;

            Seed seed = _level != null && _level.Graph != null ? _level.Seed.Derive("starter kit") : Seed.Random();
            StarterKitRoll kit = _starterKit.Roll(seed);
            IReadOnlyList<GameObject> startRoom = _level != null ? _level.ObjectsInRoom(MapNodeType.Start) : Array.Empty<GameObject>();

            StockOrGive(startRoom, kit, StarterKitPart.Weapon, () => GiveWeapon(kit));
            StockOrGive(startRoom, kit, StarterKitPart.Gear,   () => Give(kit.Part(StarterKitPart.Gear)));

            Inventory supplies = kit.Part(StarterKitPart.Supplies);
            if (TryFind(startRoom, out StarterSupplyTable table)) table.Lay(supplies);
            else Give(supplies);
        }

        private void StockOrGive(IReadOnlyList<GameObject> startRoom, StarterKitRoll kit, StarterKitPart part, Action give)
        {
            if (kit.IsEmpty(part)) return;

            if (TryFindCache(startRoom, part, out StarterCache cache))
                cache.Stock(Contents(kit, part), () =>
                {
                    give();
                    FeedbackBus.Notify($"Took {Contents(kit, part)}", NotificationStyle.Reward);
                });
            else give();
        }

        // The starting weapon into a slot, then its offhand beside it. With no free offhand the
        // melee weapon falls back to a weapon slot of its own, like any other weapon.
        private void GiveWeapon(StarterKitRoll kit)
        {
            Give(kit.Part(StarterKitPart.Weapon));
            ItemInstance offhand = kit.Offhand;
            if (offhand == null) return;

            _inventory.Inventory.Add(offhand);
            if (_weapons != null && _weapons.AssignOffhandToFreeSlot(offhand)) return;
            _inventory.Inventory.Remove(offhand);
            GiveItem(offhand);
        }

        // The weapons and gear a locker holds, for its prompt: "Modular Pistol, Dagger".
        private static string Contents(StarterKitRoll kit, StarterKitPart part)
        {
            var names = new List<string>();
            foreach (ItemInstance item in kit.Part(part).Items) names.Add(item.DisplayName);
            if (part == StarterKitPart.Weapon && kit.Offhand != null) names.Add(kit.Offhand.DisplayName);
            return string.Join(", ", names);
        }

        private static bool TryFindCache(IReadOnlyList<GameObject> objects, StarterKitPart part, out StarterCache cache)
        {
            foreach (GameObject placed in objects)
                if (placed != null)
                    foreach (StarterCache candidate in placed.GetComponentsInChildren<StarterCache>())
                        if (candidate.Part == part)
                        {
                            cache = candidate;
                            return true;
                        }

            cache = null;
            return false;
        }

        private static bool TryFind<T>(IReadOnlyList<GameObject> objects, out T found) where T : Component
        {
            foreach (GameObject placed in objects)
            {
                found = placed != null ? placed.GetComponentInChildren<T>() : null;
                if (found != null) return true;
            }

            found = null;
            return false;
        }
    }
}
