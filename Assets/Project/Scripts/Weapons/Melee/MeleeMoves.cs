namespace CGD.Weapons
{
    // Picks the attack a press becomes, the way action games branch a moveset:
    //   Heavy after light step N → that step's finisher, if the weapon has one (light → heavy and
    //   light → light → heavy are different moves); otherwise, or with no light before it, the
    //   heavy attack. Either ends the combo.
    //   A light press that opens a combo → the opener for what the wielder is doing, airborne
    //   before just-dodged before sprinting, standing in for the first light step so the combo
    //   carries on from the second. Mid-combo a light press is always the next step, so weaving
    //   a dodge between steps still continues the string.
    public static class MeleeMoves
    {
        public static MeleeMove Pick(MeleeWeaponData data, ComboState combo, float now, bool heavy, MeleeMoveContext context)
        {
            if (heavy)
            {
                int after = combo.LastStepAt(now);
                MeleeAttackStep finisher = FinisherAfter(data, after);
                return finisher != null ? MeleeMove.Finisher(finisher, after) : MeleeMove.Heavy(data.HeavyAttack);
            }

            if (!combo.IsOpen(now) && TryOpener(data, context, out MeleeMove opener)) return opener;

            int step = combo.StepAt(now);
            return MeleeMove.Light(data.LightCombo[step], step);
        }

        private static MeleeAttackStep FinisherAfter(MeleeWeaponData data, int step)
        {
            OptionalMeleeAttack[] finishers = data.HeavyFinishers;
            if (step < 0 || finishers == null || step >= finishers.Length) return null;
            return finishers[step]?.StepOrNull;
        }

        private static bool TryOpener(MeleeWeaponData data, MeleeMoveContext context, out MeleeMove move)
        {
            MeleeAttackStep step;
            if (context.Airborne && (step = data.AirAttack?.StepOrNull) != null)
                move = MeleeMove.Opener(step, MeleeMove.AirIndex);
            else if (context.SinceDodge <= data.DodgeAttackWindow && (step = data.DodgeAttack?.StepOrNull) != null)
                move = MeleeMove.Opener(step, MeleeMove.DodgeIndex);
            else if (context.Sprinting && (step = data.SprintAttack?.StepOrNull) != null)
                move = MeleeMove.Opener(step, MeleeMove.SprintIndex);
            else
            {
                move = default;
                return false;
            }
            return true;
        }
    }
}
