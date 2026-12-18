namespace CGD.Weapons
{
    // The attack a press turns into: which step swings, what the animator is told, and where
    // the combo goes from it.
    public readonly struct MeleeMove
    {
        // Animator indices beside the light combo's own (0, 1, 2…).
        public const int HeavyIndex    = -1;
        public const int BashIndex     = -2;
        public const int SprintIndex   = -3;
        public const int AirIndex      = -4;
        public const int DodgeIndex    = -5;
        // A heavy finisher after light step N is FinisherIndexBase − N (−10, −11…).
        public const int FinisherIndexBase = -10;

        public readonly MeleeAttackStep Step;
        public readonly int  AnimationIndex;
        // The light step this counts as, so the combo carries on after it; −1 ends the combo.
        public readonly int  ComboStep;
        // Paid at the heavy attack's stamina cost.
        public readonly bool IsHeavy;

        private MeleeMove(MeleeAttackStep step, int animationIndex, int comboStep, bool heavy)
        {
            Step           = step;
            AnimationIndex = animationIndex;
            ComboStep      = comboStep;
            IsHeavy        = heavy;
        }

        public static MeleeMove Light(MeleeAttackStep step, int comboStep) => new(step, comboStep, comboStep, false);
        public static MeleeMove Opener(MeleeAttackStep step, int animationIndex) => new(step, animationIndex, 0, false);
        public static MeleeMove Heavy(MeleeAttackStep step) => new(step, HeavyIndex, -1, true);
        public static MeleeMove Finisher(MeleeAttackStep step, int afterStep) => new(step, FinisherIndexBase - afterStep, -1, true);
    }
}
