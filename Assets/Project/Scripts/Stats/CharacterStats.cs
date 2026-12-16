using System.Collections.Generic;
using UnityEngine;
using CGD.Combat;
using CGD.Items;
using CGD.Timing;

namespace CGD.Stats
{
    // The modifiers acting on one character, layered over the base values its own data
    // provides: Apply(Damage, weaponDamage) returns weapon damage with every buff,
    // debuff and difficulty modifier on this character applied.
    //
    //   base (WeaponData, EnemyData…) → equipment (attachments, on the item itself)
    //   → permanent presets (difficulty) → temporary modifiers (buffs, run on game time)
    //
    // Health, weapons and enemy attacks read through this when it's on the character;
    // without it they use their base values unchanged.
    [DisallowMultipleComponent]
    public class CharacterStats : MonoBehaviour, ITickable
    {
        [Tooltip("Always applied, e.g. a difficulty preset for enemies")]
        [SerializeField] private StatModifierPreset[] _presets = System.Array.Empty<StatModifierPreset>();

        private readonly ModifierSet<ItemStat> _modifiers = new();
        private TimedModifiers<ItemStat> _timed;
        // The running copy of each preset that refreshes instead of stacking.
        private readonly Dictionary<StatModifierPreset, TimedModifier> _refreshing = new();
        private HealthManager _health;
        private bool _initialized;

        public ModifierSet<ItemStat> Modifiers
        {
            get
            {
                EnsureInitialized();
                return _modifiers;
            }
        }

        // Other components may read stats from their own Awake, before ours has run.
        private void EnsureInitialized()
        {
            if (_initialized) return;

            _initialized = true;
            _timed = new TimedModifiers<ItemStat>(_modifiers);
            foreach (StatModifierPreset preset in _presets)
                AddPreset(preset);
        }

        // Buffs and debuffs end on death-and-revive, like status effects do.
        private void Awake()
        {
            EnsureInitialized();
            if (TryGetComponent(out _health)) _health.OnRevived += ClearTimed;
        }

        private void OnDestroy()
        {
            if (_health != null) _health.OnRevived -= ClearTimed;
        }

        private void OnEnable()
        {
            GameTime.Instance.Clock.Register(this);
        }

        private void OnDisable()
        {
            if (GameTime.Exists) GameTime.Instance.Clock.Unregister(this);
        }

        void ITickable.Tick(float deltaTime) => _timed.Tick(deltaTime);

        public float Apply(ItemStat stat, float baseValue) => Modifiers.Apply(stat, baseValue);

        public void Add(ItemStat stat, StatModifierOp op, float value, object source) =>
            Modifiers.Add(stat, new Modifier(op, value, source));

        public int RemoveFrom(object source) => Modifiers.RemoveFrom(source);

        // Changes made inside the scope are announced once it ends, so a swap (one piece of gear
        // for another) shows listeners only the result. See ModifierSet.Batch.
        public ModifierSet<ItemStat>.BatchScope Batch() => Modifiers.Batch();

        // Permanent until RemoveFrom(preset).
        public void AddPreset(StatModifierPreset preset)
        {
            if (preset != null) AddPermanent(preset.Modifiers, preset);
        }

        // Permanent until RemoveFrom(source). Each source counts separately, so two equal
        // groups from different sources (two levels of a ship upgrade) both apply.
        public void AddPermanent(StatModifier[] modifiers, object source)
        {
            if (modifiers == null) return;

            foreach (StatModifier modifier in modifiers)
                if (modifier.Stat != ItemStat.None)
                    _modifiers.Add(modifier.Stat, new Modifier(modifier.Op, modifier.Value, source));
        }

        // The whole preset for `seconds` of game time; End() the handle to cancel early. A preset
        // that refreshes when reapplied restarts its running copy rather than adding another.
        public TimedModifier AddTimed(StatModifierPreset preset, float seconds)
        {
            if (preset == null) return AddTimed((IEnumerable<StatModifier>)null, seconds);
            if (!preset.RefreshWhenReapplied) return AddTimed(preset.Modifiers, seconds);

            EnsureInitialized();
            if (_refreshing.TryGetValue(preset, out TimedModifier running) && running.IsActive)
            {
                running.Restart(seconds);
                return running;
            }
            return _refreshing[preset] = AddTimed(preset.Modifiers, seconds);
        }

        // The preset with its changes multiplied by `strength` (an Override keeps its value). Recasting a
        // refreshing preset replaces the running copy, so a stronger cast takes over and a weaker one
        // can't be stacked beside it.
        public TimedModifier AddTimed(StatModifierPreset preset, float seconds, float strength)
        {
            if (preset == null || Mathf.Approximately(strength, 1f)) return AddTimed(preset, seconds);

            TimedModifier scaled = AddTimed(Scaled(preset.Modifiers, strength), seconds);
            if (!preset.RefreshWhenReapplied) return scaled;

            if (_refreshing.TryGetValue(preset, out TimedModifier running) && running.IsActive) running.End();
            return _refreshing[preset] = scaled;
        }

        private static IEnumerable<StatModifier> Scaled(StatModifier[] modifiers, float strength)
        {
            foreach (StatModifier modifier in modifiers)
            {
                if (modifier.Op != StatModifierOp.Override) modifier.Value *= strength;
                yield return modifier;
            }
        }

        // A group of modifiers (e.g. a weapon perk's buff) for `seconds`, ending together.
        public TimedModifier AddTimed(IEnumerable<StatModifier> modifiers, float seconds)
        {
            EnsureInitialized();
            return _timed.Add(Entries(modifiers), seconds);
        }

        public TimedModifier AddTimed(ItemStat stat, StatModifierOp op, float value, float seconds)
        {
            EnsureInitialized();
            return _timed.Add(stat, op, value, seconds);
        }

        // Clears buffs and debuffs (on respawn); presets stay.
        public void ClearTimed()
        {
            EnsureInitialized();
            _refreshing.Clear();
            _timed.Clear();
        }

        private static IEnumerable<(ItemStat, StatModifierOp, float)> Entries(IEnumerable<StatModifier> modifiers)
        {
            if (modifiers == null) yield break;

            foreach (StatModifier modifier in modifiers)
                if (modifier.Stat != ItemStat.None)
                    yield return (modifier.Stat, modifier.Op, modifier.Value);
        }
    }
}
