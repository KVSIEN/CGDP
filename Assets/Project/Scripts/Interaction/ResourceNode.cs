using UnityEngine;
using CGD.Core;
using CGD.Feedback;
using CGD.Items;
using CGD.Player;
using CGD.Quests;

namespace CGD.Interaction
{
    // A spot to gather crafting material from by holding Interact (or mashing it), a few times
    // before it's spent. It gives its Resource, or one of its Options picked once per node: on a
    // faction's ground by that faction's materials (LeanResources, ResourceLean), so a TECH room's
    // node is most often metal. With neither set it can be found and harvested but yields nothing.
    // Which option it gives and how much each harvest gives roll from the node's seed when it was
    // given one.
    [RequireComponent(typeof(Collider))]
    public class ResourceNode : MonoBehaviour, IInteractable, ISeedable
    {
        [Tooltip("What harvesting gives. Leave empty until the node's resource is decided")]
        [SerializeField] private ItemDefinition _resource;
        [Tooltip("Optional: resources it gives one of instead of Resource, picked per node, alike unless the ground it stands on leans by material. Empty = always Resource")]
        [SerializeField] private ResourceDefinition[] _options = System.Array.Empty<ResourceDefinition>();
        [SerializeField] private IntRange _amount = new(2, 4);
        [SerializeField, Min(1)] private int _harvests = 3;
        [SerializeField, Min(0f)] private float _holdDuration = 1.5f;
        [Tooltip("Tap Interact repeatedly instead of holding it (hacking at the node). Overrides Hold Duration")]
        [SerializeField] private bool _mash;
        [Tooltip("Mash only: taps per harvest")]
        [SerializeField, Min(1)] private int _tapsRequired = 6;
        [Tooltip("Mash only: share of the bar lost per second once the player stops tapping (0 = never)")]
        [SerializeField, Min(0f)] private float _tapDecayPerSecond = 0.3f;
        [Tooltip("Optional — hidden once the node is spent")]
        [SerializeField] private GameObject _visual;

        [Header("Room tier")]
        [Tooltip("Rarer resources given instead in tier 2 and tier 3 rooms (element 0 = tier 2). Empty = always the Resource")]
        [SerializeField] private ItemDefinition[] _higherTierResources = System.Array.Empty<ItemDefinition>();
        [Tooltip("Extra amount per harvest for each room tier above 1")]
        [SerializeField, Min(0)] private int _bonusPerTier = 1;

        private int _left;
        private int _tier = 1;
        private RandomStream _random;
        private Seed? _seed;
        private ResourceLean _lean;
        private ItemDefinition _picked;

        // The room this node stands in sets its tier when the level is built.
        public void SetTier(int tier) => _tier = Mathf.Clamp(tier, 1, 3);

        // The faction whose ground it stands on: which of its Options it gives. Null = alike.
        public void LeanResources(ResourceLean lean)
        {
            _lean   = lean;
            _picked = null;
        }

        // Rarest resource set up to this tier.
        private ItemDefinition Resource
        {
            get
            {
                for (int t = Mathf.Min(_tier - 2, _higherTierResources.Length - 1); t >= 0; t--)
                    if (_higherTierResources[t] != null) return _higherTierResources[t];
                return _options.Length == 0 ? _resource : _picked ??= PickOption();
            }
        }

        private ItemDefinition PickOption()
        {
            var weights = new float[_options.Length];
            float total = 0f;
            for (int i = 0; i < _options.Length; i++) weights[i] = _options[i] != null ? 1f : 0f;
            _lean?.Apply(_options, weights);
            foreach (float weight in weights) total += weight;
            if (total <= 0f) return _resource;

            float pick = (_seed?.Derive("resource") ?? Seed.Random()).Stream().Value * total;
            int last = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0f) continue;
                last  = i;
                pick -= weights[i];
                if (pick < 0f) return _options[i];
            }
            return _options[last];
        }

        public float HoldDuration => _holdDuration;

        public InteractionStyle Style =>
            _mash ? InteractionStyle.Mash : _holdDuration > 0f ? InteractionStyle.Hold : InteractionStyle.Press;
        public int   TapsRequired      => _tapsRequired;
        public float TapDecayPerSecond => _tapDecayPerSecond;

        private void Awake()
        {
            _left   = _harvests;
            _random = Seed.Random().Stream();
        }

        public void ApplySeed(Seed seed)
        {
            _seed   = seed;
            _random = seed.Derive("harvests").Stream();
            _picked = null;
        }

        public string GetInteractLabel(GameObject interactor) =>
            Resource != null ? $"Harvest  {Resource.DisplayName}" : "Harvest  Resource Node";

        public bool CanInteract(GameObject interactor) => _left > 0 && interactor.TryGetComponent(out PlayerInventory _);

        public void Interact(GameObject interactor)
        {
            if (_left <= 0 || !interactor.TryGetComponent(out PlayerInventory inventory)) return;

            _left--;
            if (_left == 0 && _visual != null) _visual.SetActive(false);

            ItemDefinition resource = Resource;
            if (resource == null)
            {
                FeedbackBus.Notify("Nothing to gather here yet", NotificationStyle.Info);
                return;
            }

            int rolled = Mathf.Max(1, _amount.Evaluate(_random)) + _bonusPerTier * (_tier - 1);
            int amount = rolled - inventory.Inventory.Add(resource, rolled);
            if (amount <= 0) return;
            QuestEvents.Report(ObjectiveKind.Collect, resource, amount);
            FeedbackBus.Notify($"+{amount} {resource.DisplayName}", NotificationStyle.Reward);
        }
    }
}
