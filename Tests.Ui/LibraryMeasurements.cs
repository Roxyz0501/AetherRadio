using System.Diagnostics;
using System.Reflection;
using AetherRadio;
using AetherRadio.Core;

partial class Program
{
    // Optional offline comparison. Run both builds with DOTNET_TieredCompilation=0.
    private static void MeasureLibrary(RadioUi ui, Player player, UiPlayback engine, Configuration config, Catalog catalog,
        Action frame, FieldInfo search)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var refresh = typeof(RadioUi).GetMethod("RefreshVisible", flags)!.CreateDelegate<Action<Playlist?>>(ui);
        var visible = typeof(RadioUi).GetField("visible", flags)!;
        var selected = catalog.Tracks.Values.First(t => t.HasKnownTitle && t.Id > 4);
        Console.WriteLine($"MEASURE tracks={catalog.Tracks.Count}, language={config.Language}, runtime={Environment.Version}");
        ui.Open();
        for (var i = 0; i < 10; i++) frame();
        Measure("library stopped", 512, frame);
        player.Start(selected, [selected.Id]);
        void PlayingFrame()
        {
            engine.Seek((engine.PositionSeconds + 1.0 / 60) % engine.DurationSeconds);
            frame();
        }
        Measure("library playing", 512, PlayingFrame);
        var playlist = new Playlist { Tracks = catalog.Tracks.Keys.ToList() };
        config.Playlists.Add(playlist);
        typeof(RadioUi).GetField("playlist", flags)!.SetValue(ui, playlist.Id);
        var mode = typeof(RadioUi).GetField("library", flags)!;
        mode.SetValue(ui, 2);
        Measure("playlist playing", 512, PlayingFrame);
        mode.SetValue(ui, 0);
        typeof(RadioUi).GetField("playlist", flags)!.SetValue(ui, null);
        frame();
        var queries = new[] { "水", "水車", " 闘う者たち ", "フィールド", "BGM_", "907", "unmatched-x", "" };
        var before = GC.GetTotalMemory(true);
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        search.SetValue(ui, "水"); refresh(null);
        var first = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
        var retained = GC.GetTotalMemory(true) - before;
        Console.WriteLine($"FIRST search: {first} B allocated, approximate managed heap delta {retained} B");
        var queryIndex = 0;
        Measure("search", 64, () =>
        {
            search.SetValue(ui, queries[queryIndex++ % queries.Length]);
            refresh(null);
        });
        foreach (var query in queries)
        {
            search.SetValue(ui, query); refresh(null);
            var results = (List<Track>)visible.GetValue(ui)!;
            Console.WriteLine($"RESULT {query}: {results.Count} {results.Aggregate(0L, (n, t) => unchecked(n * 31 + t.Id))}");
        }
        typeof(RadioUi).GetField("open", flags)!.SetValue(ui, false);
        Measure("mini playing", 512, PlayingFrame);
        player.Stop();
        Measure("mini stopped", 512, frame);
        config.ShowMini = false;
        Measure("hidden", 2048, frame);
    }

    private static void Measure(string name, int count, Action run)
    {
        for (var i = 0; i < 32; i++) run();
        var elapsed = new double[5];
        var allocated = new double[5];
        for (var trial = 0; trial < elapsed.Length; trial++)
        {
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            for (var i = 0; i < count; i++) run();
            elapsed[trial] = Stopwatch.GetElapsedTime(start).TotalMicroseconds / count;
            allocated[trial] = (GC.GetAllocatedBytesForCurrentThread() - bytes) / (double)count;
        }
        Array.Sort(allocated); Array.Sort(elapsed);
        Console.WriteLine($"MEASURE {name}: {elapsed[2]:F2} us, {allocated[2]:F1} B/op");
    }
}
