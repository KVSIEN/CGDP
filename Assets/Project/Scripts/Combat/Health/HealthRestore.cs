using UnityEngine;

namespace CGD.Combat
{
    // What gives a character something back: health, shield, plating, and a cleanse of its status
    // effects. The one rule an ability's heal, a shield projector, a field repair and a timeline's
    // effect event share, so what counts as "would help" and "helped" is the same everywhere.
    public static class HealthRestore
    {
        // Whether any of it would change anything for `target` (a full-health ally with nothing to cleanse: no).
        public static bool Helps(HealthManager target, float heal, float shield, float plating, bool cleanse) =>
            (heal    > 0f && target.Health  < target.MaxHealth) ||
            (shield  > 0f && target.Shield  < target.MaxShield) ||
            (plating > 0f && target.Plating < target.MaxPlating) ||
            (cleanse && target.TryGetComponent(out StatusEffectController status) && status.HasAny);

        // Gives it back, up to the maximums. The dead are past helping.
        public static void Apply(HealthManager target, float heal, float shield, float plating, bool cleanse)
        {
            if (target.IsDead) return;

            if (heal    > 0f) target.Heal(heal);
            if (shield  > 0f) target.RestoreShield(shield);
            if (plating > 0f) target.RestorePlating(plating);
            if (cleanse && target.TryGetComponent(out StatusEffectController status)) status.Clear();
        }
    }
}
