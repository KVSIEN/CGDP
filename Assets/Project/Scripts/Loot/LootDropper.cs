using System.Collections.Generic;
using UnityEngine;
using CGD.Combat;
using CGD.Core;
using CGD.Interaction;
using CGD.Items;
using CGD.Weapons;

namespace CGD.Loot
{
    // Turns a LootTable roll into world pickups around this object. Drops automatically
    // when a HealthManager on the same object dies (enemies, destructible crates), or on
    // request via Drop() (chests, quest rewards, scripted events).
    //
    // Stackables and non-weapon gear spawn as ItemPickups, weapons as WeaponPickups, and
    // prefab entries as themselves — all through PrefabPool. Spill lays out drops that were
    // decided elsewhere the same way.
    //
    // Given a seed (a generated level hands one to everything it places or spawns), each
    // drop rolls from it — the same seed drops the same loot in the same spots. Without
    // one every drop is random. A pooled enemy's seed is cleared when it goes back.
    //
    // A dropper can roll a subtype (a LootFilter, e.g. a weapon crate that only holds
    // pistols) from its Subtypes, once per seed, so a container shows what it is before
    // it's opened and the same seed always makes the same kind of container.
    //
    // Where it stands, or whose enemy it is, can lean the resources it drops toward a faction's
    // materials (LeanResources, ResourceLean).
    //
    // A death drop is shared out by kill credit: the credited team's share of the effective
    // health taken off this object (HealthManager.DamageShareOf) scales every item's chance
    // to drop. All of it = the authored odds; 10% of it turns a 1-in-100 drop into 1-in-1000.
    public class LootDropper : MonoBehaviour, ISeedable, IPoolable
    {
        [SerializeField] private LootTable _table;
        [Tooltip("Drop when the HealthManager on this object dies")]
        [SerializeField] private bool _dropOnDeath = true;
        [Tooltip("Skews the table toward fuller, rarer drops (0 = authored odds)")]
        [SerializeField, Min(0f)] private float _luck;
        [Tooltip("Optional: subtypes this dropper rolls one of, by weight. An entry without a filter is the plain table")]
        [SerializeField] private WeightedLootFilter[] _subtypes = System.Array.Empty<WeightedLootFilter>();

        [Header("Kill Credit")]
        [Tooltip("Whose share of the damage scales a death drop's odds. None = always the full drop")]
        [SerializeField] private Team _creditedTeam = Team.Player;

        [Header("Pickups")]
        [SerializeField] private ItemPickup   _itemPickupPrefab;
        [SerializeField] private WeaponPickup _weaponPickupPrefab;

        [Header("Placement")]
        [Tooltip("Where drops appear, relative to this object")]
        [SerializeField] private Vector3 _dropOffset = new(0f, 1f, 0f);
        [Tooltip("Drops are scattered within this radius so they don't stack on one spot")]
        [SerializeField, Min(0f)] private float _scatterRadius = 0.8f;
        [Tooltip("Drops are settled onto this geometry below the drop point")]
        [SerializeField] private LayerMask _groundMask = 1; // Default layer
        [Tooltip("Height above the ground a settled pickup rests at")]
        [SerializeField, Min(0f)] private float _groundClearance = 0.3f;

        private const float GroundProbeDistance = 5f;

        private readonly List<LootDrop> _drops = new();
        private HealthManager _health;
        private Seed? _seed;
        private int   _dropCount;
        private LootFilter _subtype;
        private bool       _subtypeRolled;
        private float      _dropScale = 1f;
        private WeightedLootFilter[] _lean = System.Array.Empty<WeightedLootFilter>();
        private ResourceLean _resourceLean;

        // What this dropper's drops are narrowed to; null = anything its table holds.
        public LootFilter Subtype
        {
            get
            {
                if (!_subtypeRolled) RollSubtype();
                return _subtype;
            }
        }

        private void Awake()
        {
            if (_dropOnDeath && TryGetComponent(out _health)) _health.OnDeath += DropOnDeath;
        }

        private void OnDestroy()
        {
            if (_health != null) _health.OnDeath -= DropOnDeath;
        }

        // Run-wide bonuses (a warning's loot luck) stack on top of the authored luck.
        public void AddLuck(float amount) => _luck = Mathf.Max(0f, _luck + amount);

        // The chance a drop holds anything, at this dropper's luck (LootTable.ChanceOfAnything).
        public float FindChance => _table != null ? _table.ChanceOfAnything(_luck) : 0f;

        // Subtypes the room it stands in leans it toward (a locker in a medical bay toward
        // healing), rolled like its own when it has none of its own. A lean its table holds
        // nothing of is left out, so a crate never reads "(Armor)". Reset when pooled.
        public void LeanTo(WeightedLootFilter[] lean)
        {
            var kept = new List<WeightedLootFilter>();
            if (lean != null && _table != null)
                foreach (WeightedLootFilter option in lean)
                    if (_table.CanYield(option.Filter)) kept.Add(option);
            _lean = kept.ToArray();
            _subtypeRolled = false;
        }

        // The faction whose ground it stands on, or whose enemy it is: its resources come by that
        // faction's materials. Null = the table's own weights. Reset when pooled.
        public void LeanResources(ResourceLean lean) => _resourceLean = lean;

        public void ApplySeed(Seed seed)
        {
            _seed          = seed;
            _dropCount     = 0;
            _subtypeRolled = false;
        }

        // Shrinks every drop of this use to a chance per item (0 = drops nothing), e.g. for
        // enemies a spawner sends, whose reward is the spawner itself. Reset when pooled.
        public void ScaleDrops(float scale) => _dropScale = Mathf.Clamp01(scale);

        public void OnDespawned()
        {
            _seed          = null;
            _subtypeRolled = false;
            _dropScale     = 1f;
            _lean          = System.Array.Empty<WeightedLootFilter>();
            _resourceLean  = null;
        }

        private void RollSubtype()
        {
            _subtypeRolled = true;
            _subtype       = null;
            WeightedLootFilter[] options = _subtypes.Length > 0 ? _subtypes : _lean;
            if (options.Length == 0) return;

            RandomStream random = (_seed?.Derive("subtype") ?? Seed.Random()).Stream();
            _subtype = random.PickWeighted(options, option => option.Weight).Filter;
        }

        public void Drop() => Drop(1f);

        // A drop that is never empty (LootTable.RollFound): the level chose this container to
        // hold one of its finds.
        public void DropFound() => Drop(1f, found: true);

        // Lays out drops decided elsewhere (the starting room's supplies) the way a roll of its
        // table would come out: scattered round this object and settled where they land.
        public void Spill(IReadOnlyList<LootDrop> drops)
        {
            RandomStream placement = (_seed?.Derive(_dropCount++) ?? Seed.Random()).Derive("placement").Stream();
            foreach (LootDrop drop in drops)
                Spawn(drop, DropPosition(placement), placement);
        }

        private void DropOnDeath() => Drop(KillCredit());

        // 0..1: the credited team's share of the kill, which every item's drop chance is scaled by.
        private float KillCredit() => _creditedTeam == Team.None ? 1f : _health.DamageShareOf(_creditedTeam);

        private void Drop(float credit, bool found = false)
        {
            if (_table == null) return;

            // Each drop its own child, so a dropper that drops twice doesn't repeat itself.
            Seed seed = _seed?.Derive(_dropCount++) ?? Seed.Random();
            float keepChance = credit * _dropScale;
            if (keepChance <= 0f) return;

            _drops.Clear();
            if (found) _table.RollFound(_drops, _luck, seed, Subtype, _resourceLean);
            else _table.Roll(_drops, _luck, seed, Subtype, _resourceLean);

            RandomStream placement = seed.Derive("placement").Stream();
            RandomStream keep      = seed.Derive("credit").Stream();
            foreach (LootDrop drop in _drops)
            {
                if (keepChance < 1f && !keep.Chance(keepChance)) continue;
                Spawn(drop, DropPosition(placement), placement);
            }

            _drops.Clear();
        }

        private void Spawn(in LootDrop drop, Vector3 position, RandomStream placement)
        {
            Quaternion rotation = Quaternion.Euler(0f, placement.Range(0f, 360f), 0f);

            switch (drop.Kind)
            {
                case LootDropKind.Prefab:
                    PrefabPool.Spawn(drop.Prefab, position, rotation);
                    break;

                case LootDropKind.Instance when drop.Instance is WeaponItem weapon:
                    if (_weaponPickupPrefab == null) return;
                    PrefabPool.Spawn(_weaponPickupPrefab, position, rotation).SetWeapon(weapon);
                    break;

                case LootDropKind.Instance:
                    if (_itemPickupPrefab == null) return;
                    PrefabPool.Spawn(_itemPickupPrefab, position, rotation).SetInstance(drop.Instance);
                    break;

                case LootDropKind.Stack:
                    if (_itemPickupPrefab == null) return;
                    PrefabPool.Spawn(_itemPickupPrefab, position, rotation).SetStack(drop.Definition, drop.Count);
                    break;
            }
        }

        private Vector3 DropPosition(RandomStream placement)
        {
            Vector2 scatter = placement.InsideUnitCircle() * _scatterRadius;
            Vector3 point   = transform.TransformPoint(_dropOffset) + new Vector3(scatter.x, 0f, scatter.y);

            return Physics.Raycast(point, Vector3.down, out RaycastHit hit, GroundProbeDistance, _groundMask, QueryTriggerInteraction.Ignore)
                ? hit.point + Vector3.up * _groundClearance
                : point;
        }
    }
}
