using UnityEngine;
using CGD.Player;

namespace CGD.Interaction
{
    // Where a ladder is taken hold of (one at its foot, one at its top), a trigger the
    // interaction prompt finds: "Climb up" or "Climb down", and Interact starts the climb.
    public class LadderGrip : MonoBehaviour, IInteractable
    {
        [SerializeField] private Ladder _ladder;
        [SerializeField] private bool _atTop;

        public void Configure(Ladder ladder, bool atTop)
        {
            _ladder = ladder;
            _atTop  = atTop;
        }

        public string GetInteractLabel(GameObject interactor) => _atTop ? "Climb down" : "Climb up";

        public bool CanInteract(GameObject interactor) =>
            _ladder != null && interactor.TryGetComponent(out PlayerMovement movement) && movement.CanAct;

        public void Interact(GameObject interactor)
        {
            if (_ladder != null && interactor.TryGetComponent(out PlayerMovement movement)) movement.StartClimb(_ladder);
        }
    }
}
