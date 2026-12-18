using System;
using UnityEngine;
using CGD.CameraEffects;
using CGD.Combat;
using CGD.Core;
using CGD.Feedback;
using CGD.Input;
using CGD.Items;
using CGD.Player;
using CGD.Settings;
using CGD.Stats;
using CGD.UI;

namespace CGD.Weapons
{
    /// <summary>
    /// Player weapon-firing controller. Delegates recoil to RecoilProcessor, spread to
    /// SpreadProcessor, visuals to WeaponVisuals; this class handles input, ammo and fire-dispatch.
    /// </summary>
    public partial class WeaponController : MonoBehaviour
    {
        [SerializeField] private PlayerInputHandler _input;
        [SerializeField] private PlayerCamera       _camera;
        [Tooltip("Optional — adds a visual view kick on each shot")]
        [SerializeField] private CameraEffectsController _cameraEffects;
        [SerializeField] private PlayerInventory    _inventory; // reserve ammo pool; auto-fetched from same object if unset
        [SerializeField] private CrosshairHUD       _crosshair;
        [SerializeField] private Transform          _muzzle;    // optional: origin for visual FX
        [SerializeField] private WeaponVisuals      _visuals;   // optional: weapon model kick

        [Header("Debug")]
        [SerializeField] private bool  _debugDrawBullets = true;
        [SerializeField] private float _debugLineDuration = 2f;
        [SerializeField] private Color _debugHitColor  = Color.red;
        [SerializeField] private Color _debugMissColor = Color.yellow;

        private readonly RecoilProcessor _recoil = new();
        // The recoil stat multiplier of the last shot, so the processor's settle-back reaches
        // the camera at the same scale its kicks did.
        private float _shotRecoilScale = 1f;
        private readonly SpreadProcessor _spread = new();
        private readonly WeaponTrigger   _trigger = new();
        private readonly PlayerInterrupts _interrupts = new();

        // Seconds a weapon swapped away from after its reload's commit point comes back without a draw.
        private const float QuickReturnWindow = 1f;
        // Run speed (m/s) at which MoveSpread is fully applied.
        private const float SpreadFullSpeed = 6f;

        private WeaponInstance _current;
        private CharacterStats _stats;
        private PlayerMovement _movement;
        private PlayerDodge    _dodge;
        private PlayerActionChannel _channel;
        private DamageSource   _ownerSource;
        // The owner plus the weapon in hand, so kills are credited to that weapon's perks.
        private DamageSource   _damageSource;
        private CooldownTimer  _fireCooldown;
        private float _drawTimer;
        private WeaponReloader _reloader;
        private Coroutine _reload;
        private bool  _holstered;
        private bool  _burstPending;

        private WaitForSeconds _burstWait;
        private float          _burstWaitInterval;

        /// <summary>Fired whenever magazine, reserve, or reload state changes. Args: magazine, reserve, isReloading.</summary>
        public event Action<int, int, bool> OnAmmoChanged;
        // Once per shot: every round of a burst, one per shotgun blast.
        public event Action Fired;
        // The trigger was pulled on an empty magazine.
        public event Action DryFired;
        // The weapon in hand changed (including to none); Data and Current are already the new one.
        public event Action Equipped;
        // A reload began; and its rounds went in (the commit point), whether or not it played out.
        public event Action ReloadStarted;
        public event Action Reloaded;

        public WeaponInstance Current => _current;
        public WeaponData     Data    => _current?.Data;
        public int  Magazine          => _current?.Magazine ?? 0;
        public int  Reserve           => _reloader.Reserve;
        public bool IsReloading       => _reloader.IsReloading;
        public bool IsHolstered       => _holstered;

        // Reloads take nothing from the reserve and never run out of it (the firing range's
        // Ammo switch); the magazine still empties, so reloading is practised as usual.
        public bool InfiniteReserve
        {
            get => _reloader.Infinite;
            set
            {
                _reloader.Infinite = value;
                NotifyAmmoChanged();
            }
        }
        /// <summary>0 at rest, 1 fully charged. Always 0 for non-Charge fire modes.</summary>
        public float ChargeRatio      => Data != null && Data.FireMode == FireMode.Charge && ChargeTime > 0f
                                          ? Mathf.Clamp01(_trigger.ChargeTimer / ChargeTime) : 0f;

        // A bow's draw orientation reshapes its draw time, damage and spread.
        private DrawStance Stance    => D.StanceFor(_current.Draw);
        private float      ChargeTime => D.ChargeTime * Stance.ChargeTimeMultiplier;

        private WeaponData D        => _current.Data;
        private Vector3    SoundPos => _muzzle != null ? _muzzle.position : transform.position;

        private void Awake()
        {
            _movement     = GetComponent<PlayerMovement>();
            TryGetComponent(out _dodge);
            _channel = PlayerActionChannel.On(gameObject);
            _ownerSource  = DamageSource.Of(gameObject);
            _damageSource = _ownerSource;
            if (_inventory == null) _inventory = GetComponentInParent<PlayerInventory>();
            _stats = GetComponentInParent<CharacterStats>();

            _reloader = new WeaponReloader(_inventory, _stats, _muzzle != null ? _muzzle : transform, NotifyAmmoChanged);
            _reloader.Started   += () =>
            {
                ReloadStarted?.Invoke();
                _channel.ReportStarted(PlayerActionKind.Reload);
            };
            _reloader.Committed += () =>
            {
                Reloaded?.Invoke();
                _channel.ReportCompleted(PlayerActionKind.Reload);
            };

            // Keep HUD reserve count in sync with shared pool.
            if (_inventory != null) _inventory.Inventory.Changed += NotifyAmmoChanged;
            _channel.Started += OnActionStarted;
        }

        private void OnDestroy()
        {
            if (_inventory != null) _inventory.Inventory.Changed -= NotifyAmmoChanged;
            _channel.Started -= OnActionStarted;
        }

        private void OnDisable()
        {
            if (_crosshair != null) _crosshair.SetDynamicSpread(0f);
        }

        // Put away while something else is in hand (a readied grenade): no firing or
        // reloading and the weapon model is hidden. Taking it out again draws it.
        public void SetHolstered(bool holstered)
        {
            if (_holstered == holstered) return;
            _holstered = holstered;
            if (_visuals != null) _visuals.gameObject.SetActive(!holstered);

            if (holstered)
            {
                StopAllCoroutines();
                _reloader.Clear();
                _burstPending = false;
                if (_crosshair != null) _crosshair.SetDynamicSpread(0f);
            }
            else Equip(_current);
        }

        private void Update()
        {
            _interrupts.Tick(_dodge, _movement);
            if (_current == null || _holstered) return;

            // Sway ticks through draw/reload so the weapon never freezes mid-animation.
            PushSwayInputs();

            if (GameSettings.Current.InputBuffering && _input.WasPressed(GameAction.Attack))
                _trigger.BufferPress(Time.time);

            if (_drawTimer > 0f)
            {
                // Swap-dodge cancel: a dodge started during the draw covers the rest of it, so
                // the weapon is ready as the dodge ends. Swapping mid-dodge draws in full —
                // swap first, then roll.
                if (_interrupts.DodgeStarted) _drawTimer = 0f;
                else
                {
                    _drawTimer -= Time.deltaTime;
                    return;
                }
            }

            // Anything that interrupts the player stops the reload — a sprint, a dodge, or losing
            // control (stun, mantle, a committed roll): lost before its commit point, done early
            // after it, since once the rounds are in the reload is technically finished.
            if (_reloader.IsReloading)
            {
                if (!_interrupts.SprintStarted && !_interrupts.DodgeStarted && !_interrupts.ControlLost) return;
                InterruptReload();
            }

            float dt = Time.deltaTime;
            bool  cooldownReady   = _fireCooldown.IsReady;
            float cooldownRem     = _fireCooldown.Remaining;
            float settleFraction  = cooldownRem > dt ? dt / cooldownRem : 1f;

            _spread.Tick(dt, cooldownReady, settleFraction);
            Vector2 recoilSettle = _recoil.Tick(dt, !cooldownReady, settleFraction);
            if (recoilSettle != Vector2.zero)
                _camera.SettleRecoil(recoilSettle.y * _shotRecoilScale, recoilSettle.x * _shotRecoilScale);
            _fireCooldown.Tick(dt);

            if (_movement == null || _movement.CanAct)
            {
                HandleStanceInput();
                HandleFireInput();
                HandleReloadInput();
            }

            UpdateCrosshair();
        }

        private void PushSwayInputs()
        {
            if (_visuals == null || _input == null) return;

            Vector3 vel = _movement != null ? _movement.Velocity : Vector3.zero;
            float horizSpeed = new Vector2(vel.x, vel.z).magnitude;
            bool  grounded   = _movement == null || _movement.IsGrounded;
            _visuals.SetSwayInputs(_camera != null ? _camera.LookRate : Vector2.zero, horizSpeed, grounded,
                                   _camera != null ? _camera.AdsT : 0f,
                                   Wielder(ItemStat.Sway, _current.SwayScale));
        }

        /// <summary>Swap the active weapon at runtime (null = unarmed).</summary>
        public void Equip(WeaponInstance weapon)
        {
            // Reload swap-cancel: leaving a weapon once its rounds are in lets it come
            // straight back, so swap away and back beats waiting out the reload's tail.
            if (_current != null && _reloader.IsReloading && _reloader.IsCommitted)
                _current.QuickDrawUntil = Time.time + QuickReturnWindow;

            StopAllCoroutines();
            _reload          = null;
            _reloader.Clear();
            _reloader.SetWeapon(weapon);
            _burstPending    = false;
            _current         = weapon;
            _damageSource    = _ownerSource.WithWeapon(weapon);
            _drawTimer       = weapon != null && Time.time > weapon.QuickDrawUntil ? PlayerStatRules.SwapDuration(_stats, weapon.DrawTime) : 0f;
            if (weapon != null) weapon.QuickDrawUntil = float.NegativeInfinity;
            _trigger.Reset();

            _recoil.Configure(weapon?.Data);
            _spread.Configure(weapon?.Data);

            if (_visuals != null)   _visuals.Configure(weapon?.Data);
            if (_crosshair != null) _crosshair.SetDynamicSpread(0f);
            if (_camera != null) _camera.AdsAllowed = weapon != null;
            if (_camera != null && weapon != null)
                _camera.SetAdsProfile(weapon.Data.AdsFovDeg, weapon.Data.AdsSpeed);
            NotifyAmmoChanged();
            Equipped?.Invoke();
        }


        // Switching draw orientation drops the current draw, as re-gripping a bow would.
        private void HandleStanceInput()
        {
            if (!D.HasDrawStances || !_input.GetAction(GameAction.WeaponMode)) return;

            _current.Draw = _current.Draw == DrawOrientation.Vertical ? DrawOrientation.Horizontal : DrawOrientation.Vertical;
            _trigger.DropCharge();
            FeedbackBus.Notify(_current.Draw == DrawOrientation.Horizontal
                ? "Horizontal draw: faster, wider"
                : "Vertical draw: slower, precise");
        }

        private void UpdateCrosshair()
        {
            if (_crosshair == null) return;
            _crosshair.SetDynamicSpread(SpreadDeg(_camera.AdsT));
        }

        private void NotifyAmmoChanged()
        {
            OnAmmoChanged?.Invoke(Magazine, Reserve, _reloader.IsReloading);
        }
    }
}
