using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Map
{
    // A map graph kept as an asset, holding two copies:
    //   Generated — exactly what the generator produced (plus locked nodes). Never edited.
    //   Graph     — the working copy: the generated graph plus hand edits.
    // Keeping both means edits can be reverted and shown as edits, and regenerating
    // never has to guess which parts were authored.
    //
    // Locked nodes survive regeneration: each becomes a pin, so the new map keeps a
    // node of that type at a similar depth with the same intensity, category and pinned place.
    //
    // Each generation layer (MapGenerator.Layers) has a reroll counter on top of the
    // seed, so one layer can be regenerated while the others stay exactly as they were.
    //
    // The style may offer several layouts; the one this graph was built on is kept so
    // the graph is validated against the rules it was generated with. The run modifiers
    // and faction mix are kept too, so changing the style's lists later doesn't quietly
    // change a saved map — and they can be edited like the graph itself.
    [CreateAssetMenu(fileName = "MapGraph", menuName = "CGD/Map/Map Graph")]
    public class MapGraphAsset : ScriptableObject
    {
        [SerializeField] private MapGenerationSettings _settings;
        // As typed: a number is used as-is, any other text is hashed (Seed.Parse). Kept as
        // text so a seed like "banana" shows as typed rather than as its hash.
        [Tooltip("A number or any text")]
        [SerializeField] private string                _seed = "0";
        [SerializeField, HideInInspector] private SeedVariants _layerVariants = new();
        // The seed the layer variants belong to; they reset when generating from another.
        [SerializeField, HideInInspector] private string       _variantsSeed;
        [SerializeField, HideInInspector] private MapLayoutSettings _layout;
        [SerializeField, HideInInspector] private MapGraph     _generated = new();
        [SerializeField, HideInInspector] private MapGraph     _graph     = new();
        [SerializeField, HideInInspector] private List<int>    _lockedNodeIds      = new();
        [SerializeField, HideInInspector] private List<string> _generationWarnings = new();
        // False for graphs saved before modifiers and mix were stored: those are recovered from the seed.
        [SerializeField, HideInInspector] private bool                 _runStored;
        [SerializeField, HideInInspector] private List<MapRunModifier> _modifiers = new();
        [SerializeField, HideInInspector] private MapFactionMix        _factionMix;

        public MapGenerationSettings Settings => _settings;
        // The size of one room cell: what the level builder divides node positions by, and the
        // grid the Map Graph window snaps to.
        public Vector2 NodeSpacing => _settings != null ? _settings.NodeSpacing : MapGenerationSettings.DefaultNodeSpacing;
        public string                SeedText => _seed;
        public Seed                  Seed     => CGD.Core.Seed.Parse(_seed);
        public bool                  CanGenerate => _settings != null && _settings.CanGenerate;

        // The layout the current graph was generated on, and the style's content.
        public MapLayoutSettings  Layout  => _layout;
        public MapContentSettings Content => _settings != null ? _settings.Content : null;

        // The run modifiers this map was generated with (or edited to).
        public MapRunTuning Tuning =>
            _runStored ? new MapRunTuning(_modifiers.FindAll(m => m != null))
            : _settings != null ? MapGenerator.PickModifiers(_settings, Seed, _layerVariants)
            : MapRunTuning.None;

        // How the factions were split for this map (null when the content lists no mix).
        public MapFactionMix FactionMix =>
            _runStored ? _factionMix
            : _settings != null ? MapGenerator.PickFactionMix(_settings, Seed, _layerVariants, Tuning)
            : null;

        public IReadOnlyList<MapRunModifier> Modifiers => Tuning.Modifiers;

        // A hand edit to the run: what the level announces and pays out, and what the
        // validator checks counts against. Regenerating rolls them afresh. (The faction mix
        // stays a record of how factions were painted; edit rooms' factions instead.)
        public void SetModifiers(IEnumerable<MapRunModifier> modifiers)
        {
            StoreRun();
            _modifiers = new List<MapRunModifier>(modifiers);
        }

        private void StoreRun()
        {
            if (_runStored) return;
            _modifiers  = new List<MapRunModifier>(Tuning.Modifiers);
            _factionMix = FactionMix;
            _runStored  = true;
        }

        public MapGraph Graph     => _graph;
        public MapGraph Generated => _generated;

        public IReadOnlyList<string> GenerationWarnings => _generationWarnings;

        public int LayerVariant(string layer) => _layerVariants.VariantOf(layer);

        public bool IsLocked(int nodeId) => _lockedNodeIds.Contains(nodeId);

        public void SetLocked(int nodeId, bool locked)
        {
            if (!locked)
            {
                _lockedNodeIds.Remove(nodeId);
                return;
            }

            if (!_lockedNodeIds.Contains(nodeId) && _graph.TryGetNode(nodeId, out _))
                _lockedNodeIds.Add(nodeId);
        }

        // Use this rather than Graph.RemoveNode so the node's lock goes with it.
        public void RemoveNode(int nodeId)
        {
            _graph.RemoveNode(nodeId);
            _lockedNodeIds.Remove(nodeId);
        }

        // Replaces both graphs. Hand edits are discarded; locked nodes are carried over.
        // A different seed starts every layer from scratch; the same seed keeps any
        // layer rerolls.
        public bool Regenerate(string seed)
        {
            if (!CanGenerate) return false;
            seed = seed?.Trim() ?? string.Empty;
            if (seed != _variantsSeed) _layerVariants.Clear();

            _seed         = seed;
            _variantsSeed = seed;
            Generate();
            return true;
        }

        // Regenerates with new numbers for one layer only (see MapGenerator.Layers).
        public bool RerollLayer(string layer)
        {
            if (!CanGenerate) return false;
            if (_seed != _variantsSeed) _layerVariants.Clear();

            _variantsSeed = _seed;
            _layerVariants.Reroll(layer);
            Generate();
            return true;
        }

        private void Generate()
        {
            List<MapNodePin> pins = BuildPins();
            MapGenerationResult result = new MapGenerator(_settings).Generate(Seed, _layerVariants, pins);

            _generated = result.Graph;
            _graph     = result.Graph.Clone();
            _layout    = result.Layout;

            _lockedNodeIds.Clear();
            foreach (int id in result.PinnedNodeIds)
                if (id != MapGenerationResult.PinNotPlaced)
                    _lockedNodeIds.Add(id);

            _generationWarnings = new List<string>(result.Warnings);
            _modifiers          = new List<MapRunModifier>(result.Modifiers);
            _factionMix         = result.FactionMix;
            _runStored          = true;
        }

        public void RevertEdits()
        {
            _graph = _generated.Clone();
            _lockedNodeIds.RemoveAll(id => !_graph.TryGetNode(id, out _));
        }

        // What the locked nodes ask of a regeneration: a node of the same type at a similar
        // depth, keeping its intensity, category and place. Also how the seed gallery previews
        // a seed exactly as regenerating would give it.
        public List<MapNodePin> BuildPins()
        {
            var pins     = new List<MapNodePin>();
            var analysis = new MapGraphAnalysis(_graph);

            foreach (int id in _lockedNodeIds)
            {
                if (!_graph.TryGetNode(id, out MapNode node)) continue;
                pins.Add(new MapNodePin(node.Type, analysis.Progress(id), analysis.IsOnMainPath(id), node.Intensity, node.Category, node.Place, node.Layout,
                                        node.Form, node.FormSetting));
            }
            return pins;
        }
    }
}
