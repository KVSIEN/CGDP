using System.Collections.Generic;
using CGD.Core;
using CGD.Level;
using CGD.Map;
using UnityEditor;

namespace CGD.Editor
{
    // Builds the Room Lab's recipe for every place, held by every faction, from a run of
    // seeds, through the level's own pipeline (RoomSampleBuilder), and keeps what each room
    // measured (RoomSweepResult). A few rooms are built per editor tick, so the editor stays
    // responsive. Used to tune the trait bands (RoomTraitMeasure) and Priority Tries against
    // what generation really produces (RoomSweepReport).
    public sealed class RoomSweep
    {
        private const double TickBudget = 0.05;

        private readonly struct Job
        {
            public Job(RoomFunction place, int faction, WorldForm form, string seed)
            {
                Place   = place;
                Faction = faction;
                Form    = form;
                Seed    = seed;
            }

            public RoomFunction Place   { get; }
            public int          Faction { get; }
            // Out in this world of the faction's, or null for the recipe's own roll.
            public WorldForm    Form    { get; }
            public string       Seed    { get; }
        }

        private readonly RoomLabRecipe _recipe;
        private readonly List<Job> _jobs = new();
        private readonly List<RoomSweepResult> _results = new();
        private int _next;

        // `recipe`: what every room is built as (type, tier, doorways, section, settings and
        // content) apart from its place, faction and seed. Landmarks are left out: they keep
        // their hand-built interior. `byForm`: each faction's rooms also built out in each of its
        // worlds (rework step 11), reported as factions of their own ("BIO · Highlands"), so each
        // world can be read against its reality's priorities.
        public RoomSweep(RoomLabRecipe recipe, int seeds, bool byForm = false)
        {
            _recipe = recipe.Clone();
            _recipe.Source = RoomLabRecipe.SourceKind.Recipe;

            int factions = _recipe.Content != null ? _recipe.Content.Factions.Count : 0;
            foreach (RoomFunction place in Places())
                for (int faction = 0; faction < factions; faction++)
                    foreach (WorldForm form in FormsOf(faction, byForm))
                        foreach (string seed in SeedSequence.CountingFrom(_recipe.Seed, seeds))
                            _jobs.Add(new Job(place, faction, form, seed));
        }

        // The recipe's own roll (null), then, by form, each world the faction's design lists.
        private IEnumerable<WorldForm> FormsOf(int faction, bool byForm)
        {
            yield return null;
            if (!byForm || _recipe.BuildSettings == null) yield break;
            FactionDesign design = _recipe.BuildSettings.DesignFor(_recipe.Content.Factions[faction]);
            if (design == null) yield break;
            foreach (FormPreference preference in design.Forms)
                if (preference?.Form != null) yield return preference.Form;
        }

        public RoomLabRecipe Recipe => _recipe;

        // What every room is built as, e.g. "Combat · tier any · 3 doorway(s) · seeds from "1"".
        public static string Describe(RoomLabRecipe recipe)
        {
            RoomChoice room = recipe.Room;
            string type = room.AnyType ? "any encounter" : room.Type.ToString();
            string tier = room.Tier > 0 ? room.Tier.ToString() : "any";
            return $"{type} · tier {tier} · {room.DoorCount} doorway(s) · seeds from \"{recipe.Seed}\"";
        }
        public IReadOnlyList<RoomSweepResult> Results => _results;
        public int Total => _jobs.Count;
        public int Done => _next;
        public int Failed { get; private set; }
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

        private void Build(Job job)
        {
            RoomSample sample;
            try
            {
                sample = RoomSampleBuilder.Build(RoomFor(job), _recipe.BuildSettings, _recipe.Content, job.Seed);
            }
            catch (System.Exception)
            {
                // A room the pipeline can't build counts as failed; the Room Lab shows why.
                Failed++;
                return;
            }
            if (!sample.IsValid)
            {
                Failed++;
                return;
            }

            string faction = sample.Room.Faction != null ? sample.Room.Faction.DisplayName : $"faction {job.Faction}";
            if (job.Form != null) faction += $" · {job.Form.NameOf(outdoors: true)}";
            RoomStructure structure = sample.Room.Structure;
            // Read both ways off the finished room, from one visibility, so a single sweep compares them.
            var visibility = new RoomVisibility(structure, sample.Sight.Blocking);
            IReadOnlyList<PlannedProp> props = sample.Furnishing.Props;
            _results.Add(new RoomSweepResult(job.Place.DisplayName, faction, job.Seed, sample.Traits, sample.Design,
                                             sample.Furnishing.Attempt, sample.Furnishing.Tries,
                                             RoomFlowReading.Of(structure), ShowcaseSeen(structure, sample.Furnishing),
                                             RoomSightReading.Of(structure, visibility),
                                             RoomTraitMeasure.Measure(structure, props, sample.Sight),
                                             RoomTraitMeasure.Measure(structure, props, sample.Sight, visibility),
                                             FeaturesStood(structure)));
        }

        private static List<string> FeaturesStood(RoomStructure structure)
        {
            var stood = new List<string>();
            foreach (FeatureTry tried in structure.Features)
                if (tried.Stood && tried.Feature != null) stood.Add(FeatureTally.Label(tried.Feature));
            return stood;
        }

        // The recipe's room as its seed rolls it, in the job's place and faction.
        private RoomRecipe RoomFor(Job job)
        {
            RoomRecipe room = _recipe.Resolve(job.Seed);
            room.Place         = job.Place;
            room.Layout        = null;
            room.Category      = job.Place.Category;
            room.Faction       = job.Faction;
            room.BreachFaction = room.Type.HasSecondFaction() ? (job.Faction + 1) % _recipe.Content.Factions.Count : MapNode.NoFaction;
            if (job.Form != null)
            {
                room.Form    = job.Form;
                room.Setting = FormSetting.Outdoors;
            }
            return room;
        }

        // Any prop of a Showcase placement that went down and is in view of the way in.
        // Planned props don't name their placement, so they are matched by prefab.
        private static bool? ShowcaseSeen(RoomStructure structure, RoomFurnishing furnishing)
        {
            if (!structure.Arrival.HasValue) return null;

            var prefabs = new HashSet<UnityEngine.GameObject>();
            foreach (PropPlacementOutcome outcome in furnishing.Outcomes)
                if (outcome.Placement != null && outcome.Placement.Selection == PropSelection.Showcase && outcome.Placed > 0)
                    AddPrefabs(outcome.Placement, prefabs);
            if (prefabs.Count == 0) return null;

            var sight = new ArrivalSight(structure);
            foreach (PlannedProp prop in furnishing.Props)
                if (prefabs.Contains(prop.Prefab) && sight.Sees(prop.Tiles)) return true;
            return false;
        }

        // Every prefab a placement can put down (its own and its group members').
        internal static void AddPrefabs(RoomPropPlacement placement, HashSet<UnityEngine.GameObject> prefabs)
        {
            if (placement.Prefabs != null)
                foreach (UnityEngine.GameObject prefab in placement.Prefabs)
                    if (prefab != null) prefabs.Add(prefab);
            if (!placement.HasMembers) return;
            foreach (PropMember member in placement.Members)
                foreach (UnityEngine.GameObject prefab in member.Prefabs)
                    if (prefab != null) prefabs.Add(prefab);
        }

        // Every place but the landmarks, by name.
        internal static List<RoomFunction> Places()
        {
            var places = new List<RoomFunction>();
            foreach (string guid in AssetDatabase.FindAssets("t:RoomFunction"))
            {
                var place = AssetDatabase.LoadAssetAtPath<RoomFunction>(AssetDatabase.GUIDToAssetPath(guid));
                if (place != null && place.Landmark == null) places.Add(place);
            }
            places.Sort((a, b) => string.CompareOrdinal(a.DisplayName, b.DisplayName));
            return places;
        }
    }
}
