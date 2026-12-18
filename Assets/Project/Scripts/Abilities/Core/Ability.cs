using UnityEngine;
using CGD.Combat;
using CGD.Meters;
using CGD.Targeting;

namespace CGD.Abilities
{
    // Base class for all abilities. Create a new ability by inheriting from this
    // and implementing Execute. Add the CreateAssetMenu attribute so it appears
    // in the Project right-click menu.
    public abstract class Ability : ScriptableObject
    {
        [Header("Info")]
        public string DisplayName = "Ability";
        public Color  SlotColor   = new Color(0.3f, 0.55f, 1f, 1f);
        [Tooltip("Shown on its ability slot; without one the slot shows its name")]
        public Sprite Icon;

        [Header("Cooldown")]
        [Tooltip("Seconds to recharge one charge")]
        public float Cooldown = 5f;
        [Tooltip("Uses stored at once; spent charges recharge one after another")]
        [Min(1)] public int MaxCharges = 1;
        [Tooltip("What refills charges: the cooldown, the Surge gauge filling up (a charge per full gauge), or both")]
        public ChargeSource ChargeSource = ChargeSource.Cooldown;

        [Header("Cost")]
        [Tooltip("Resource spent on each use (mana, energy...). Leave Meter empty for none.")]
        public MeterCost Cost;

        [Header("Surge")]
        [Tooltip("This ability's own gauge, filled by combat actions (uncommon: most abilities only use a cooldown)")]
        public SurgeSettings Surge = new();
        [Tooltip("Share of the Surge gauge each use needs and spends (0 = none)")]
        [Range(0f, 1f)] public float SurgeCost;
        [Tooltip("Optional: spend more Surge than the cost for a stronger cast")]
        public ResourceScaling Scaling = new();

        [Header("Casting")]
        [Tooltip("Delay between pressing the key and the ability firing (0 = instant). Cancelled if the player is stunned, mantling or rolling.")]
        [Min(0f)] public float CastTime = 0f;

        [Header("Look")]
        [Tooltip("How it shows when an enemy uses it, on every enemy that has it (placeholder effects)")]
        public AbilityLook Look;

        // Whether using the ability now would do anything. Returning false keeps the
        // charge (e.g. Heal at full health). Checked when pressed and again after casting.
        public virtual bool CanExecute(AbilityContext ctx) => true;

        public abstract void Execute(AbilityContext ctx);

        // Whether CanExecute depends on where the caster is aiming (a cone or a ray of targets in
        // front of it). An enemy turns its aim to its target before asking, so the answer is
        // about the target and not about wherever it last aimed.
        public virtual bool ChecksAim => false;

        // What it hits, for effects that draw its hitbox (AbilityLook.ShowArea). None unless it
        // hits a fixed shape round the caster or in front of it.
        public virtual TargetArea Area => TargetArea.None;

        // Seconds what it leaves on the caster lasts (a buff), for effects that show it; 0 = nothing lasting.
        public virtual float EffectDuration => 0f;

        // What it gives each target back (health, shield, plating), for a support ally to go only to those short
        // of it; null when it doesn't say (a rally helps either way).
        public virtual RestoreKinds? Restores => null;

        // Who can cast it, by the parts it needs from its caster. Only abilities the player can use
        // may be slotted or granted by gear.
        public virtual AbilityUsers Users => AbilityUsers.Anyone;

        public bool UsableBy(AbilityUsers who) => (Users & who) == who;

        // Whether casting it gives the caster away while hiding (in a bush, say). Abilities
        // that are themselves about hiding say no.
        public virtual bool GivesAway => true;

        // Damage and on-hit effects after resource scaling (ctx.Power and ctx.BonusEffects).
        protected static float Scaled(float damage, AbilityContext ctx) => damage * ctx.Power;

        protected static StatusEffectApplication[] WithBonusEffects(StatusEffectApplication[] own, AbilityContext ctx) =>
            StatusEffectApplication.Combine(own, ctx.BonusEffects);
    }
}
