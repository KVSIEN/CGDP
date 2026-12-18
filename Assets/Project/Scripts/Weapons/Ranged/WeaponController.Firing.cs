using System.Collections;
using UnityEngine;
using CGD.Audio;
using CGD.Combat;
using CGD.Core;
using CGD.Feedback;
using CGD.Input;
using CGD.Items;
using CGD.Player;
using CGD.Stats;

namespace CGD.Weapons
{
    // Firing: the trigger, bursts, recoil, and the shot a round becomes.
    public partial class WeaponController
    {
        private void HandleFireInput()
        {
            if (!_fireCooldown.IsReady) return;

            TriggerAction action = _trigger.Read(D.FireMode, D.MinChargeToFire, _current.Magazine, CanReload, _burstPending,
                _input.GetAction(GameAction.Attack), _input.WasPressed(GameAction.Attack),
                Time.time, Time.deltaTime, ChargeTime, out float charge);
            switch (action)
            {
                case TriggerAction.Fire:      TryFire(charge); break;
                case TriggerAction.FireBurst: StartCoroutine(FireBurst()); break;
                case TriggerAction.Reload:    StartReload(); break;
                case TriggerAction.DryFire:   D.EmptySound.TryPlay(SoundPos); DryFired?.Invoke(); break;
            }
        }

        private void TryFire(float charge = 1f)
        {
            if (_current.Magazine <= 0) return;

            _current.Magazine--;
            _fireCooldown.Start(60f / RoundsPerMinute);
            NotifyAmmoChanged();
            // Can't run and shoot: the shot drops the sprint until Sprint is pressed again.
            if (_movement != null) _movement.InterruptSprint();

            ApplyRecoil();
            // Multishot: extra shots for the same round, each with its own spread and crit roll.
            int shots = 1 + RollExtra(Wielder(ItemStat.Multishot, _current.Multishot));
            for (int i = 0; i < shots; i++) CastBullet(charge);
            _spread.AddBloom();

            D.FireSound.TryPlay(SoundPos);
            Noise.Emit(transform.position, D.NoiseRadius, _damageSource);
            Fired?.Invoke();
            _channel.ReportStarted(PlayerActionKind.Fire);
        }

        private IEnumerator FireBurst()
        {
            _burstPending = true;
            float interval = D.BurstInterval;
            if (_burstWait == null || !Mathf.Approximately(_burstWaitInterval, interval))
            {
                _burstWait = new WaitForSeconds(interval);
                _burstWaitInterval = interval;
            }
            for (int i = 0; i < D.BurstCount; i++)
            {
                if (_current.Magazine <= 0) break;
                TryFire();
                if (i < D.BurstCount - 1)
                    yield return _burstWait;
            }
            _burstPending = false;
        }

        private void ApplyRecoil()
        {
            float adsT = _camera.AdsT;
            RecoilShot shot = _recoil.Fire(adsT);
            float scale = CombatStatRules.RecoilScale(_stats, _current.RecoilScale);
            _shotRecoilScale = scale;
            shot.VertKick  *= scale;
            shot.HorizKick *= scale;
            shot.GunVert   *= scale;
            shot.GunHoriz  *= scale;
            _camera.AddRecoil(shot.VertKick, shot.HorizKick, D.RecoilRecoverySpeed,
                              shot.RecoveryFraction, D.RecoilRecoveryDelay);
            if (_visuals != null) _visuals.AddKick(shot.GunVert, shot.GunHoriz, adsT, ShotInterval);
            if (_cameraEffects != null) _cameraEffects.AddRecoil(shot.VertKick, shot.HorizKick, shot.HorizKick * D.KickWeights.ViewRoll);
        }

        // Soonest the next round can fire: burst shots follow BurstInterval rather than RPM.
        private float ShotInterval => D.FireMode == FireMode.Burst
            ? Mathf.Min(60f / RoundsPerMinute, D.BurstInterval)
            : 60f / RoundsPerMinute;

        private void CastBullet(float charge)
        {
            if (D.FireBehavior == null) return;

            float   adsT      = _camera.AdsT;
            DrawStance stance = Stance;
            float   spreadDeg = SpreadDeg(adsT) * stance.SpreadMultiplier;
            HitStats hit      = ResolveHit();
            bool    crit      = UnityEngine.Random.value < hit.CritChance;
            Vector3 aim       = _camera.AimDirection;
            Vector3 volleyAxis = _current.Draw == DrawOrientation.Horizontal ? _camera.transform.right : _camera.transform.up;

            // From the eye to the crosshair's point: no muzzle parallax, and in third person
            // the shot is stopped by whatever stands between the character and the target.
            D.FireBehavior.Execute(new FireContext
            {
                Origin            = _camera.AimOrigin,
                AimDirection      = aim,
                SpreadDeg         = spreadDeg,
                Direction         = ShotSpread.Direction(aim, spreadDeg),
                Muzzle            = _muzzle,
                Data              = D,
                Damage            = hit.Damage * D.GetChargeDamageScale(charge) * stance.DamageMultiplier,
                Source            = _damageSource,
                ArmorPenetration  = hit.ArmorPenetration,
                CriticalMultiplier = hit.CriticalMultiplier,
                Bonuses           = new HitBonuses(crit, hit.StatusChance, hit.StatusDamage),
                RangeScale        = CombatStatRules.RangeScale(_stats, _current.RangeScale),
                ProjectileSpeedScale = CombatStatRules.ProjectileSpeedScale(_stats, _current.ProjectileSpeedScale),
                Charge            = charge,
                PierceDamageKept  = _current.PierceDamageKept,
                VolleyAxis        = volleyAxis,
                DebugDraw         = _debugDrawBullets,
                DebugHitColor     = _debugHitColor,
                DebugMissColor    = _debugMissColor,
                DebugLineDuration = _debugLineDuration,
            });
        }

        // What a shot carries: the weapon's values (base → its attachments) with the wielder's
        // buffs and debuffs on top.
        private HitStats ResolveHit() => CombatStatRules.Hit(_stats, new HitStats(
            _current.Damage, _current.ArmorPenetration, _current.CriticalMultiplier,
            _current.CritChance, _current.StatusChance, _current.StatusDamage));

        private float RoundsPerMinute => CombatStatRules.FireRate(_stats, _current.RoundsPerMinute);

        // A weapon value with the wielder's buffs and debuffs (e.g. a perk's faster reloads) applied.
        private float Wielder(ItemStat stat, float value) => _stats.Resolve(stat, value);

        // The cone shots land in, with spread perks and buffs applied.
        private float SpreadDeg(float adsT) =>
            _spread.EffectiveConeDeg(adsT, _recoil.Heat) * MovementSpreadScale()
            * CombatStatRules.SpreadScale(_stats, _current.SpreadScale);

        // Running and airborne open the cone, by the weapon's MoveSpread and AirSpread.
        private float MovementSpreadScale()
        {
            if (_movement == null) return 1f;
            Vector3 vel   = _movement.Velocity;
            float   speed = new Vector2(vel.x, vel.z).magnitude;
            float   scale = 1f + D.MoveSpread * Mathf.Clamp01(speed / SpreadFullSpeed);
            return _movement.IsGrounded ? scale : scale + D.AirSpread;
        }

        // Whole extras always happen; the fraction is a chance of one more.
        private static int RollExtra(float extra)
        {
            if (extra <= 0f) return 0;
            int whole = Mathf.FloorToInt(extra);
            return whole + (UnityEngine.Random.value < extra - whole ? 1 : 0);
        }
    }
}
