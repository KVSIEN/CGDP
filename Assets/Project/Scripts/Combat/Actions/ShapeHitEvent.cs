using System;
using System.Collections.Generic;
using UnityEngine;

namespace CGD.Combat
{
    [Serializable]
    public class ShapeHitEvent : IActionEvent
    {
        private static readonly ShapeHits Shapes = new();

        [SerializeField] private int _startFrame;
        [SerializeField] private int _endFrame = -1;

        [Header("Shape")]
        [SerializeField] private HitShape _shape = HitShape.SphereCast;
        [SerializeField] private ActionSpace _space = ActionSpace.CameraRelative;
        [SerializeField] private float _range = 1.8f;
        [SerializeField] private float _radius = 0.25f;
        [SerializeField] private Vector3 _offset;

        [Header("Arc")]
        [Range(10f, 360f)]
        [SerializeField] private float _arcDeg = 90f;
        [Range(2, 24)]
        [SerializeField] private int _rayCount = 5;

        [Header("Box")]
        [SerializeField] private Vector3 _halfExtents = new(0.5f, 0.5f, 0.5f);

        [Header("Damage")]
        [Tooltip("In a weapon's attack: a multiple of the attack step's hit (1 = the weapon's full rolled damage), with the step's own armor penetration, crits, type and effects in place of the ones below. Anywhere else: the damage itself")]
        [SerializeField] private float _damage = 20f;
        [Range(0f, 1f)]
        [SerializeField] private float _armorPenetration;
        [SerializeField] private DamageType _damageType = DamageType.Physical;
        [SerializeField] private float _criticalMultiplier = 1.5f;
        [SerializeField] private StatusEffectApplication[] _onHitEffects;

        [Header("Behavior")]
        [Tooltip("True = one hit per target across all events in the timeline. False = per-event dedup. Ignored in a hit group, which is its own one-hit-per-target set")]
        [SerializeField] private bool _useSharedDedup = true;
        [Tooltip("True = Hitbox.ApplyHit with region resolution (point hits). False = FindDamageable + TakeDamage (area hits).")]
        [SerializeField] private bool _usePointHit = true;
        [Tooltip("0 = none. Events sharing a group strike as one attack: a target several of them touch on the same tick takes only the highest-priority hit, and the group hits a target once per timeline (a slam's shockwave under its blade, say)")]
        [Min(0)]
        [SerializeField] private int _hitGroup;
        [Tooltip("Within its hit group, which event lands when several touch a target on the same tick: higher wins, the earlier event on a tie")]
        [SerializeField] private int _hitPriority;

        public int StartFrame => _startFrame;
        public int EndFrame => _endFrame;

        public void OnEnter(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }

        public void OnTick(ActionContext ctx)
        {
            ResolveOriginAndForward(ctx, out Vector3 origin, out Vector3 forward, out Vector3 up);
            // A grouped event leaves dedup to its group, which hears every touch this tick.
            HashSet<IDamageable> dedup = _hitGroup > 0 ? null
                                       : _useSharedDedup ? ctx.SharedHits : ctx.EventHits[ctx.CurrentEventIndex];

            Shapes.Clear();
            Shapes.Cover = ctx.CoverMask;
            switch (_shape)
            {
                case HitShape.SphereCast:
                    Shapes.Cast(origin, forward, _radius, _range, ctx.HitMask, ctx.SourceRoot, dedup);
                    if (ctx.DebugDraw) Debug.DrawRay(origin, forward * _range, Color.red, ctx.DebugDuration);
                    break;

                case HitShape.Arc:
                    Shapes.Fan(origin, forward, up, _arcDeg, _rayCount, _radius, _range, ctx.HitMask, ctx.SourceRoot, dedup);
                    if (ctx.DebugDraw) DrawArc(ctx, origin, forward, up);
                    break;

                case HitShape.Sphere:
                    Vector3 sphereCenter = origin + forward * _range;
                    Shapes.Sphere(sphereCenter, _radius, ctx.Origin, ctx.HitMask, ctx.SourceRoot, dedup);
                    if (ctx.DebugDraw) DebugDrawUtil.Sphere(sphereCenter, _radius, Color.cyan, ctx.DebugDuration);
                    break;

                case HitShape.Box:
                    Vector3 boxCenter = origin + forward * _range;
                    Quaternion orientation = Quaternion.LookRotation(forward, ctx.Up);
                    Shapes.Box(boxCenter, _halfExtents, orientation, ctx.Origin, ctx.HitMask, ctx.SourceRoot, dedup);
                    if (ctx.DebugDraw) DebugDrawUtil.Box(boxCenter, _halfExtents, orientation, Color.green, ctx.DebugDuration);
                    break;
            }

            ApplyHits(ctx);
        }

        private void ResolveOriginAndForward(ActionContext ctx,
            out Vector3 origin, out Vector3 forward, out Vector3 up)
        {
            forward = ctx.Forward;
            up = ctx.Up;

            switch (_space)
            {
                case ActionSpace.CameraRelative:
                    Vector3 right = Vector3.Cross(up, forward).normalized;
                    origin = ctx.Origin
                           + right * _offset.x
                           + up * _offset.y
                           + forward * _offset.z;
                    break;

                case ActionSpace.WorldOffset:
                    origin = (ctx.HasTarget ? ctx.TargetPoint : ctx.Origin) + _offset;
                    forward = Vector3.forward;
                    up = Vector3.up;
                    break;

                case ActionSpace.WorldAbsolute:
                    origin = _offset;
                    forward = Vector3.forward;
                    up = Vector3.up;
                    break;

                default:
                    origin = ctx.Origin;
                    break;
            }
        }

        private void ApplyHits(ActionContext ctx)
        {
            if (Shapes.Hits.Count == 0) return;

            // Like a swing hit event, so a weapon's stats reach every volume of its attack.
            DamageInfo info = ctx.HasStrike ? ctx.Strike.WithDamageScale(_damage) : ctx.Prepare(new DamageInfo(
                _damage, _armorPenetration, _damageType,
                _criticalMultiplier, ctx.Source, _onHitEffects));

            foreach (ShapeHit hit in Shapes.Hits)
            {
                if (_hitGroup > 0) ctx.Groups.Offer(new OfferedHit(_hitGroup, _hitPriority, hit, info, _usePointHit, reportImpact: false));
                else               ActionHits.Apply(ctx, hit.Collider, hit.Target, info, hit.Point, hit.Normal, _usePointHit, reportImpact: false);
            }
        }

        private void DrawArc(ActionContext ctx, Vector3 origin, Vector3 forward, Vector3 up)
        {
            int rays = Mathf.Max(_rayCount, 2);
            for (int i = 0; i < rays; i++)
                Debug.DrawRay(origin, ShapeHits.FanDirection(forward, up, _arcDeg, rays, i) * _range, Color.yellow, ctx.DebugDuration);
        }
    }
}
