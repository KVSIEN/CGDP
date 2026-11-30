using UnityEngine;

namespace CGD.Interaction
{
    // A lift's button at one of its stops, a trigger the interaction prompt finds, reached from
    // the landing and from inside the cab standing there: with the cab elsewhere it calls it
    // ("Call lift"), with the cab here it sends it on ("Ride up" / "Ride down"). Hidden while the
    // cab moves.
    public class LiftPanel : MonoBehaviour, IInteractable
    {
        [SerializeField] private Lift _lift;
        // 0 the bottom stop, 1 the top.
        [SerializeField] private int _stop;

        public void Configure(Lift lift, int stop)
        {
            _lift = lift;
            _stop = stop;
        }

        private bool CabHere => _lift.At == _stop;

        public string GetInteractLabel(GameObject interactor) =>
            !CabHere ? "Call lift" : _stop == 0 ? "Ride up" : "Ride down";

        public bool CanInteract(GameObject interactor) => _lift != null && !_lift.IsMoving;

        public void Interact(GameObject interactor)
        {
            if (_lift == null || _lift.IsMoving) return;
            if (CabHere) _lift.SendOn();
            else _lift.Send(_stop);
        }
    }
}
