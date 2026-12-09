using System.Collections.Generic;
using CGD.Level;

namespace CGD.Editor
{
    // How one place fares out in one world's outside (PlaceCoverage): kept indoors by the world,
    // a town of its own, or the rooms built for it and what its site came to in them.
    public sealed class PlaceCoverageCell
    {
        public PlaceCoverageCell(WorldForm form, RoomFunction place)
        {
            Form        = form;
            Place       = place;
            KeptIndoors = form.Outside != null && !form.BuildsOutside(place);
            IsStreets   = place.IsTown;
        }

        public WorldForm    Form        { get; }
        public RoomFunction Place       { get; }
        // Weighted out by the world (WorldForm › Kept Indoors): always one of its interiors.
        public bool         KeptIndoors { get; }
        // A town square is streets itself; out in a world's streets it is no site but the streets.
        public bool         IsStreets   { get; }
        public bool         HasOutside  => Form.Outside != null;
        // Whether rooms are built for it at all.
        public bool         IsSurveyed  => HasOutside && !KeptIndoors && !IsStreets;

        public int Built    { get; private set; }
        public int Failed   { get; private set; }
        // Rooms where the outside gave the place a site of its own.
        public int Sited    { get; private set; }
        // Rooms where everything the place requires (its anchor) stood inside that site.
        public int Anchored { get; private set; }
        public int SiteTiles { get; private set; }
        // What its site was called, and how often (a police station, the place's own name for a
        // building of one room, a chamber).
        public IReadOnlyDictionary<string, int> Sites => _sites;

        private readonly Dictionary<string, int> _sites = new();

        public void AddFailed() => Failed++;

        public void AddUnsited() => Built++;

        public void AddSite(string name, int tiles, bool anchored)
        {
            Built++;
            Sited++;
            SiteTiles += tiles;
            if (anchored) Anchored++;
            _sites.TryGetValue(name, out int count);
            _sites[name] = count + 1;
        }

        // Hosted: every room built, a site in at least half of them, and the anchor in it every
        // time. A gap is a surveyed place that isn't (it should get a site or be kept indoors).
        public bool IsHosted => Failed == 0 && Built > 0 && Sited * 2 >= Built && Anchored == Sited;
        public bool IsGap    => IsSurveyed && !IsHosted;

        public float AverageSiteTiles => Sited > 0 ? SiteTiles / (float)Sited : 0f;
    }
}
