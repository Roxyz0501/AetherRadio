namespace AetherRadio.Core;

/// <summary>Immutable display indexes built once from the loaded local catalogue.</summary>
public sealed class TrackLibrary
{
    public Track[] Tracks { get; }
    public Location[] Expansions { get; }
    private readonly Dictionary<string, uint> earliest;
    private readonly Location[] allLocations;
    private readonly Dictionary<ushort, string> searchText = [];
    public string[] Categories { get; }
    private readonly Location[] originalLocations;

    public TrackLibrary(IEnumerable<Track> tracks)
    {
        Tracks = tracks.OrderBy(t => t.Title).ThenBy(t => t.Id).ToArray();
        earliest = Tracks.GroupBy(t => t.Path, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key,
            g => g.SelectMany(t => t.Locations).Select(l => l.ExpansionId).DefaultIfEmpty(uint.MaxValue).Min(), StringComparer.OrdinalIgnoreCase);
        allLocations = Tracks.SelectMany(t => t.Locations).Distinct().ToArray();
        Categories = allLocations.Select(l => l.Category).Distinct().ToArray();
        originalLocations = Tracks.SelectMany(t => t.Locations.Where(l => l.ExpansionId == uint.MaxValue || l.ExpansionId == earliest[t.Path])).Distinct().ToArray();
        Expansions = allLocations.GroupBy(l => l.ExpansionId).OrderBy(g => g.Key).Select(g => g.First()).ToArray();
    }

    public Location[] Locations(bool includeReused) => includeReused ? allLocations : originalLocations;

    // Only accessed after catalogue enrichment. The index lives for one immutable library.
    // Build on demand so opening the player without searching retains no search strings.
    public bool ContainsText(Track track, string query)
    {
        if (!searchText.TryGetValue(track.Id, out var value))
            searchText.Add(track.Id, value = track.SearchText);
        return value.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    public bool Matches(Track track, uint? expansion, string? genre, string? area, bool includeReused)
    {
        // All tracks, unclassified tracks, and personal lists remain accessible.
        if (!includeReused && expansion is { } selected && selected != uint.MaxValue && earliest[track.Path] < selected) return false;
        if (expansion == null && genre == null && area == null) return track.Locations.Count != 0;
        foreach (var location in track.Locations)
            if ((expansion == null || location.ExpansionId == expansion)
                && (genre == null || location.Category == genre)
                && (area == null || location.Name == area)) return true;
        return false;
    }
}
