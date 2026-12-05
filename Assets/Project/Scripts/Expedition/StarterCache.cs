using System;
using UnityEngine;
using CGD.Interaction;

namespace CGD.Expedition
{
    // A locker in the starting room that holds one part of the run's starting kit (the
    // weapon, or the gear). Opening it hands that part over the way the kit always was:
    // weapons into free slots with the offhand in place, armour worn. The ExpeditionRunner
    // stocks it at the start of the run; until then (or in a scene without one) it can't be
    // opened. Taken, it stays dimmed (InteractionHighlight.MarkUsed).
    [RequireComponent(typeof(Collider))]
    public class StarterCache : MonoBehaviour, IInteractable
    {
        [SerializeField] private StarterKitPart _part = StarterKitPart.Weapon;
        [SerializeField] private string _label = "Open locker";
        [Tooltip("Seconds the Interact key must be held (0 = instant)")]
        [SerializeField, Min(0f)] private float _holdDuration = 0.5f;

        private Action _onTaken;
        private string _contents;
        private InteractionHighlight _highlight;

        public StarterKitPart Part => _part;
        public float HoldDuration => _holdDuration;

        private void Awake() => TryGetComponent(out _highlight);

        // `contents`: what the prompt names ("Modular Pistol, Dagger"). `onTaken` hands it over.
        public void Stock(string contents, Action onTaken)
        {
            _contents = contents;
            _onTaken  = onTaken;
        }

        public bool CanInteract(GameObject interactor) => _onTaken != null;

        public string GetInteractLabel(GameObject interactor) =>
            string.IsNullOrEmpty(_contents) ? _label : $"{_label}  ({_contents})";

        public void Interact(GameObject interactor)
        {
            Action take = _onTaken;
            if (take == null) return;

            _onTaken = null;
            if (_highlight != null) _highlight.MarkUsed();
            take();
        }
    }
}
