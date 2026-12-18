using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using CGD.Combat;
using CGD.Input;
using CGD.Meters;
using CGD.Player;
using CGD.Settings;
using CGD.Stats;
using CGD.Stealth;

namespace CGD.Abilities
{
    // The player's ability slots: reads their input and hands each press to the AbilityCaster,
    // which owns charges, recharge, costs, cast times and Surge (see there). Only one ability
    // casts at a time, a tome's included; a cast is cancelled when the player can't act.
    // Cooldowns belong to the ability, not the slot: the same ability in two slots shares one.
    // With input buffering on, a press that can't go off yet (another ability on the same
    // frame or casting, a dodge, a stun) waits briefly, so 1→2 in quick succession both fire.
    // Aims with PlayerMovement's camera, and only acts while movement can (CanAct).
    [RequireComponent(typeof(PlayerInputHandler))]
    [RequireComponent(typeof(PlayerMovement))]
    public class PlayerAbilities : MonoBehaviour
    {
        public const int SlotCount = 4;

        [Tooltip("What is slotted at the start. Slots can change while playing (Assign, Clear), so this is only the first loadout")]
        [FormerlySerializedAs("_slots")]
        [SerializeField] private Ability[] _startingSlots = new Ability[SlotCount];
        [SerializeField] private PlayerHealth _health;

        // Raised when an ability fires, e.g. so a melee combo can be held open across it.
        public event System.Action<Ability> AbilityUsed;
        // Raised when an ability is activated: its cast begins, or it fires if instant.
        // The hands are busy from here, so a reload in progress is cut off.
        public event System.Action<Ability> AbilityStarted;

        // What is slotted: read it by index (AbilityHUD), change it with Assign and Clear, and listen
        // to its Changed for a slot's contents changing. Each ability's charges live in the caster,
        // so they stay with the ability when it moves.
        public AbilitySlots Slots => _slots;
        // The first loadout: what the player has whatever gear it wears.
        public IReadOnlyList<Ability> StartingSlots => _startingSlots;
        // Casts and cooldowns: the artifacts held in the offhand cast through the same one.
        public AbilityCaster Caster => _caster;
        // The slot whose press started the running cast; -1 when it is another source's (a tome) or none.
        public int  CastingSlot => _caster != null && _caster.IsCasting && ReferenceEquals(_caster.CastSource, this) ? _castingSlot : -1;
        public bool IsCasting   => _caster.IsCasting;
        // A Jam status effect is on: no ability can be started, and one being cast fizzles.
        public bool IsJammed    => _status != null && _status.Any<JamEffect>();

        private PlayerInputHandler _input;
        private PlayerMovement _movement;
        private CombatActions _actions;
        private PlayerActionChannel _channel;
        private StatusEffectController _status;
        private AbilitySlots _slots;
        private AbilityCaster _caster;
        private InputBuffer[] _buffers;

        private int _castingSlot = -1;

        // Maps slot index to the matching GameAction; one per slot.
        private static readonly GameAction[] SlotActions =
        {
            GameAction.Ability1,
            GameAction.Ability2,
            GameAction.Ability3,
            GameAction.Ability4,
        };

        // The input that casts a slot.
        public static GameAction ActionFor(int slot) => SlotActions[slot];

        private void Awake()
        {
            _input     = GetComponent<PlayerInputHandler>();
            _movement  = GetComponent<PlayerMovement>();
            TryGetComponent(out _actions);
            _channel   = PlayerActionChannel.On(gameObject);
            _status    = GetComponentInParent<StatusEffectController>();
            _buffers   = new InputBuffer[SlotCount];
            for (int i = 0; i < _buffers.Length; i++) _buffers[i] = new InputBuffer();
            _slots     = new AbilitySlots(SlotCount, _startingSlots);
            _slots.Changed += OnSlotChanged;

            var context = new AbilityContext
            {
                CasterTransform  = transform,
                CasterRigidbody  = GetComponent<Rigidbody>(),
                CasterCollider   = GetComponent<Collider>(),
                AimTransform     = _movement.CameraTransform,
                Health           = _health,
                Source           = DamageSource.Of(gameObject),
                Movement         = _movement,
                Dodge            = Optional<PlayerDodge>(),
                Timeline         = Optional<TimelineAbilityRunner>(),
                Stats            = GetComponentInParent<CharacterStats>(),
                Reflector        = Optional<Reflector>(),
                Stealth          = Optional<Stealthable>(),
            };
            context.Teleporter = new PlayerTeleporter(_movement, context.CasterCollider);

            TryGetComponent(out MeterSet meters);
            _caster = new AbilityCaster(context, meters, CanCast);
            _caster.Started += OnStarted;
            _caster.Used    += OnUsed;
            // Their gauges fill from the first combat action, even for an ability not yet shown.
            foreach (Ability ability in _slots) _caster.StateOf(ability);

            if (_health != null) _health.OnRevived += OnRevived;
        }

        // A component abilities may act through; null when the player doesn't have it.
        private T Optional<T>() where T : Component => TryGetComponent(out T component) ? component : null;

        private void OnDestroy()
        {
            if (_health != null) _health.OnRevived -= OnRevived;
        }

        private void OnEnable()
        {
            if (_actions != null) _actions.Performed += OnCombatAction;
        }

        private void OnDisable()
        {
            if (_actions != null) _actions.Performed -= OnCombatAction;
            _caster?.Cancel();
            foreach (InputBuffer buffer in _buffers) buffer.Clear();
        }

        private void Update()
        {
            _caster.Context.MoveInput = _input.MoveInput;

            // A cast that was running when the frame began holds the slots for the rest of it,
            // even if it goes off or is cancelled in this tick.
            bool wasCasting = _caster.IsCasting;
            _caster.Tick(Time.deltaTime, Time.time);
            BufferPresses();
            if (wasCasting) return;

            for (int i = 0; i < SlotCount; i++)
            {
                if (!Pressed(i) || !_caster.TryBegin(_slots[i], this)) continue;

                _buffers[i].Clear();
                _castingSlot = i;
                return;
            }
        }

        // Charges available in a slot (0 for an empty slot).
        public int GetCharges(int slot) => _caster.StateOf(_slots[slot])?.Charges ?? 0;

        // False while the slot's resource or Surge cost can't be paid.
        public bool CanAfford(int slot) => _caster.CanAfford(_slots[slot]);

        // The slot's Surge gauge (0..1); 0 for abilities without Surge.
        public float GetSurge(int slot) => _caster.StateOf(_slots[slot])?.Surge ?? 0f;

        // 1 when the slot can be used; otherwise how far the next charge has recharged.
        public float GetReadyRatio(int slot) => _caster.StateOf(_slots[slot])?.ReadyRatio ?? 0f;

        // 0..1 progress of the current cast (0 when not casting).
        public float CastProgress => _caster.CastProgress;

        private void BufferPresses()
        {
            if (!GameSettings.Current.InputBuffering) return;
            for (int i = 0; i < SlotCount; i++)
                if (_input.GetAction(ActionFor(i))) _buffers[i].Press(Time.time);
        }

        // A press this frame, or (with input buffering) one still waiting. It is only used up
        // when the ability actually goes off, so a press that fails a check can retry.
        private bool Pressed(int slot) =>
            _input.GetAction(ActionFor(slot)) || _buffers[slot].IsPending(Time.time);

        // A cast begun from the slot is dropped (it would otherwise go off from a slot that no
        // longer holds it), and a press waiting for the old ability is forgotten.
        private void OnSlotChanged(int slot)
        {
            if (CastingSlot == slot) _caster.Cancel(this);
            _buffers[slot].Clear();
            // Known to the caster from now on, so its Surge gauge fills even before anything asks about it.
            _caster.StateOf(_slots[slot]);
        }

        // Not stunned, mantling, rolling or jammed.
        private bool CanCast() => _movement.CanAct && !IsJammed;

        // Tells perks, melee combos and reloads about a cast, a held tome's included.
        private void OnStarted(Ability ability)
        {
            AbilityStarted?.Invoke(ability);
            _channel.ReportStarted(PlayerActionKind.Ability);
        }

        private void OnUsed(Ability ability)
        {
            AbilityUsed?.Invoke(ability);
            _channel.ReportCompleted(PlayerActionKind.Ability);
        }

        private void OnCombatAction() => _caster.OnCombatAction(Time.time);

        private void OnRevived() => _caster.Reset();
    }
}
