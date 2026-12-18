using CGD.Abilities;

namespace CGD.Tests
{
    // An ability that only counts how it was used, for testing what surrounds it.
    internal class TestAbility : Ability
    {
        public AbilityUsers WhoCanUse = AbilityUsers.Anyone;
        public bool  Executable = true;
        public int   Executions;
        public float PowerSeen;

        public override AbilityUsers Users => WhoCanUse;

        public override bool CanExecute(AbilityContext ctx) => Executable;

        public override void Execute(AbilityContext ctx)
        {
            Executions++;
            PowerSeen = ctx.Power;
        }
    }
}
