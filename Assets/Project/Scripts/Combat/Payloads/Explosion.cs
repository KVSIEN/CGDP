using System.Collections.Generic;
using UnityEngine;
using CGD.Audio;
using CGD.CameraEffects;

namespace CGD.Combat
{
    // The one explosion every system sets off: everyone the blast reaches is hit once (through
    // AreaHits, so cover and shield walls count), loose bodies are thrown, and it is heard, felt
    // and seen. Teams decide who is actually hurt, as for any hit. Shared buffers: blasts resolve
    // one at a time on the main thread.
    public static class Explosion
    {
        private const float PushUpward = 0.3f;

        private static readonly AreaHits Area = new(64);
        private static readonly HashSet<Rigidbody> Pushed = new();

        public static void Detonate(in ExplosionRequest blast)
        {
            if (blast.Radius <= 0f) return;

            Area.Gather(blast.Centre, blast.Radius, blast.HitMask, blast.CoverMask, blast.Ignore);
            HurtTargets(blast);
            Push(blast);

            blast.Sound.TryPlay(blast.Centre);
            if (blast.NoiseRadius > 0f)  Noise.Emit(blast.Centre, blast.NoiseRadius, blast.Damage.Source);
            if (blast.CameraTrauma > 0f) CameraImpulses.Emit(blast.Centre, blast.ShakeRadius, blast.CameraTrauma);
            ExplosionFlash.Spawn(blast.Flash, blast.Centre + blast.FlashOffset, blast.Radius, blast.FlashColor);
        }

        // Full damage at the centre, less toward the rim by its falloff.
        private static void HurtTargets(in ExplosionRequest blast)
        {
            bool  hasEffects = blast.Damage.OnHitEffects != null && blast.Damage.OnHitEffects.Length > 0;
            float falloff    = Mathf.Clamp01(blast.EdgeFalloff);

            foreach (AreaHit hit in Area.Hits)
            {
                if (hit.Target == blast.Spared) continue;

                float scale = falloff > 0f ? Mathf.Lerp(1f, 1f - falloff, hit.Distance / blast.Radius) : 1f;
                if (blast.SkipHarmless && blast.Damage.RawDamage * scale <= 0f && !hasEffects) continue;

                hit.Target.TakeDamage(scale < 1f ? blast.Damage.WithDamageScale(scale) : blast.Damage);
            }
        }

        private static void Push(in ExplosionRequest blast)
        {
            if (blast.PushForce <= 0f) return;

            Pushed.Clear();
            for (int i = 0; i < Area.ColliderCount; i++)
            {
                Rigidbody body = Area.ColliderAt(i).attachedRigidbody;
                if (body == null || body == blast.PushExempt || body.isKinematic || !Pushed.Add(body)) continue;
                body.AddExplosionForce(blast.PushForce, blast.Centre, blast.Radius, PushUpward, ForceMode.Impulse);
            }
        }
    }
}
