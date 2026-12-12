using System.Collections.Generic;
using CGD.Core;
using CGD.Factions;
using CGD.Level;
using CGD.Map;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // Every place out in every world's outside (plan step 9): the Room Lab's recipe built for each
    // place, held by the faction whose design lists the world, pinned to that world and outdoors,
    // from a run of seeds, through the level's own pipeline (RoomSampleBuilder). Each room is read
    // for whether the outside gave the place a site of its own (a structure space it furnishes),
    // what that site was and how big, and whether the place's required pieces stood in it
    // (PlaceCoverageCell), and for the world features its sites tried (FeatureTally). Places a
    // world keeps indoors and town squares are listed, not built.
    // A few rooms are built per editor tick, as the sweep does.
    public sealed class PlaceCoverage
    {
        private const double TickBudget = 0.05;

        private readonly struct Job
        {
            public Job(PlaceCoverageCell cell, int faction, string seed)
            {
                Cell    = cell;
                Faction = faction;
                Seed    = seed;
            }

            public PlaceCoverageCell Cell    { get; }
            public int               Faction { get; }
            public string            Seed    { get; }
        }

        private readonly RoomLabRecipe _recipe;
        private readonly List<PlaceCoverageCell> _cells = new();
        private readonly List<WorldForm> _forms = new();
        private readonly List<Job> _jobs = new();
        private readonly Dictionary<WorldForm, FeatureTally> _features = new();
        private int _next;

        // `recipe`: what every room is built as (type, tier, doorways, settings and content)
        // apart from its place, faction, world, setting and seed.
        public PlaceCoverage(RoomLabRecipe recipe, int seeds)
        {
            _recipe = recipe.Clone();
            _recipe.Source = RoomLabRecipe.SourceKind.Recipe;
            if (_recipe.BuildSettings == null || _recipe.Content == null) return;

            List<RoomFunction> places = RoomSweep.Places();
            IReadOnlyList<FactionDefinition> factions = _recipe.Content.Factions;
            for (int faction = 0; faction < factions.Count; faction++)
            {
                FactionDesign design = _recipe.BuildSettings.DesignFor(factions[faction]);
                if (design == null) continue;
                foreach (FormPreference preference in design.Forms)
                {
                    if (preference?.Form == null || _forms.Contains(preference.Form)) continue;
                    _forms.Add(preference.Form);
                    foreach (RoomFunction place in places)
                    {
                        var cell = new PlaceCoverageCell(preference.Form, place);
                        _cells.Add(cell);
                        if (!cell.IsSurveyed) continue;
                        foreach (string seed in SeedSequence.CountingFrom(_recipe.Seed, seeds))
                            _jobs.Add(new Job(cell, faction, seed));
                    }
                }
            }
        }

        public RoomLabRecipe Recipe => _recipe;
        // The worlds the content's factions build, in the order their designs list them.
        public IReadOnlyList<WorldForm> Forms => _forms;
        // One per world and place, the worlds in order and the places by name within each.
        public IReadOnlyList<PlaceCoverageCell> Cells => _cells;
        public int Total => _jobs.Count;
        // The world features tried in `form`'s rooms so far, or null when none of its rooms was built.
        public FeatureTally FeaturesIn(WorldForm form) => _features.TryGetValue(form, out FeatureTally tally) ? tally : null;
        public int Done => _next;
        public bool IsFinished => _next >= _jobs.Count;

        // Builds what fits in a tick; true when anything was built.
        public bool Step()
        {
            if (IsFinished) return false;

            double stop = EditorApplication.timeSinceStartup + TickBudget;
            do Build(_jobs[_next++]);
            while (!IsFinished && EditorApplication.timeSinceStartup < stop);
            return true;
        }

        // Everything at once (the tests).
        public void RunAll()
        {
            while (!IsFinished) Build(_jobs[_next++]);
        }

        private void Build(Job job)
        {
            RoomSample sample;
            try
            {
                sample = RoomSampleBuilder.Build(RoomFor(job), _recipe.BuildSettings, _recipe.Content, job.Seed);
            }
            catch (System.Exception)
            {
                // The Room Lab, pinned to the place, world and seed, shows why.
                job.Cell.AddFailed();
                return;
            }
            if (!sample.IsValid || !sample.Room.Outdoors || sample.Room.Form != job.Cell.Form)
            {
                job.Cell.AddFailed();
                return;
            }

            RoomStructure structure = sample.Room.Structure;
            if (!_features.TryGetValue(job.Cell.Form, out FeatureTally tally)) _features[job.Cell.Form] = tally = new FeatureTally();
            tally.Add(structure);
            foreach (StructureSpace space in structure.Spaces)
            {
                if (space.Function != job.Cell.Place) continue;
                int zone = structure.ZoneOf(space.Tile);
                job.Cell.AddSite(space.Name, TilesIn(structure, zone), AnchorStandsIn(sample, space, zone));
                return;
            }
            job.Cell.AddUnsited();
        }

        // The recipe's room as its seed rolls it, as the job's place, out in its world.
        private RoomRecipe RoomFor(Job job)
        {
            RoomRecipe room = _recipe.Resolve(job.Seed);
            room.Place         = job.Cell.Place;
            room.Layout        = null;
            room.Category      = job.Cell.Place.Category;
            room.Faction       = job.Faction;
            room.BreachFaction = MapNode.NoFaction;
            room.Form          = job.Cell.Form;
            room.Setting       = FormSetting.Outdoors;
            return room;
        }

        private static int TilesIn(RoomStructure structure, int zone)
        {
            int tiles = 0;
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                if (structure.ZoneOf(tile) == zone && !structure.Has(tile, RoomTileTags.Structure)) tiles++;
            return tiles;
        }

        // Every required piece of the place (in the site's arrangement) has a prop in the site's
        // zone. Planned props don't name their placement, so they are matched by prefab.
        private static bool AnchorStandsIn(RoomSample sample, StructureSpace space, int zone)
        {
            RoomStructure structure = sample.Room.Structure;
            foreach (RoomPropPlacement placement in space.Function.PropsWith(space.Layout))
            {
                if (placement == null || !placement.Required) continue;
                var prefabs = new HashSet<GameObject>();
                RoomSweep.AddPrefabs(placement, prefabs);
                if (prefabs.Count == 0) continue;

                bool stands = false;
                foreach (PlannedProp prop in sample.Furnishing.Props)
                    if (prefabs.Contains(prop.Prefab) && structure.ZoneOf(Vector2Int.FloorToInt(prop.Position)) == zone)
                    {
                        stands = true;
                        break;
                    }
                if (!stands) return false;
            }
            return true;
        }
    }
}
