using System;
using UnityEngine;
using CGD.Combat;
using CGD.Core;
using CGD.Player;
using CGD.Targeting;

namespace CGD.Abilities
{
    // Dashes the caster: the player performs a dodge-style move (steered, committed, with i-frames,
    // like DashAbility); an enemy dashes a set distance along the NavMesh, stopping short of walls and
    // ledges. Strikes placed at later frames land where the dash ended up.
    [Serializable]
    public class DashEvent : IActionEvent, IAbilityGate
    {
        [SerializeField] private int _startFrame;
        [SerializeField] private ActionCondition _when;

        [Header("Player")]
        [Tooltip("The move the player performs; it sets the distance, speed and direction from the player's input. Its stage cooldowns and cost are ignored. Empty = the player doesn't dash")]
        [SerializeField] private DodgeDefinition _playerMove;

        [Header("Enemies")]
        [SerializeField] private MoveHeading _heading = MoveHeading.TowardTarget;
        [Tooltip("Metres it covers at most, unless a wall or ledge stops it sooner")]
        [SerializeField, Min(0.5f)] private float _distance = 6f;
        [Tooltip("Metres short of the target it stops, so it lands in front of it and not on top (towards the target only)")]
        [SerializeField, Min(0f)] private float _stopShort = 1.2f;
        [Tooltip("Seconds the dash takes")]
        [SerializeField, Min(0.05f)] private float _seconds = 0.25f;

        [Header("Trail (enemies)")]
        [Tooltip("Pooled prefab with a DamageZone (Prefabs/VFX/DamageZone): a patch is left every Spacing metres along the dash, as burning floor rivals route round. Empty = no trail")]
        [SerializeField] private GameObject _trailPrefab;
        [Tooltip("Metres between the patches; with a patch Radius above half of this they join up")]
        [SerializeField, Min(0.25f)] private float _trailSpacing = 1.5f;
        [SerializeField] private ZoneSettings _trailZone = new() { Radius = 1.1f, Duration = 4f, Glow = ZoneGlow.Pulse };
        [Tooltip("Applied on every tick to everyone hostile standing in the trail (Fire)")]
        [SerializeField] private StatusEffectApplication[] _trailEffects;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;

        public bool? CanAct(AbilityContext caster)
        {
            if (_when != ActionCondition.Always) return null;
            if (caster.Dodge != null) return _playerMove != null && caster.Dodge.CanPerform(_playerMove);
            return caster.Dasher != null && !caster.Dasher.IsDashing;
        }

        public void OnEnter(ActionContext ctx)
        {
            if (!_when.IsMet(ctx) || ctx is not AbilityActionContext action) return;

            AbilityContext caster = action.Caster;
            if (caster.Dodge != null)
            {
                if (_playerMove != null) caster.Dodge.TryPerform(_playerMove);
                return;
            }

            if (caster.Dasher == null || caster.Dasher.IsDashing) return;

            Vector3 direction = MoveHeadings.Resolve(_heading, action, out float toTarget);
            float distance = _heading == MoveHeading.TowardTarget ? Mathf.Min(_distance, toTarget - _stopShort) : _distance;
            if (distance <= 0.1f) return;

            if (_trailPrefab == null)
            {
                caster.Dasher.Begin(direction, distance, _seconds, distance, null);
                return;
            }

            caster.Dasher.Begin(direction, distance, _seconds, _trailSpacing, point => DropPatch(point, action));
        }

        private void DropPatch(Vector3 point, AbilityActionContext ctx)
        {
            Vector3 spot = TargetQuery.FloorBelow(point + Vector3.up) + Vector3.up * 0.05f;
            GameObject spawned = PrefabPool.Spawn(_trailPrefab, spot, Quaternion.identity);
            if (spawned.TryGetComponent(out DamageZone zone))
                zone.Begin(_trailZone, _trailZone.Radius, ctx.Source, ctx.HitMask, _trailEffects, ctx.Caster.Health);
        }

        public void OnTick(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }
    }
}
