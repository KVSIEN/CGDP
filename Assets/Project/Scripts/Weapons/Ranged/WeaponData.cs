using UnityEngine;
using CGD.Animation;
using CGD.Audio;
using CGD.Combat;
using CGD.Items;

namespace CGD.Weapons
{
    [CreateAssetMenu(fileName = "NewWeapon", menuName = "CGD/Weapons/Weapon Data")]
    public class WeaponData : ScriptableObject
    {
        [Header("Identity")]
        public string WeaponName = "Rifle";

        [Header("Fire Behavior")]
        public WeaponFireBehavior FireBehavior;

        [Header("On Hit")]
        [Tooltip("Status effects each hit may apply")]
        public StatusEffectApplication[] OnHitEffects;

        [Header("Firing")]
        public FireMode FireMode = FireMode.Auto;
        [Tooltip("Rounds per minute")]
        public float RoundsPerMinute = 750f;
        [Tooltip("Shots per burst (Burst mode only)")]
        public int BurstCount = 3;
        [Tooltip("Delay between shots within a burst")]
        public float BurstInterval = 0.075f;
        [Tooltip("Pellets fired per shot. Values above 1 produce shotgun-style spread. Damage is applied per pellet.")]
        public int PelletCount = 1;

        [Header("Charge (Charge fire mode)")]
        [Tooltip("Seconds of hold to reach full charge. Only used in Charge fire mode.")]
        [Min(0f)]
        public float ChargeTime = 0.8f;
        [Tooltip("Releasing before this fraction of ChargeTime cancels the shot with no ammo spent. 0 = any tap fires at that charge amount.")]
        [Range(0f, 1f)]
        public float MinChargeToFire = 0.15f;

        [Header("Draw Stances (bows)")]
        [Tooltip("The Weapon Mode key switches this weapon between a vertical and a horizontal draw")]
        public bool HasDrawStances;
        public DrawStance VerticalDraw   = new(1.25f, 1.15f, 0.6f);
        public DrawStance HorizontalDraw = new(0.65f, 0.8f,  1.8f);
        [Tooltip("Angle between neighbouring arrows of a multishot volley")]
        [Min(0f)]
        public float VolleySpacingDeg = 3f;

        public DrawStance StanceFor(DrawOrientation orientation) =>
            !HasDrawStances ? DrawStance.Neutral
            : orientation == DrawOrientation.Horizontal ? HorizontalDraw : VerticalDraw;

        [Header("Projectile Physics")]
        [Tooltip("Muzzle velocity at full charge (m/s). Only used when the equipped FireBehavior spawns projectiles — hitscan weapons ignore this field. Real-bullet range: ~400-1000 m/s; arrow-class: ~40-80; rocket-class: ~30-150.")]
        [Min(0.1f)]
        public float ProjectileSpeed = 900f;
        [Tooltip("How long a projectile lives before self-releasing (seconds).")]
        [Min(0.1f)]
        public float ProjectileLifetime = 5f;
        [Tooltip("Downward acceleration in m/s² applied to the projectile at full charge. 0 = perfectly straight flight (bullets, plasma). Higher = arrow-like arc.")]
        [Min(0f)]
        public float ProjectileGravity = 0f;
        [Tooltip("Flight time under which a shot resolves instantly as a raycast instead of spawning a projectile. Multiplied by the shot's speed to get the range, so faster rounds stay instant further out. 0 = always simulate a projectile.")]
        [Min(0f)]
        public float ProjectileInstantHitTime = 0.02f;
        [Tooltip("Speed multiplier when the shot is released at minimum charge. Only used with Charge fire mode; ignored otherwise.")]
        [Range(0.05f, 1f)]
        public float LowChargeSpeedMultiplier = 0.4f;
        [Tooltip("Gravity multiplier when the shot is released at minimum charge. Bows want this well above 1 so weak shots plummet.")]
        [Min(1f)]
        public float LowChargeGravityMultiplier = 3f;
        [Tooltip("Damage multiplier when the shot is released at minimum charge (a half-drawn bow hits softer). 1 = charge doesn't affect damage. Only used with Charge fire mode.")]
        [Range(0.05f, 1f)]
        public float LowChargeDamageMultiplier = 1f;

        // Per-weapon projectile physics resolved against a charge fraction. Non-charge
        // fire modes pass 1f and the multipliers become no-ops, so both callers can use
        // the same helper without special-casing.
        public float GetProjectileSpeed(float charge)
        {
            return ProjectileSpeed * Mathf.Lerp(LowChargeSpeedMultiplier, 1f, Mathf.Clamp01(charge));
        }

        public float GetProjectileGravity(float charge)
        {
            return ProjectileGravity * Mathf.Lerp(LowChargeGravityMultiplier, 1f, Mathf.Clamp01(charge));
        }

        public float GetChargeDamageScale(float charge)
        {
            return Mathf.Lerp(LowChargeDamageMultiplier, 1f, Mathf.Clamp01(charge));
        }

        [Header("Damage")]
        public float Damage = 25f;
        public DamageType DamageType = DamageType.Physical;
        [Range(0f, 1f)] public float ArmorPenetration = 0f;
        [Tooltip("Multiplier applied when hitting a critical hitbox region (the head by default)")]
        public float HeadshotMultiplier = 2f;
        [Tooltip("Full damage up to this distance (metres)")]
        public float RangeOptimal = 50f;
        [Tooltip("Damage reaches minimum at this distance")]
        public float RangeFalloffEnd = 150f;
        [Tooltip("Damage multiplier from RangeFalloffEnd out to MaxRange (0–1)")]
        [Range(0.1f, 1f)]
        public float DamageFalloffMin = 0.4f;
        [Tooltip("How far shots travel (metres). Past RangeFalloffEnd they still hit, at DamageFalloffMin damage. Never shorter than RangeFalloffEnd.")]
        [Min(0f)]
        public float MaxRange = 1000f;
        public float EffectiveMaxRange => Mathf.Max(MaxRange, RangeFalloffEnd);
        public LayerMask HitMask = ~0;
        [Tooltip("How far away enemies hear it (0 = silent)")]
        public float NoiseRadius = 40f;

        [Header("Ammo & Reload")]
        [Tooltip("Which shared pool this weapon draws from. Multiple weapons of the same AmmoType share their reserve.")]
        public AmmoType AmmoType = AmmoType.LightRounds;
        public int MagazineSize = 30;
        [Tooltip("Reload from empty")]
        public float ReloadTime = 2.6f;
        [Tooltip("Reload with a round still chambered (faster)")]
        public float TacticalReloadTime = 2.1f;
        [Tooltip("Share of the reload after which the rounds are in. Sprinting or swapping away after it skips the rest of the reload; before it, the reload is lost")]
        [Range(0.3f, 1f)] public float ReloadCommitPoint = 0.8f;
        [Tooltip("Rounds loaded per reload step: 0 = the whole magazine at once; 1 = one at a time (a pump shotgun, a bolt-action rifle); 2, 3… = that many per step. Each step takes Reload Time ÷ the steps a full load needs and is in for good once done: an interrupted reload keeps every step already loaded. With steps, Tactical Reload Time and the commit point don't apply")]
        [Min(0)] public int RoundsPerLoad;

        public bool LoadsInSteps => RoundsPerLoad > 0;

        // Steps a full load from empty needs, and so how much of the reload time each takes.
        public int LoadSteps(int magazineSize) => Mathf.Max(1, Mathf.CeilToInt(magazineSize / (float)Mathf.Max(1, RoundsPerLoad)));

        [Header("Accuracy")]
        [Tooltip("Cone half-angle while hip-firing (degrees)")]
        public float HipSpreadDeg  = 2.5f;
        [Tooltip("Cone half-angle while ADS (degrees)")]
        public float AdsSpreadDeg  = 0.01f;
        [Tooltip("How much bloom (SpreadPerShot) applies while fully ADS (0 = no bloom, 1 = same as hip). Ignored when AdsSpreadDeg is 0.")]
        [Range(0f, 1f)]
        public float AdsSpreadMultiplier = 0f;
        [Tooltip("ADS bloom multiplier at full recoil heat, so sustained ADS fire scatters more. Never lower than AdsSpreadMultiplier; ignored when AdsSpreadDeg or AdsSpreadMultiplier is 0.")]
        [Range(0f, 1f)]
        public float HotAdsSpreadMultiplier = 0.4f;
        [Tooltip("Spread added per shot (bloom)")]
        public float SpreadPerShot = 0.8f;
        [Tooltip("Spread degrees recovered per second when not shooting")]
        public float SpreadRecovery = 14f;
        [Tooltip("Maximum spread cap (degrees). At the cap the crosshair still pulses by SpreadPerShot with each shot and settles back before the next one.")]
        public float MaxSpread = 6f;

        // Heat (0–1) raises ADS bloom from AdsSpreadMultiplier toward HotAdsSpreadMultiplier.
        // AdsSpreadMultiplier = 0 is an explicit "no ADS bloom" switch that heat can't override.
        public float GetAdsSpreadMultiplier(float heat)
        {
            if (AdsSpreadDeg <= 0f || AdsSpreadMultiplier <= 0f) return 0f;
            return Mathf.Lerp(AdsSpreadMultiplier, Mathf.Max(AdsSpreadMultiplier, HotAdsSpreadMultiplier), heat);
        }

        [Header("Control — Kick")]
        [Tooltip("Per-shot recoil magnitude (degrees): x = horizontal, y = vertical")]
        public Vector2 RecoilScale = new Vector2(0.55f, 1.2f);
        [Tooltip("Randomness applied per shot, as a fraction of RecoilScale: x = horizontal, y = vertical")]
        public Vector2 RecoilJitter = new Vector2(0.35f, 0.1667f);
        [Tooltip("Authored horizontal lean applied to every shot (-1 full left, 0 none, 1 full right)")]
        [Range(-1f, 1f)]
        public float RecoilHorizontalBias = 0.15f;
        [Tooltip("Alternating: drift ping-pongs left/right when it hits either cap (signature spray patterns). OneWay: drift only pushes in the bias direction and levels off at the cap.")]
        public HorizontalDriftMode HorizontalDriftMode = HorizontalDriftMode.Alternating;
        [Tooltip("How the held gun moves on each shot (visual only): 0 drives straight back into the hand (low bore axis: Glock, M9, Vector), 1 flips the muzzle up (high bore axis or big calibre: M1911, Desert Eagle), 0.5 balanced")]
        [Range(0f, 1f)]
        public float MuzzleFlip = BalancedMuzzleFlip;
        public const float BalancedMuzzleFlip = 0.5f;
        [Tooltip("Where held fire levels off vertically (degrees of accumulated upward recoil). Past the soft-cap start the climb slows and settles around this point; every shot still kicks and jitters, and the aim moves around the cap instead of sitting on it.")]
        public float MaxAccumulatedRecoil = 14f;
        [Tooltip("Where sideways drift levels off (degrees of accumulated recoil, either direction). Alternating drift that reaches it swings back the other way; OneWay drift settles around it.")]
        public float MaxAccumulatedHorizontalRecoil = 7f;
        [Tooltip("Fraction of each cap where the climb starts to slow (0 = slows from the first shot, 1 = a hard cap that holds the aim exactly at the cap)")]
        [Range(0f, 1f)]
        public float RecoilSoftCapStart = DefaultRecoilSoftCapStart;
        public const float DefaultRecoilSoftCapStart = 0.5f;
        [Tooltip("Kick multiplier on the first shot of a full-auto or burst spray, so the opening round punches harder than the steady spray (1 = no extra kick). Semi-auto and charged shots ignore it")]
        [Min(1f)]
        public float FirstShotRecoilMultiplier = DefaultFirstShotRecoilMultiplier;
        public const float DefaultFirstShotRecoilMultiplier = 1.35f;

        [Tooltip("How the shot kick is shared out between rise, swing, roll, hop, pushback and view roll (visual only)")]
        public KickWeights KickWeights = KickWeights.Identity;

        [Header("Control — Buildup")]
        [Tooltip("Heat added per shot, as a fraction of full heat (0.1 = full after 10 shots, 0 = no build-up)")]
        [Range(0f, 1f)]
        public float RecoilHeatPerShot = 0.08f;
        [Tooltip("Heat lost per second once the weapon stops firing (1 = full heat clears in 1 second)")]
        [Min(0f)]
        public float RecoilHeatCooldown = 1.5f;
        [Tooltip("Kick multiplier at full heat; kick scales linearly from 1× at no heat (1 = no build-up)")]
        [Min(1f)]
        public float MaxHeatRecoilMultiplier = 1.6f;
        [Tooltip("Jitter multiplier at full heat (higher = late shots less predictable; 1 = no change)")]
        [Range(1f, 5f)]
        public float RecoilHeatJitterMultiplier = 1.75f;

        [Header("Control — Recovery")]
        [Tooltip("Speed at which accumulated recoil recovers toward zero (higher = snappier)")]
        public float RecoilRecoverySpeed = 6f;
        [Tooltip("Fraction of recoil that is returned to the aim direction (0 = BF-style stays, 1 = CoD-style full return)")]
        [Range(0f, 1f)]
        public float RecoilRecoveryFraction = 0.72f;
        [Tooltip("Seconds after the last shot before aim starts recovering. Should be slightly longer than the fire interval so recovery never fights the kick.")]
        public float RecoilRecoveryDelay = 0.12f;
        [Tooltip("Fraction of recoil returned to aim direction while ADS (1 = full return to origin)")]
        [Range(0f, 1f)]
        public float AdsRecoilRecoveryFraction = 1f;
        [Tooltip("Multiplier applied to all recoil amounts while ADS")]
        [Range(0f, 1f)]
        public float AdsRecoilMultiplier = 0.45f;
        [Tooltip("Camera vertical recoil kick while hip-firing (0 = spread only, 1 = full kick)")]
        [Range(0f, 1f)]
        public float HipRecoilVerticalMultiplier = 0.15f;
        [Tooltip("Camera horizontal recoil kick while hip-firing (0 = spread only, 1 = full kick)")]
        [Range(0f, 1f)]
        public float HipRecoilHorizontalMultiplier = 0.15f;

        [Header("Handling")]
        [Tooltip("What the Melee key does with this weapon in hand — a bash; its start parries. Empty = fists")]
        public MeleeWeaponData QuickMelee;
        [Tooltip("Seconds to draw and ready the weapon after swapping to this slot")]
        public float DrawTime = 0.5f;
        [Tooltip("How heavily the weapon lags behind look input (0 = rigid, 1 = heavy). Higher = worse handling.")]
        [Range(0f, 1f)]
        public float LookSwayAmount = 0.5f;
        [Tooltip("Spring stiffness that settles the weapon back after a look input (higher = snappier)")]
        public float LookSwayRecovery = 10f;
        [Tooltip("Passive breathing sway amplitude while idle (degrees)")]
        public float IdleSwayAmount = 0.4f;
        [Tooltip("Idle sway pattern frequency (Hz)")]
        public float IdleSwaySpeed = 0.7f;
        [Tooltip("Sway amplitude while walking/sprinting, scaled by move speed. All sway fades out while aiming so the sights stay on the crosshair.")]
        public float MoveSwayAmount = 1.0f;
        [Tooltip("Per-axis share of the look and idle sway above")]
        public SwayWeights SwayWeights = SwayWeights.Identity;
        [Tooltip("Extra cone while moving, as a fraction of the cone at full run speed (0 = moving doesn't open it, 1 = doubles it)")]
        [Min(0f)] public float MoveSpread = 0f;
        [Tooltip("Extra cone while airborne, as a fraction of the cone (0 = none)")]
        [Min(0f)] public float AirSpread = 0f;

        [Header("ADS")]
        [Tooltip("Camera field-of-view while fully aimed (degrees). Lower = more zoom. Sniper scopes want 20-30, ARs 40-45, pistols 55-60.")]
        [Min(1f)]
        public float AdsFovDeg = 45f;
        [Tooltip("Speed at which the ADS transition proceeds. Higher = snappier aim-in/aim-out. Snipers ~5, ARs ~10, pistols ~15+.")]
        [Min(0.1f)]
        public float AdsSpeed = 10f;

        [Header("Audio")]
        public SoundBank FireSound;
        public SoundBank ReloadSound;
        [Tooltip("Played when the player tries to fire with an empty magazine")]
        public SoundBank EmptySound;

        [Header("Animation")]
        [Tooltip("This weapon's first-person clips, as an Animator Override Controller made from the shared viewmodel controller. Empty = the controller's own clips")]
        public AnimatorOverrideController ViewmodelAnimations;
        [Tooltip("Sounds for the cues this weapon's clips raise (magazine out/in, chamber…)")]
        public AnimationCueSoundSet CueSounds;
    }
}
