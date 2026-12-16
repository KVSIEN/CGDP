using System;
using System.Collections.Generic;

namespace CGD.Stats
{
    // Modifiers for many stats, keyed by whatever names the stats (ItemStat for gear and
    // characters). Holds no base values: callers pass the base from wherever it lives
    // (WeaponData, EnemyData…) and get it back with every modifier applied.
    public class ModifierSet<TKey>
    {
        private readonly Dictionary<TKey, ModifierStack> _stacks = new();

        private int _batchDepth;
        private List<TKey> _pending = new();
        private List<TKey> _idle    = new();

        // The stat whose modifiers changed.
        public event Action<TKey> Changed;

        public float Apply(TKey stat, float baseValue) =>
            _stacks.TryGetValue(stat, out ModifierStack stack) ? stack.Apply(baseValue) : baseValue;

        public void Add(TKey stat, Modifier modifier)
        {
            if (!_stacks.TryGetValue(stat, out ModifierStack stack))
                _stacks[stat] = stack = new ModifierStack();

            stack.Add(modifier);
            NotifyChanged(stat);
        }

        // Removes every modifier the source added, across all stats.
        public int RemoveFrom(object source)
        {
            int removed = 0;
            // Listeners may add modifiers from Changed, which would change the dictionary
            // mid-loop, so they are told after the loop.
            using (Batch())
                foreach (KeyValuePair<TKey, ModifierStack> entry in _stacks)
                {
                    int count = entry.Value.RemoveFrom(source);
                    if (count == 0) continue;

                    removed += count;
                    NotifyChanged(entry.Key);
                }
            return removed;
        }

        public void Clear()
        {
            using (Batch())
                foreach (KeyValuePair<TKey, ModifierStack> entry in _stacks)
                {
                    if (entry.Value.Count == 0) continue;

                    entry.Value.Clear();
                    NotifyChanged(entry.Key);
                }
        }

        // Holds Changed back until the scope ends, then tells each stat that changed once, with
        // its final value in place. For swapping one source's modifiers for another's (worn gear
        // re-applied, an armor piece replaced), so listeners never see the empty state in
        // between — health isn't clamped to a maximum that is only there for a moment.
        public BatchScope Batch()
        {
            _batchDepth++;
            return new BatchScope(this);
        }

        private void EndBatch()
        {
            if (--_batchDepth > 0 || _pending.Count == 0) return;

            List<TKey> flush = _pending;
            _pending = _idle ?? new List<TKey>();
            _idle    = null;
            foreach (TKey stat in flush) Changed?.Invoke(stat);

            flush.Clear();
            _idle = flush;
        }

        private void NotifyChanged(TKey stat)
        {
            if (_batchDepth == 0) Changed?.Invoke(stat);
            else if (!_pending.Contains(stat)) _pending.Add(stat);
        }

        public IReadOnlyList<Modifier> ModifiersOf(TKey stat) =>
            _stacks.TryGetValue(stat, out ModifierStack stack) ? stack.Modifiers : Array.Empty<Modifier>();

        public readonly struct BatchScope : IDisposable
        {
            private readonly ModifierSet<TKey> _set;

            internal BatchScope(ModifierSet<TKey> set) => _set = set;

            public void Dispose() => _set?.EndBatch();
        }
    }
}
