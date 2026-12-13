namespace CGD.Combat
{
    // How a character takes one kind of status, all its tags together: immune if any tag makes it
    // so, otherwise every tag's multipliers multiplied.
    public readonly struct StatusResponse
    {
        public readonly bool  Immune;
        public readonly float Chance;
        public readonly float Potency;
        public readonly float Duration;

        public StatusResponse(bool immune, float chance, float potency, float duration)
        {
            Immune   = immune;
            Chance   = chance;
            Potency  = potency;
            Duration = duration;
        }

        // Takes it exactly as the source deals it.
        public static StatusResponse Neutral => new(false, 1f, 1f, 1f);

        public bool IsNeutral => !Immune && Chance == 1f && Potency == 1f && Duration == 1f;

        public StatusResponse With(StatusAffinity affinity) =>
            new(Immune || affinity.Immune, Chance * affinity.Chance, Potency * affinity.Potency, Duration * affinity.Duration);

        // The source's dose as this character takes it.
        public StatusDose Scale(StatusDose dose, StatusEffect effect) =>
            Potency == 1f && Duration == 1f ? dose : new StatusDose(dose.Potency * Potency, dose.DurationOf(effect) * Duration);
    }
}
