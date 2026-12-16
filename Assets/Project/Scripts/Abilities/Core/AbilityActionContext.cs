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
    }
}
