using System;
using System.Collections.Generic;

namespace CGD.Stats
{
    // Every modifier on one stat, with the combined result cached so applying it is
    // cheap enough to do every frame. The formula lives in StatModifierOp.
    public class ModifierStack
    {
        private readonly List<Modifier> _modifiers = new();

        private float _additive;
        private float _multiplicative;
        private float _compound = 1f;
        private bool  _hasOverride;
        private float _override;

        public int Count => _modifiers.Count;

        public IReadOnlyList<Modifier> Modifiers => _modifiers;

        public event Action Changed;

        public void Add(Modifier modifier)
        {
            _modifiers.Add(modifier);
            Fold(modifier);
            Changed?.Invoke();
        }

        public int RemoveFrom(object source)
        {
            // Compacts in place, keeping the order (the latest Override wins) without a closure.
            int kept = 0;
            for (int i = 0; i < _modifiers.Count; i++)
                if (!Equals(_modifiers[i].Source, source)) _modifiers[kept++] = _modifiers[i];

            int removed = _modifiers.Count - kept;
            if (removed == 0) return 0;

            _modifiers.RemoveRange(kept, removed);
            Recalculate();
            return removed;
        }

        public void Clear()
        {
            if (_modifiers.Count == 0) return;

            _modifiers.Clear();
            Recalculate();
        }

        public float Apply(float baseValue) =>
            _hasOverride ? _override : (baseValue + _additive) * (1f + _multiplicative) * _compound;

        // Removal can't be undone arithmetically (an Override hides what it replaced, and a
        // -100% Compound can't be divided out), so it rebuilds from the list.
        private void Recalculate()
        {
            _additive       = 0f;
            _multiplicative = 0f;
            _compound       = 1f;
            _hasOverride    = false;

            foreach (Modifier modifier in _modifiers)
                Fold(modifier);

            Changed?.Invoke();
        }

        // Adding is applied straight onto the cached result. Both paths fold in list order, so
        // they give identical results.
        private void Fold(Modifier modifier)
        {
            switch (modifier.Op)
            {
                case StatModifierOp.Additive:       _additive       += modifier.Value; break;
                case StatModifierOp.Multiplicative: _multiplicative += modifier.Value; break;
                case StatModifierOp.Compound:       _compound       *= 1f + modifier.Value; break;
                case StatModifierOp.Override:
                    _hasOverride = true;
                    _override    = modifier.Value;
                    break;
            }
        }
    }
}
