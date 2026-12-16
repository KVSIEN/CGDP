using CGD.Combat;

namespace CGD.Abilities
{
    // The context of an action timeline an ability plays: the timeline's own state plus the one
    // casting it, so events can act on the caster (move it, buff it, put up a reflect) and not only
    // strike what is in front of it. A timeline played any other way (a weapon's swing, a reflect's
    // counter) has a plain ActionContext, and events that need a caster do nothing there.
    public class AbilityActionContext : ActionContext
    {
        public AbilityContext Caster;

        // What this cast's resource scaling and Ability Power gave it. Damage events read it through
        // DamageScale; events that give something (a heal, a buff) opt in to it themselves.
        public float Power => Caster != null ? Caster.Power : 1f;

        // A hit an ability's event builds also carries the status effects its Surge spend added.
        public override DamageInfo Prepare(DamageInfo info)
        {
            info = base.Prepare(info);
            return info.WithOnHitEffects(StatusEffectApplication.Combine(info.OnHitEffects, Caster?.BonusEffects));
        }
    }
}
