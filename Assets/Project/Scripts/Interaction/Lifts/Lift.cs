using UnityEngine;
using CGD.Combat;

namespace CGD.Interaction
{
    // A lift the player rides between two stops straight above each other (LiftPanel calls it or
    // sends it on): this GameObject is the cab, a kinematic body carrying its floor and rails,
    // moved by LiftMotion. Anyone standing on it rides with it (PlayerMovement reads Velocity).
    // It never comes down onto anyone: while something that can be hurt stands in the shaft under
    // it, it holds where it is. Each stop's gate stands shut while the cab is away from it.
    [RequireComponent(typeof(Rigidbody))]
    public class Lift : MonoBehaviour
    {
        // How far under the cab's floor the shaft is checked for someone, beyond this step's move.
        private const float BelowCheck = 0.3f;

        [SerializeField] private float _speed = 2f;
        [SerializeField] private float _acceleration = 3f;
        [SerializeField] private Vector3 _bottom;
        [SerializeField] private float _travel;
        // The cab's footprint, half its size across, for checking the shaft under it.
        [SerializeField] private Vector3 _halfFootprint = new(1f, 0f, 1f);
        // Across the shaft's open side at the bottom and the top stop: shut while the cab is away.
        [SerializeField] private GameObject _bottomGate;
        [SerializeField] private GameObject _topGate;

        private readonly Collider[] _below = new Collider[8];
        private Rigidbody _body;
        private LiftMotion _motion;
        private int _gatesFor = int.MinValue;

        // The cab's velocity this physics step, for whoever rides it.
        public Vector3 Velocity { get; private set; }
        // The stop it stands at (0 the bottom, 1 the top), or -1 while it moves.
        public int At => Motion.At;
        public int Target => Motion.Target;
        public bool IsMoving => Motion.IsMoving;

        private LiftMotion Motion => _motion ??= new LiftMotion(_travel, _speed, _acceleration);

        // `bottom`: the cab's position (world) at the bottom stop; `travel`: metres up to the top;
        // `halfFootprint`: half the cab's size across (local x and z); the gates at each stop.
        public void Configure(Vector3 bottom, float travel, Vector3 halfFootprint, GameObject bottomGate, GameObject topGate)
        {
            _bottom        = bottom;
            _travel        = travel;
            _halfFootprint = halfFootprint;
            _bottomGate    = bottomGate;
            _topGate       = topGate;
            _gatesFor      = int.MinValue;
            _motion        = null;
            // Kinematic from the start, also when built before play (Awake has not run yet).
            GetComponent<Rigidbody>().isKinematic = true;
            transform.position = bottom;
            ShutGates();
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.isKinematic = true;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        public void Send(int stop) => Motion.Send(stop);

        // Sends it to the stop it isn't going to.
        public void SendOn() => Motion.Send(1 - Motion.Target);

        private void FixedUpdate()
        {
            float before = Motion.Height;
            Motion.Step(Time.fixedDeltaTime, Motion.Target == 0 && SomeoneBelow());
            Velocity = Vector3.up * ((Motion.Height - before) / Time.fixedDeltaTime);
            _body.MovePosition(_bottom + Vector3.up * Motion.Height);
            ShutGates();
        }

        // Each stop's gate shut unless the cab stands there.
        private void ShutGates()
        {
            int at = Motion.At;
            if (at == _gatesFor) return;
            _gatesFor = at;
            if (_bottomGate != null) _bottomGate.SetActive(at != 0);
            if (_topGate != null) _topGate.SetActive(at != 1);
        }

        // Anyone who can be hurt in the shaft under the cab, from its floor down to just past where
        // it is about to be.
        private bool SomeoneBelow()
        {
            float reach = BelowCheck + Mathf.Abs(Motion.Velocity) * Time.fixedDeltaTime;
            Vector3 centre = _body.position + Vector3.down * (reach * 0.5f);
            var half = new Vector3(_halfFootprint.x, reach * 0.5f, _halfFootprint.z);
            int count = Physics.OverlapBoxNonAlloc(centre, half, _below, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = _below[i];
                if (other.attachedRigidbody == _body) continue;
                if (other.GetComponentInParent<IDamageable>() != null) return true;
            }
            return false;
        }
    }
}
