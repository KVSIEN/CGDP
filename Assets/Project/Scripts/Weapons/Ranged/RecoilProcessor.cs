using UnityEngine;

namespace CGD.Weapons
{
    // Per-burst recoil state. Held fire climbs freely up to a soft limit, then a spring pulls
    // back the part of each kick that goes past it, so a long spray settles around its cap
    // (vertically and sideways) while every shot keeps its full jitter, instead of hitting a
    // wall where the aim goes flat on one axis.
    public class RecoilProcessor
    {
        private WeaponData _data;

        private float   _accVert;
        private float   _accHoriz;
        private float   _heat;
        private float   _driftSign = 1f;
        private bool    _wasFiring;
        private bool    _burstStarted;
        private Vector2 _pendingSettle;

        // 0..1; consumed by SpreadProcessor for ADS bloom scaling and passed back into
        // Fire() indirectly through the WeaponData multipliers each shot.
        public float Heat => _heat;

        public void Configure(WeaponData data)
        {
            _data = data;
            Reset();
        }

        public void Reset()
        {
            _heat      = 0f;
            _wasFiring = false;
            ResetBurst();
        }

        // Called on each shot. Advances heat, computes this shot's kick along both axes, and
        // works out how much of it the spring returns before the next shot (see Tick).
        public RecoilShot Fire(float adsT)
        {
            float vertMult  = Mathf.Lerp(_data.HipRecoilVerticalMultiplier,   _data.AdsRecoilMultiplier, adsT);
            float horizMult = Mathf.Lerp(_data.HipRecoilHorizontalMultiplier, _data.AdsRecoilMultiplier, adsT);

            // Heat is read BEFORE this shot adds to it, so the first shot kicks at 1× heat.
            float kickHeat   = Mathf.Lerp(1f, _data.MaxHeatRecoilMultiplier,    _heat);
            float jitterHeat = Mathf.Lerp(1f, _data.RecoilHeatJitterMultiplier, _heat);
            _heat = Mathf.Min(_heat + _data.RecoilHeatPerShot, 1f);

            float firstShot = _burstStarted || !FiresSprays ? 1f : _data.FirstShotRecoilMultiplier;
            _burstStarted = true;

            float gunVert  = _data.RecoilScale.y * (1f + BlendedJitter(_data.RecoilJitter.y) * jitterHeat) * kickHeat * firstShot;
            float vertKick = gunVert * vertMult;
            _accVert += vertKick;

            float horizCap = _data.MaxAccumulatedHorizontalRecoil;
            float gunHoriz = HorizontalKick(kickHeat, jitterHeat) * firstShot;
            if (_data.HorizontalDriftMode == HorizontalDriftMode.Alternating &&
                Mathf.Abs(_accHoriz + gunHoriz * horizMult) > horizCap)
            {
                _driftSign = -_driftSign;
                gunHoriz   = HorizontalKick(kickHeat, jitterHeat) * firstShot;
            }
            float horizKick = gunHoriz * horizMult;
            _accHoriz += horizKick;

            // The spring is sized from the shot's average push (no jitter, no first-shot boost),
            // so its balance point stays at the cap however hot the gun gets or how ADS scales it.
            // Sideways, only the lean pushes the drift; a gun with little lean is sized from its
            // jitter instead, which keeps its random wander bounded.
            float meanVert  = _data.RecoilScale.y * kickHeat * vertMult;
            float meanHoriz = _data.RecoilScale.x * kickHeat * horizMult
                            * Mathf.Max(Mathf.Abs(_data.RecoilHorizontalBias), MeanAbsJitter(_data.RecoilJitter.x * jitterHeat));
            _pendingSettle = new Vector2(SpringPull(_accHoriz, horizCap, meanHoriz),
                                         SpringPull(_accVert, _data.MaxAccumulatedRecoil, meanVert));

            return new RecoilShot
            {
                VertKick         = vertKick,
                HorizKick        = horizKick,
                GunVert          = gunVert,
                GunHoriz         = gunHoriz,
                RecoveryFraction = Mathf.Lerp(_data.RecoilRecoveryFraction, _data.AdsRecoilRecoveryFraction, adsT),
            };
        }

        // Called every frame. Returns the recoil the camera should give back this frame
        // (x = yaw toward centre, y = pitch back down; zero when there is none).
        // settleFraction is the caller-computed dt/cooldownRemaining ratio, so the spring's
        // pull eases in over exactly one fire interval.
        public Vector2 Tick(float dt, bool isFiring, float settleFraction)
        {
            // Gun just went idle: the next burst starts fresh. Heat cools gradually (below)
            // so quick follow-up bursts stay hot.
            if (!isFiring && _wasFiring) ResetBurst();
            _wasFiring = isFiring;

            if (!isFiring)
            {
                if (_heat > 0f) _heat = Mathf.Max(_heat - _data.RecoilHeatCooldown * dt, 0f);
                return Vector2.zero;
            }

            Vector2 settle = _pendingSettle * settleFraction;
            _pendingSettle -= settle;
            _accHoriz      -= settle.x;
            _accVert       -= settle.y;
            return settle;
        }

        // The first-shot boost marks the opening of a spray. A semi-auto or charged shot almost
        // always starts a fresh burst, so boosting it would just raise every shot's kick.
        private bool FiresSprays => _data.FireMode is FireMode.Auto or FireMode.Burst;

        private void ResetBurst()
        {
            _accVert       = 0f;
            _accHoriz      = 0f;
            _driftSign     = 1f;
            _burstStarted  = false;
            _pendingSettle = Vector2.zero;
        }

        // How much of an offset to pull back before the next shot. Past the knee
        // (cap × RecoilSoftCapStart) the spring returns a share r of the overshoot; with an
        // average kick k, r = k / (cap − knee + k) makes kick and pull cancel exactly when a
        // shot fires from the cap, so held fire flattens out there instead of climbing forever.
        // A shot's jitter is only partly undone, so the aim keeps moving around the cap.
        // RecoilSoftCapStart = 1 gives r = 1: a hard cap.
        private float SpringPull(float offset, float cap, float meanKick)
        {
            float knee = cap * _data.RecoilSoftCapStart;
            float past = Mathf.Abs(offset) - knee;
            if (past <= 0f || meanKick <= 0f) return 0f;

            float share = meanKick / (cap - knee + meanKick);
            return Mathf.Sign(offset) * past * share;
        }

        private float HorizontalKick(float kickHeat, float jitterHeat)
        {
            float jitter = BlendedJitter(_data.RecoilJitter.x) * jitterHeat;
            return _data.RecoilScale.x * (_data.RecoilHorizontalBias * _driftSign + jitter) * kickHeat;
        }

        // Averaging two uniform samples gives a triangular, center-weighted spread
        // over the same [-magnitude, magnitude] range instead of a flat distribution.
        private static float BlendedJitter(float magnitude)
        {
            float a = Random.Range(-magnitude, magnitude);
            float b = Random.Range(-magnitude, magnitude);
            return (a + b) * 0.5f;
        }

        // Average size of a BlendedJitter sample: a triangular spread over [-m, m] averages m/3
        // away from zero.
        private static float MeanAbsJitter(float magnitude) => magnitude / 3f;
    }
}
