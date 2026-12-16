using UnityEngine;

namespace CGD.Abilities
{
    // Which way a dash or blink goes, measured on the ground.
    public enum MoveHeading
    {
        [Tooltip("Where the caster is aiming")]
        Aim,
        [Tooltip("Towards the target: the point a ground selector picked, or an enemy's aim point (falls back to Aim without one)")]
        TowardTarget,
        [Tooltip("Away from the target: a retreat (falls back to Aim without one)")]
        AwayFromTarget,
        [Tooltip("The way the caster itself faces, whatever it aims at: to dash away it has to turn its back first")]
        Facing,
    }

    internal static class MoveHeadings
    {
        // The flattened direction of `heading`, and how far the target is on the ground (infinity without one).
        public static Vector3 Resolve(MoveHeading heading, AbilityActionContext ctx, out float targetDistance)
        {
            targetDistance = float.PositiveInfinity;
            Vector3 from = ctx.Caster.CasterTransform.position;

            if (heading == MoveHeading.Facing)
            {
                Vector3 facing = ctx.Caster.CasterTransform.forward;
                facing.y = 0f;
                return facing.normalized;
            }

            if (heading != MoveHeading.Aim && TryGetTarget(ctx, out Vector3 target))
            {
                Vector3 toTarget = target - from;
                toTarget.y = 0f;
                float distance = toTarget.magnitude;
                if (distance > 0.01f)
                {
                    targetDistance = distance;
                    return heading == MoveHeading.TowardTarget ? toTarget / distance : -toTarget / distance;
                }
            }

            Vector3 aim = ctx.Forward;
            aim.y = 0f;
            if (aim.sqrMagnitude < 0.0001f)
            {
                aim = ctx.Caster.CasterTransform.forward;
                aim.y = 0f;
            }
            return aim.normalized;
        }

        private static bool TryGetTarget(AbilityActionContext ctx, out Vector3 point)
        {
            if (ctx.HasTarget)
            {
                point = ctx.TargetPoint;
                return true;
            }

            point = ctx.Caster.AimPoint;
            return ctx.Caster.HasAimPoint;
        }
    }
}
