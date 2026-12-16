using System;
using UnityEngine;
using CGD.Core;
using CGD.Targeting;

namespace CGD.Combat
{
    // Leaves a lingering patch of harmful ground (the shared DamageZone prefab) at a resolved
    // position, hitting the layers the action hits and tuned by its own Zone settings.
    [Serializable]
    public class SpawnZoneEvent : IActionEvent
    {
        [SerializeField] private int _startFrame;

        [Header("Zone")]
        [Tooltip("Pooled prefab with a DamageZone (Prefabs/VFX/DamageZone)")]
        [SerializeField] private GameObject _prefab;
        [SerializeField] private ActionSpace _space = ActionSpace.WorldOffset;
        [SerializeField] private Vector3 _offset;
        [Tooltip("Sets it down on the floor below the position (a patch of ground), rather than at the height the action aims from")]
        [SerializeField] private bool _snapToFloor;
        [Tooltip("With no target point: metres ahead of the caster it lands instead (0 = where the action aims from)")]
        [SerializeField, Min(0f)] private float _fallbackDistance;
        [SerializeField] private ZoneSettings _zone = new();
        [Tooltip("Applied on every tick to everyone hostile inside")]
        [SerializeField] private StatusEffectApplication[] _onHitEffects;

        // Keeps a floor patch just clear of the ground so it doesn't z-fight with it.
        private const float FloorLift = 0.05f;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;

        public void OnEnter(ActionContext ctx)
        {
            if (_prefab == null) return;

            Vector3 position = ResolvePosition(ctx);
            Quaternion rot = _snapToFloor ? Quaternion.identity : Quaternion.LookRotation(ctx.Forward, ctx.Up);
            if (_snapToFloor) position = TargetQuery.FloorBelow(position) + Vector3.up * FloorLift;
            var go = PrefabPool.Spawn(_prefab, position, rot);

            if (go.TryGetComponent(out DamageZone zone))
                zone.Begin(_zone, _zone.Radius, ctx.Source, ctx.HitMask, _onHitEffects, ctx.Owner);
        }

        public void OnTick(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }

        private Vector3 AheadOfCaster(ActionContext ctx)
        {
            Vector3 ahead = ctx.Forward;
            ahead.y = 0f;
            return ctx.SourceRoot.position + ahead.normalized * _fallbackDistance;
        }

        private Vector3 ResolvePosition(ActionContext ctx)
        {
            switch (_space)
            {
                case ActionSpace.CameraRelative:
                    Vector3 right = Vector3.Cross(ctx.Up, ctx.Forward).normalized;
                    return ctx.Origin
                         + right * _offset.x
                         + ctx.Up * _offset.y
                         + ctx.Forward * _offset.z;

                case ActionSpace.WorldOffset:
                    if (ctx.HasTarget) return ctx.TargetPoint + _offset;
                    return (_fallbackDistance > 0f ? AheadOfCaster(ctx) : ctx.Origin) + _offset;

                case ActionSpace.WorldAbsolute:
                    return _offset;

                default:
                    return ctx.Origin;
            }
        }
    }
}
