using UnityEngine;
using CGD.Combat;
using CGD.Core;
using CGD.Difficulty;
using CGD.Items;
using CGD.Quests;
using CGD.Stats;
using CGD.UI;

namespace CGD.Enemies
{
    public class EnemyHealth : HealthManager, IPoolable
    {
        [SerializeField] private EnemyData      _data;
        [Tooltip("Shown instead of the data's name: tells apart two of a kind in one scene (Bio Agent 2)")]
        [SerializeField] private string         _displayName;
        [SerializeField] private EnemyHealthBar _healthBar;
        [SerializeField] private Vector3        _popupOffset = new Vector3(0f, 0.3f, 0f);

        private const float RecentDamageHalfLife = 1.5f;   // seconds for the recent-damage share to halve

        private bool  _hasStats;
        private StatusEffectController _status;
        private GameplayTags _tags;
        private float _recentDamage;
        private float _recentDamageAt;

        // Health and shield gained but not shown yet, and when they next are (-1: nothing pending).
        private float _pendingHeal;
        private float _pendingShield;
        private float _pendingPlating;
        private float _showGainsAt = -1f;

        // How hard it is being hit right now: health and shield lost lately, as a share of both
        // maxima together, fading by half every RecentDamageHalfLife seconds.
        public float RecentDamageShare =>
            _recentDamage * Mathf.Pow(0.5f, (Time.time - _recentDamageAt) / RecentDamageHalfLife);

        public EnemyData Data => _data;

        // For agents spawned at runtime, so two of a kind can be told apart.
        public void SetDisplayName(string displayName) => _displayName = displayName;

        public override string DisplayName =>
            !string.IsNullOrEmpty(_displayName) ? _displayName :
            string.IsNullOrEmpty(_data.DisplayName) ? base.DisplayName : _data.DisplayName;

        public override Team  Team      => _data.Team;
        public override float MaxHealth => WithModifiers(ItemStat.Health, _data.MaxHealth) * GameDifficulty.EnemyHealth;
        public override float Armor     => WithModifiers(ItemStat.Armor, _data.Armor);
        public override float MaxShield => WithModifiers(ItemStat.Shield, _data.MaxShield) * GameDifficulty.EnemyHealth;
        public override float MaxPlating   => WithModifiers(ItemStat.Plating, _data.MaxPlating) * GameDifficulty.EnemyHealth;
        public override float PlatingArmor => _data.PlatingArmor;
        protected override float ShieldRegenDelay => _data.ShieldRegenDelay;
        protected override float ShieldRegenRate  => _data.ShieldRegenRate;

        protected override Vector3 DefaultHitPoint => transform.position + Vector3.up * 1.5f;

        protected override void Awake()
        {
            base.Awake();
            OnDeath += ReportKill;
            OnChanged += RefreshHealthBar;
            _hasStats = TryGetComponent<CharacterStats>(out _);
            TryGetComponent(out _status);
            TryGetComponent(out _tags);
            ApplyStatusTraits();
        }

        // The immunities and gameplay tags its data gives it.
        private void ApplyStatusTraits()
        {
            if (_status != null) _status.SetExtraImmunities(_data.StatusImmunities);
            if (_tags != null)   _tags.SetFromData(_data.Tags);
        }

        // Lifesteal (from buffs on this enemy, e.g. Bio's Surge): a share of the damage it deals
        // comes back as health, as PlayerHealth does for the player. Only enemies with a
        // CharacterStats can have any, so only they listen.
        private void OnEnable()
        {
            if (_hasStats) CombatEvents.DamageDealt += OnDamageDealt;
        }

        private void OnDisable()
        {
            if (_hasStats) CombatEvents.DamageDealt -= OnDamageDealt;
        }

        private void OnDamageDealt(DamageReport report)
        {
            if (report.Source.Owner != gameObject || report.Amount <= 0f || report.Target == this || IsDead) return;

            float share = WithModifiers(ItemStat.Lifesteal, 0f);
            if (share > 0f) Heal(report.Amount * share);
        }

        private void RefreshHealthBar()
        {
            if (_healthBar != null) _healthBar.Refresh(HealthReading.Of(this));
        }

        // Kill objectives count enemies by their EnemyData.
        private void ReportKill() => QuestEvents.Report(ObjectiveKind.Kill, _data);

        protected override void OnDamageTaken(float amount, Vector3 point, bool isCritical)
        {
            _recentDamage   = RecentDamageShare + amount / Mathf.Max(1f, MaxHealth + MaxShield + MaxPlating);
            _recentDamageAt = Time.time;
            DamageNumbers.Spawn(amount, point + _popupOffset, isCritical, DealerColor(LastHitSource));
            if (_healthBar != null) _healthBar.ShowDamage(HealthReading.Of(this));
        }

        protected override void OnRestored(float health, float shield, float plating)
        {
            if (_showGainsAt < 0f) _showGainsAt = Time.time + DamageNumberStyle.GainTallySeconds;
            _pendingHeal    += health;
            _pendingShield  += shield;
            _pendingPlating += plating;
        }

        protected override void Update()
        {
            base.Update();
            if (_showGainsAt >= 0f && Time.time >= _showGainsAt) ShowGains();
        }

        // Green for health, blue for shield. Less than a whole point waits for the next tally,
        // so a slow trickle still shows up eventually instead of as a string of "+1"s or nothing.
        private void ShowGains()
        {
            Vector3 point = DefaultHitPoint + _popupOffset;
            _pendingHeal    = ShowGain(_pendingHeal, point, DamageNumberStyle.HealColor);
            _pendingShield  = ShowGain(_pendingShield, point, DamageNumberStyle.ShieldColor);
            _pendingPlating = ShowGain(_pendingPlating, point, DamageNumberStyle.PlatingColor);
            _showGainsAt    = _pendingHeal > 0f || _pendingShield > 0f || _pendingPlating > 0f
                ? Time.time + DamageNumberStyle.GainTallySeconds
                : -1f;
        }

        private static float ShowGain(float pending, Vector3 point, Color color)
        {
            int whole = Mathf.FloorToInt(pending);
            if (whole < 1) return pending;

            DamageNumbers.SpawnGain(whole, point, color);
            return pending - whole;
        }

        // Damage numbers take the colour of the enemy that dealt the hit, if its data gives one.
        private static Color DealerColor(DamageSource source) =>
            source.Owner != null && source.Owner.TryGetComponent(out EnemyHealth dealer) ? dealer.Data.DamageNumberColor : Color.clear;

        // Swaps the stats this enemy runs on (its rolled affixes) and fills it up to the new maxima.
        public void UseData(EnemyData data)
        {
            _data = data;
            ApplyStatusTraits();
            RefillToMax();
        }

        // A pooled enemy comes back at full health; OnRevived lets its other systems reset.
        public void OnSpawned()
        {
            _recentDamage  = 0f;
            _pendingHeal   = 0f;
            _pendingShield = 0f;
            _pendingPlating = 0f;
            _showGainsAt   = -1f;
            if (IsDead) Revive();
        }
    }
}
