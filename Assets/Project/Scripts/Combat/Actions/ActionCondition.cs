namespace CGD.Combat
{
    // When an action event goes off, judged against what the timeline has struck so far: a siphon
    // that heals only if the blow landed, a counter that follows only a miss.
    public enum ActionCondition
    {
        Always,
        IfHit,
        IfNoHit,
    }

    public static class ActionConditions
    {
        public static bool IsMet(this ActionCondition condition, ActionContext ctx) => condition switch
        {
            ActionCondition.IfHit   => ctx.HitAnything,
            ActionCondition.IfNoHit => !ctx.HitAnything,
            _                       => true,
        };
    }
}
