using System.Numerics;
using System.Text;
using AetherRadio.Core;
using Dalamud.Bindings.ImGui;
using Roxyz0501.Dalamud.CommonUi;

namespace AetherRadio;

public sealed class RadioUi(Configuration config, Catalog catalog, Player player, Action markChanged)
{
    private readonly Localization text = new(() => config.Language);
    public Func<string?>? PersistenceStatus { get; set; }
    public Action? RetrySave { get; set; }
    public Action? LanguageChanged { get; set; }
    public Func<bool>? FontFailed { get; set; }
    private bool revealSettings;
    private StandardPluginCommands commandsTab = new();
    private Action? drawCommandsTab;
    private Action? drawSettingsTab;
    private Action? drawLanguageTab;
    private Action? drawSupportTab;
    public void BindCommands(PluginCommands commands)
    {
        commandsTab = commands.CreateReference();
        LanguageChanged = commands.RefreshLanguage;
    }

    public string CommandFontText(string code) => commandsTab.GetFontText(code);
    private void DrawCommands() => commandsTab.Draw(text.Language);

    public void OpenSettings() { Open(); revealSettings = true; }
    private static readonly Vector4 Accent = new(0.60f, 0.81f, 1f, 1);
    private static readonly Vector4 Muted = new(0.64f, 0.69f, 0.71f, 1);
    private bool open;
    private bool revealMain;
    private string search = "";
    private uint? expansion;
    private string? area;
    private string? genre;
    private bool resetScroll;
    private int library;
    private Guid? playlist;
    private string newList = "";
    private string rename = "";
    private int revision;
    private (string, uint?, string?, string?, int, Guid?, int, string, bool, int)? cacheKey;
    private readonly List<Track> visible = [];
    private readonly HashSet<string> matchingGenres = [];
    private readonly Dictionary<ushort, string> unknownTitles = [];
    private readonly Dictionary<ushort, string> songLabels = [];
    private string? libraryLanguage;
    private string countLabel = "";
    private int missingTracks;
    private TrackLibrary? trackLibrary;
    private TrackLibrary LibraryIndex => trackLibrary ??= new TrackLibrary(catalog.Tracks.Values);
    private (bool, uint?, string?)? filterKey;
    private string[] filterGenres = [];
    private string[] filterAreas = [];
    private bool selectAllGenres;
    private string? labelLanguage;
    private readonly Dictionary<(string Label, string Id), string> labels = [];
    private readonly Dictionary<uint, string> expansionLabels = [];
    private readonly Dictionary<string, string> genreLabels = [];
    private string allExpansionsLabel = "", allGenresLabel = "";
    private string? repeatHint;
    private RepeatMode hintMode;

    // Keys are fixed player controls or entries in the loaded catalogue, never user input.
    private string ControlLabel(string key, string id)
    {
        if (!labels.TryGetValue((key, id), out var value))
            labels.Add((key, id), value = text[key] + "###" + id);
        return value;
    }

    public bool CatalogReady { get; set; }
    public void Open() { open = true; revealMain = true; }

    public void Draw()
    {
        if (!open && !config.ShowMini) return;
        if (labelLanguage != text.Language)
        {
            labelLanguage = text.Language;
            labels.Clear();
            expansionLabels.Clear();
            genreLabels.Clear();
            repeatHint = null;
            allExpansionsLabel = text["All"] + "###expansion-";
            allGenresLabel = text["All"] + "###genre-";
        }
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 9);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 7);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 10);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(18, 16));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(10, 9));
        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0.063f, 0.086f, 0.098f, 1));
        ImGui.PushStyleColor(ImGuiCol.ChildBg, new Vector4(0.078f, 0.102f, 0.114f, 1));
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.11f, 0.14f, 0.155f, 1));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.19f, 0.25f, 0.28f, 1));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(0.24f, 0.32f, 0.36f, 1));
        ImGui.PushStyleColor(ImGuiCol.Header, new Vector4(0.14f, 0.19f, 0.21f, 1));
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, new Vector4(0.19f, 0.25f, 0.28f, 1));
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, new Vector4(0.24f, 0.32f, 0.36f, 1));
        ImGui.PushStyleColor(ImGuiCol.CheckMark, Accent);
        ImGui.PushStyleColor(ImGuiCol.SliderGrab, Accent);
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.91f, 0.93f, 0.92f, 1));
        ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(0.18f, 0.22f, 0.24f, 1));
        ImGui.PushStyleColor(ImGuiCol.FrameBg, new Vector4(0.11f, 0.14f, 0.155f, 1));
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, new Vector4(0.19f, 0.25f, 0.28f, 1));
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, new Vector4(0.24f, 0.32f, 0.36f, 1));
        ImGui.PushStyleColor(ImGuiCol.Tab, new Vector4(0.09f, 0.12f, 0.135f, 1));
        ImGui.PushStyleColor(ImGuiCol.TabHovered, new Vector4(0.22f, 0.29f, 0.33f, 1));
        ImGui.PushStyleColor(ImGuiCol.TabActive, new Vector4(0.18f, 0.24f, 0.28f, 1));
        ImGui.PushStyleColor(ImGuiCol.TitleBg, new Vector4(0.05f, 0.07f, 0.08f, 1));
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, new Vector4(0.05f, 0.07f, 0.08f, 1));
        try
        {
            if (open) DrawMain();
            if (config.ShowMini) DrawMini();
        }
        finally { ImGui.PopStyleColor(20); ImGui.PopStyleVar(5); }
    }

    private void DrawMain()
    {
        var viewport = ImGui.GetMainViewport();
        var maxSize = Vector2.Max(new Vector2(320, 260), viewport.WorkSize - new Vector2(32));
        ImGui.SetNextWindowSize(new Vector2(1000, 690), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(Vector2.Min(new Vector2(850, 540), maxSize), maxSize);
        if (revealMain)
        {
            var size = Vector2.Min(new Vector2(1000, 690), maxSize);
            ImGui.SetNextWindowSize(size, ImGuiCond.Always);
            ImGui.SetNextWindowPos(viewport.WorkPos + (viewport.WorkSize - size) / 2, ImGuiCond.Always);
            ImGui.SetNextWindowFocus();
            revealMain = false;
        }
        if (ImGui.Begin("BGMPlayer###AetherRadio.Main", ref open, ImGuiWindowFlags.NoCollapse))
        {
            ImGui.TextColored(Accent, "BGMPlayer");
            ImGui.SameLine(); ImGui.TextColored(Muted, text["Subtitle"]);
            ImGui.Separator();
            if (ImGui.BeginTabBar("tabs"))
            {
                if (revealSettings)
                {
                    // Queue the installer Settings request before the first tab's layout.
                    // The canonical renderer owns BeginTabItem and its flags.
                    var tabs = ImGui.GetCurrentContext().CurrentTabBar;
                    tabs.NextSelectedTabId = ImGui.GetID(text.Label("Settings"));
                }
                if (ImGui.BeginTabItem(text.Label("Library"))) { DrawLibrary(); ImGui.EndTabItem(); }
                StandardPluginTabs.DrawStandardTrailingTabs(
                    text["Settings"], "Settings", drawSettingsTab ??= DrawSettings,
                    text["LanguageSettings"], drawLanguageTab ??= DrawLanguageSettings,
                    text["Support"], drawSupportTab ??= DrawSupport,
                    infoLabel: StandardPluginInfo.Title(text.Language), drawInfo: null,
                    commandsLabel: StandardPluginCommands.Title(text.Language), drawCommands: drawCommandsTab ??= DrawCommands);
                ImGui.EndTabBar();
            }
        }
        ImGui.End();
    }

    private void DrawLibrary()
    {
        if (!CatalogReady)
        {
            ImGui.TextWrapped(player.Error ?? text["Loading"]);
            return;
        }
        DrawFilters();
        ImGui.TextColored(Muted, text["SearchHint"]);
        ImGui.SetNextItemWidth(-1);
        if (TextInput("##search", ref search, 256)) resetScroll = true;
        var height = Math.Max(180, ImGui.GetContentRegionAvail().Y - 145);
        if (ImGui.BeginChild("nav", new Vector2(Math.Min(230, Math.Max(185, ImGui.GetWindowWidth() * 0.24f)), height), true))
        {
            ImGui.TextColored(Muted, text["Library"]);
            Nav(ControlLabel("AllTracks", "nav-0"), 0);
            Nav(ControlLabel("Favorites", "nav-1"), 1);
            Nav(ControlLabel("Recent", "nav-3"), 3);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(text["RecentHelp"]);
            ImGui.Separator();
            ImGui.TextColored(Muted, text["Playlists"]);
            foreach (var list in config.Playlists)
            {
                if (ImGui.Selectable($"{list.Name}###{list.Id}", library == 2 && playlist == list.Id))
                { library = 2; playlist = list.Id; rename = list.Name; resetScroll = true; }
            }
            ImGui.SetNextItemWidth(-1);
            ImGui.TextColored(Muted, text["NewListName"]);
            ImGui.SetNextItemWidth(-1);
            TextInput("##newlist", ref newList, 64);
            ImGui.BeginDisabled(string.IsNullOrWhiteSpace(newList));
            if (ImGui.Button(ControlLabel("Create", "Create"), new Vector2(-1, 0)))
            {
                var list = new Playlist { Name = newList.Trim() };
                config.Playlists.Add(list); library = 2; playlist = list.Id; rename = list.Name; newList = ""; Changed();
            }
            ImGui.EndDisabled();
        }
        ImGui.EndChild(); ImGui.SameLine();
        if (ImGui.BeginChild("tracks", new Vector2(0, height), true))
        {

            var list = library == 2 ? config.Playlists.FirstOrDefault(x => x.Id == playlist) : null;
            if (library == 2 && list != null) DrawListEditor(list);
            RefreshVisible(list);
            if (library == 2 && missingTracks > 0) ImGui.TextWrapped(text.Format("MissingTracks", missingTracks));
            ImGui.TextColored(Muted, countLabel);
            ImGui.SameLine(); ImGui.BeginDisabled(visible.Count == 0 || !player.Available);
            if (ImGui.SmallButton(ControlLabel("PlayList", "PlayList"))) player.Start(visible[0], visible.Select(t => t.Id));
            ImGui.SameLine();
            if (ImGui.SmallButton(ControlLabel("Shuffle", "Shuffle")))
            {
                config.Shuffle = true; player.Queue.Shuffle = true; Changed();
                player.Start(visible[Random.Shared.Next(visible.Count)], visible.Select(t => t.Id));
            }
            ImGui.EndDisabled();
            if (ImGui.BeginChild("song-scroll", new Vector2(0, 0), false))
            {
                if (visible.Count == 0) ImGui.TextWrapped(text["NoTracks"]);
                if (resetScroll) { ImGui.SetScrollY(0); resetScroll = false; }
                DrawTrackList(list);
            }
            ImGui.EndChild();
        }
        ImGui.EndChild();
        ImGui.Separator();
        NowPlaying();
    }

    private void Nav(string label, int mode)
    {
        if (ImGui.Selectable(label, library == mode)) { library = mode; resetScroll = true; }
    }
    private void DrawFilters()
    {
        var includeReused = config.ShowReusedTracks || library != 0;
        if (ImGui.BeginTabBar("expansions", ImGuiTabBarFlags.FittingPolicyScroll))
        {
            ExpansionTab(allExpansionsLabel, null);
            foreach (var item in LibraryIndex.Expansions)
            {
                if (!expansionLabels.TryGetValue(item.ExpansionId, out var label))
                    expansionLabels.Add(item.ExpansionId, label = $"{text.Expansion(item)}###expansion-{item.ExpansionId}");
                ExpansionTab(label, item.ExpansionId);
            }
            ImGui.EndTabBar();
        }
        RefreshFilterOptions(includeReused);
        if (ImGui.BeginTabBar("genres", ImGuiTabBarFlags.FittingPolicyScroll))
        {
            ImGui.PushID(expansion?.ToString() ?? "all");
            GenreTab(allGenresLabel, null);
            foreach (var name in filterGenres)
            {
                if (!genreLabels.TryGetValue(name, out var label))
                    genreLabels.Add(name, label = $"{text.Genre(name)}###genre-{name}");
                GenreTab(label, name);
            }
            ImGui.PopID();
            ImGui.EndTabBar();
        }
        selectAllGenres = false;
        RefreshFilterOptions(includeReused);
        ImGui.SetNextItemWidth(-1);
        if (ImGui.BeginCombo("##area", area == null ? text["AllAreas"] : area == "未分類のBGM" ? text["Unclassified"] : area))
        {
            if (ImGui.Selectable(text["All"] + "###all-areas", area == null)) { area = null; resetScroll = true; }
            foreach (var name in filterAreas)
                if (ImGui.Selectable((name == "未分類のBGM" ? text["Unclassified"] : name) + "###area-" + name, area == name)) { area = name; resetScroll = true; }
            ImGui.EndCombo();
        }
    }
    private void RefreshFilterOptions(bool includeReused)
    {
        var key = (includeReused, expansion, genre);
        if (filterKey == key) return;
        filterKey = key;
        var scoped = LibraryIndex.Locations(includeReused || expansion == null).Where(l => expansion == null || l.ExpansionId == expansion).ToArray();
        filterGenres = scoped.Select(l => l.Category).Distinct().OrderBy(GenreOrder).ThenBy(x => x).ToArray();
        filterAreas = scoped.Where(l => genre == null || l.Category == genre).Select(l => l.Name).Distinct().OrderBy(x => x).ToArray();
    }
    private void ExpansionTab(string label, uint? id)
    {
        if (!ImGui.BeginTabItem(label)) return;
        if (expansion != id) { expansion = id; genre = null; area = null; resetScroll = true; }
        ImGui.EndTabItem();
    }
    private void GenreTab(string label, string? value)
    {
        if (ImGui.BeginTabItem(label, selectAllGenres && value == null ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None))
        {
            if (genre != value) { genre = value; area = null; resetScroll = true; }
            ImGui.EndTabItem();
        }
    }
    private static int GenreOrder(string name) => name switch
    {
        "討滅" => 0, "ノーマルレイド" => 1, "アライアンス" => 2, "特殊コンテンツ" => 3, "ダンジョン" => 4, "フィールド" => 5, "その他" => 99, _ => 6,
    };
    private void DrawTrackList(Playlist? list)
    {
        // Only submit visible rows while preserving a single continuous scroll range.
        var clipper = new ImGuiListClipper();
        clipper.Begin(visible.Count);
        while (clipper.Step())
            for (var i = clipper.DisplayStart; i < clipper.DisplayEnd; i++) DrawTrack(visible[i], list);
        clipper.End();
    }
    private void RefreshVisible(Playlist? list)
    {
        var key = (search, expansion, genre, area, library, playlist, revision, text.Language, config.ShowReusedTracks, library == 3 ? player.RecentRevision : 0);
        if (cacheKey == key) return;
        EnsureTitleLanguage();
        var query = search.Trim();
        var index = LibraryIndex;
        matchingGenres.Clear();
        if (query.Length != 0)
            foreach (var category in index.Categories)
                if (text.Genre(category).Contains(query, StringComparison.OrdinalIgnoreCase))
                    matchingGenres.Add(category);

        // PlaybackQueue.Start snapshots IDs, so later searches can reuse the row buffer.
        visible.Clear();
        missingTracks = 0;
        if (library is 2 or 3)
        {
            IReadOnlyList<ushort>? ids = library == 3 ? player.Recent : list?.Tracks;
            for (var i = 0; ids != null && i < ids.Count; i++)
            {
                if (catalog.Tracks.TryGetValue(ids[i], out var track)) Include(track);
                else missingTracks++;
            }
        }
        else
        {
            foreach (var track in index.Tracks)
                if (library != 1 || config.Favorites.Contains(track.Id)) Include(track);
        }
        countLabel = text.Format("TrackCount", visible.Count);
        cacheKey = key;

        void Include(Track track)
        {
            if (!index.Matches(track, expansion, genre, area, config.ShowReusedTracks || library != 0)) return;
            if (query.Length == 0 || index.ContainsText(track, query)
                || !track.HasKnownTitle && LibraryTitle(track).Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                visible.Add(track);
                return;
            }
            if (matchingGenres.Count == 0) return;
            foreach (var location in track.Locations)
                if (matchingGenres.Contains(location.Category)) { visible.Add(track); break; }
        }
    }
    private void EnsureTitleLanguage()
    {
        if (libraryLanguage == text.Language) return;
        libraryLanguage = text.Language;
        unknownTitles.Clear();
        songLabels.Clear();
    }
    private string LibraryTitle(Track track)
    {
        if (track.HasKnownTitle) return track.Title;
        EnsureTitleLanguage(); // The mini player can remain open while the library is closed.
        if (!unknownTitles.TryGetValue(track.Id, out var title))
            unknownTitles.Add(track.Id, title = text.Title(track));
        return title;
    }
    private void DrawTrack(Track track, Playlist? list)
    {
        ImGui.PushID(track.Id);
        if (FavoriteButton(config.Favorites.Contains(track.Id)))
        { if (!config.Favorites.Add(track.Id)) config.Favorites.Remove(track.Id); Changed(); }
        ImGui.SameLine();
        if (ImGui.SmallButton("＋")) ImGui.OpenPopup("add");
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(text["AddToPlaylist"]);
        if (ImGui.BeginPopup("add"))
        {
            ImGui.TextUnformatted(text["AddToPlaylist"]);
            if (config.Playlists.Count == 0) ImGui.TextUnformatted(text["CreatePlaylistFirst"]);
            foreach (var target in config.Playlists)
            {
                ImGui.BeginDisabled(target.Tracks.Contains(track.Id));
                if (ImGui.Selectable($"{target.Name}###{target.Id}")) { target.Tracks.Add(track.Id); Changed(); }
                ImGui.EndDisabled();
            }
            ImGui.EndPopup();
        }
        ImGui.SameLine();
        ImGui.BeginDisabled(!player.Available);
        if (!songLabels.TryGetValue(track.Id, out var songLabel))
            songLabels.Add(track.Id, songLabel = LibraryTitle(track) + "###play");
        if (ImGui.Selectable(songLabel, player.IsPlaying && player.Current?.Id == track.Id, ImGuiSelectableFlags.None, new Vector2(Math.Max(60, ImGui.GetContentRegionAvail().X - (library == 2 ? 112 : 5)), 0)))
            player.Start(track, visible.Select(t => t.Id));
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip(); ImGui.TextUnformatted(LibraryTitle(track)); ImGui.TextUnformatted(track.OrchestrionId is { } songId ? text.Format("OrchestrionId", songId) : $"BGM ID: {track.Id}");
            foreach (var l in track.Locations) ImGui.TextUnformatted($"{text.Expansion(l)} / {text.Genre(l.Category)} / {text.Area(l)}{(l.Inferred ? text["Inferred"] : "")}");
            ImGui.TextColored(Muted, track.Path); ImGui.EndTooltip();
        }
        if (library == 2 && list != null)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("↑")) MoveTrack(list, track.Id, -1);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(text["MoveUp"]);
            ImGui.SameLine();
            if (ImGui.SmallButton("↓")) MoveTrack(list, track.Id, 1);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(text["MoveDown"]);
            ImGui.SameLine(); if (ImGui.SmallButton("×")) { list.Tracks.Remove(track.Id); Changed(); }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(text["RemoveTrack"]);
        }
        ImGui.PopID();
    }
    private void MoveTrack(Playlist list, ushort id, int direction)
    {
        var index = list.Tracks.IndexOf(id);
        var target = index + direction;
        if (index < 0 || target < 0 || target >= list.Tracks.Count) return;
        (list.Tracks[target], list.Tracks[index]) = (list.Tracks[index], list.Tracks[target]);
        Changed();
    }
    private void DrawListEditor(Playlist list)
    {
        ImGui.SetNextItemWidth(-1); TextInput("##rename", ref rename, 64);
        ImGui.BeginDisabled(string.IsNullOrWhiteSpace(rename));
        if (ImGui.SmallButton(ControlLabel("Rename", "Rename"))) { list.Name = rename.Trim(); Changed(); }
        ImGui.EndDisabled(); ImGui.SameLine();
        if (ImGui.SmallButton(ControlLabel("DeleteList", "DeleteList"))) ImGui.OpenPopup("delete-list");
        if (ImGui.BeginPopup("delete-list"))
        {
            ImGui.TextWrapped(text.Format("DeletePrompt", list.Name));
            if (ImGui.Button(text.Label("Delete"))) { config.Playlists.Remove(list); library = 0; playlist = null; Changed(); ImGui.CloseCurrentPopup(); }
            ImGui.SameLine(); if (ImGui.Button(text.Label("Cancel"))) ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }
    }

    private void DrawMini()
    {
        var viewport = ImGui.GetMainViewport();
        var size = new Vector2(420, Math.Max(242, ImGui.GetTextLineHeightWithSpacing() * 10.5f));
        if (config.Corner != 0)
        {
            var right = config.Corner is 2 or 4;
            var bottom = config.Corner is 3 or 4;
            ImGui.SetNextWindowPos(viewport.WorkPos + new Vector2(right ? viewport.WorkSize.X - size.X - 18 : 18, bottom ? viewport.WorkSize.Y - size.Y - 18 : 18), ImGuiCond.Always);
        }
        else if (config.MiniPosition is { } saved)
            ImGui.SetNextWindowPos(viewport.WorkPos + ClampMiniPosition(saved, viewport.WorkSize, size), ImGuiCond.Always);
        else ImGui.SetNextWindowPos(viewport.WorkPos + new Vector2(18, 80), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(size);
        ImGui.SetNextWindowBgAlpha(config.Opacity);
        var flags = ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoMove;
        if (ImGui.Begin("##AetherRadio.Mini", flags))
        {
            var header = ImGui.GetCursorScreenPos();
            var buttonsWidth = ImGui.CalcTextSize(config.PinMini ? text["Unpin"] : text["Pin"]).X + ImGui.CalcTextSize(text["Open"]).X + ImGui.CalcTextSize("×").X + ImGui.GetStyle().FramePadding.X * 6 + ImGui.GetStyle().ItemSpacing.X * 3;
            ImGui.InvisibleButton("##move-mini", new Vector2(Math.Max(80, ImGui.GetContentRegionAvail().X - buttonsWidth), 22));
            ImGui.GetWindowDrawList().AddText(header + new Vector2(0, 3), ImGui.ColorConvertFloat4ToU32(Accent), "BGMPlayer");
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(config.PinMini ? text["PinnedHint"] : text["DragHint"]);
            if (!config.PinMini && ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            {
                var delta = ImGui.GetIO().MouseDelta;
                if (delta != Vector2.Zero)
                {
                    config.Corner = 0;
                    config.MiniPosition = ClampMiniPosition(ImGui.GetWindowPos() + delta - viewport.WorkPos, viewport.WorkSize, size);
                    ImGui.SetWindowPos(viewport.WorkPos + config.MiniPosition.Value);
                    markChanged();
                }
            }
            ImGui.SameLine();
            if (ImGui.SmallButton(ControlLabel(config.PinMini ? "Unpin" : "Pin", "mini-pin"))) { config.PinMini = !config.PinMini; Changed(); }
            ImGui.SameLine();
            if (ImGui.SmallButton(ControlLabel("Open", "Open"))) Open();
            ImGui.SameLine();
            if (ImGui.SmallButton("×")) { config.ShowMini = false; Changed(); }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(text["HideMini"]);
            DrawMiniPlayback();
        }
        ImGui.End();
    }
    private void DrawMiniPlayback()
    {
        var origin = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        var tile = ImGui.ColorConvertFloat4ToU32(new Vector4(0.14f, 0.19f, 0.20f, 1));
        draw.AddRectFilled(origin, origin + new Vector2(48), tile, 5);
        for (var i = 0; i < 4; i++) draw.AddCircle(origin + new Vector2(24), 10 + i * 3, 0xff45534a, 32, 1);
        draw.AddCircleFilled(origin + new Vector2(24), 5, 0xffb0c69b);
        draw.AddCircleFilled(origin + new Vector2(24), 1.5f, tile);
        ImGui.Dummy(new Vector2(48)); ImGui.SameLine();
        ImGui.BeginGroup();
        var title = player.Current is { } current ? LibraryTitle(current) : text["ChooseTrack"];
        if (ImGui.BeginChild("mini-title", new Vector2(ImGui.GetContentRegionAvail().X, 24), false, ImGuiWindowFlags.NoScrollbar)) ImGui.TextUnformatted(title);
        ImGui.EndChild();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(title);
        ImGui.TextColored(Muted, player.Current?.Locations.FirstOrDefault() is { } location ? text.Expansion(location) : "BGMPlayer");
        ImGui.EndGroup();
        ImGui.Spacing();
        DrawSeekBar("mini-seek");
        ImGui.BeginDisabled(!CatalogReady || !player.Available);
        if (TransportButton("shuffle", text["Shuffle"], config.Shuffle)) { config.Shuffle = !config.Shuffle; player.Queue.Shuffle = config.Shuffle; Changed(); }
        ImGui.SameLine(); if (TransportButton("previous", text["Previous"])) player.Previous();
        ImGui.SameLine(); if (TransportButton(player.IsPlaying ? "stop" : "play", player.IsPlaying ? text["StopTooltip"] : text["Play"], true)) { if (player.IsPlaying) player.Stop(); else player.Resume(); }
        ImGui.SameLine(); if (TransportButton("next", text["Next"])) player.Next();
        ImGui.EndDisabled();
        ImGui.SameLine(); DrawRepeatButton();
        ImGui.SameLine(); ImGui.SetCursorPosX(ImGui.GetWindowWidth() - 157);
        DrawVolume("##mini-volume", 135);
        ImGui.PushTextWrapPos(0);
        ImGui.TextColored(Muted, player.Error != null ? text["CheckStatus"] : !player.IsPlaying ? text["Stopped"] : config.Repeat == RepeatMode.One ? text["RepeatOne"] : config.AutoAdvance ? text.Format("NextIn", Math.Max(0, player.AdvanceSeconds - (int)player.Elapsed)) : config.LockBgm ? text["BgmLocked"] : text["Playing"]);
        ImGui.PopTextWrapPos();
        ImGui.BeginDisabled(!player.IsPlaying);
        if (ImGui.Button(ControlLabel("RestoreBgm", "mini-restore"), new Vector2(Math.Max(100, ImGui.GetContentRegionAvail().X - 32), 0))) player.Stop();
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(player.Current == null);
        if (FavoriteButton(player.Current is { } favorite && config.Favorites.Contains(favorite.Id)) && player.Current is { } favoriteTrack)
        {
            if (!config.Favorites.Add(favoriteTrack.Id)) config.Favorites.Remove(favoriteTrack.Id);
            Changed();
        }
        ImGui.EndDisabled();
    }
    private void DrawRepeatButton()
    {
        if (repeatHint == null || hintMode != config.Repeat)
        {
            hintMode = config.Repeat;
            var label = hintMode switch { RepeatMode.One => text["RepeatOne"], RepeatMode.All => text["RepeatAll"], _ => text["RepeatOff"] };
            repeatHint = text.Format("RepeatHint", label);
        }
        if (TransportButton("repeat", repeatHint, config.Repeat != RepeatMode.Off, config.Repeat == RepeatMode.One))
        {
            config.Repeat = config.Repeat switch { RepeatMode.All => RepeatMode.One, RepeatMode.One => RepeatMode.Off, _ => RepeatMode.All };
            player.Queue.Repeat = config.Repeat;
            Changed();
        }
    }
    private static bool TransportButton(string icon, string tooltip, bool accent = false, bool repeatOne = false)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, accent ? Accent : new Vector4(0, 0, 0, 0));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, accent ? new Vector4(0.72f, 0.86f, 1, 1) : new Vector4(0.19f, 0.25f, 0.28f, 1));
        var clicked = ImGui.Button(icon switch
        {
            "play" => "##play", "stop" => "##stop", "previous" => "##previous", "next" => "##next",
            "repeat" => "##repeat", "shuffle" => "##shuffle", "mini" => "##mini", _ => "##" + icon,
        }, new Vector2(34));
        ImGui.PopStyleColor(2);
        var c = (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) / 2;
        var color = ImGui.ColorConvertFloat4ToU32((accent ? new Vector4(0.06f, 0.09f, 0.11f, 1) : new Vector4(0.8f, 0.85f, 0.86f, 1)) with { W = ImGui.GetStyle().Alpha });
        var d = ImGui.GetWindowDrawList();
        if (icon == "stop") d.AddRect(c - new Vector2(5), c + new Vector2(5), color, 0, ImDrawFlags.None, 1.4f);
        else if (icon == "shuffle")
        {
            d.AddLine(c + new Vector2(-7, -5), c + new Vector2(7, 5), color, 1.4f);
            d.AddLine(c + new Vector2(-7, 5), c + new Vector2(7, -5), color, 1.4f);
            d.AddLine(c + new Vector2(3, -5), c + new Vector2(7, -5), color, 1.4f);
            d.AddLine(c + new Vector2(7, -5), c + new Vector2(7, -1), color, 1.4f);
            d.AddLine(c + new Vector2(3, 5), c + new Vector2(7, 5), color, 1.4f);
        }
        else if (icon == "mini")
        {
            d.AddRect(c - new Vector2(10, 8), c + new Vector2(10, 8), color, 2, ImDrawFlags.None, 1.4f);
            d.AddRectFilled(c + new Vector2(1, 0), c + new Vector2(7, 5), color, 1);
        }
        else if (icon == "repeat")
        {
            d.AddLine(c + new Vector2(-8, 2), c + new Vector2(-8, -6), color, 1.4f);
            d.AddLine(c + new Vector2(-8, -6), c + new Vector2(8, -6), color, 1.4f);
            d.AddLine(c + new Vector2(8, -6), c + new Vector2(4, -10), color, 1.4f);
            d.AddLine(c + new Vector2(8, -6), c + new Vector2(4, -2), color, 1.4f);
            d.AddLine(c + new Vector2(8, -2), c + new Vector2(8, 6), color, 1.4f);
            d.AddLine(c + new Vector2(8, 6), c + new Vector2(-8, 6), color, 1.4f);
            d.AddLine(c + new Vector2(-8, 6), c + new Vector2(-4, 2), color, 1.4f);
            d.AddLine(c + new Vector2(-8, 6), c + new Vector2(-4, 10), color, 1.4f);
            if (repeatOne)
            {
                d.AddLine(c + new Vector2(-2, -2), c + new Vector2(0, -4), color, 1.6f);
                d.AddLine(c + new Vector2(0, -4), c + new Vector2(0, 4), color, 1.6f);
            }
        }
        else
        {
            var direction = icon == "previous" ? -1 : 1;
            d.AddTriangle(c + new Vector2(-4 * direction, -7), c + new Vector2(-4 * direction, 7), c + new Vector2(6 * direction, 0), color, 1.4f);
            if (icon != "play") d.AddLine(c + new Vector2(8 * direction, -7), c + new Vector2(8 * direction, 7), color, 1.4f);
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(tooltip);
        return clicked;
    }
    private void NowPlaying()
    {
        ImGui.TextColored(Muted, player.IsPlaying ? text["Playing"] : text["Stopped"]);
        var title = player.Current is { } current ? LibraryTitle(current) : text["NoSelection"];
        // A clipped single-line title keeps long localized names inside the mini player.
        if (ImGui.BeginChild("title", new Vector2(0, ImGui.GetTextLineHeight() + 2), false, ImGuiWindowFlags.NoScrollbar)) ImGui.TextUnformatted(title);
        ImGui.EndChild();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(title);
        ImGui.BeginDisabled(!CatalogReady || !player.Available);
        if (TransportButton("previous", text["Previous"])) player.Previous();
        ImGui.SameLine();
        if (TransportButton(player.IsPlaying ? "stop" : "play", player.IsPlaying ? text["StopTooltip"] : text["Play"], true)) { if (player.IsPlaying) player.Stop(); else player.Resume(); }
        ImGui.SameLine(); if (TransportButton("next", text["Next"])) player.Next();
        ImGui.SameLine();
        if (TransportButton("shuffle", text["Shuffle"], config.Shuffle)) { config.Shuffle = !config.Shuffle; player.Queue.Shuffle = config.Shuffle; Changed(); }
        ImGui.EndDisabled();
        ImGui.SameLine(); DrawRepeatButton();
        ImGui.SameLine();
        if (TransportButton("mini", config.ShowMini ? text["HideMini"] : text["ShowMini"], config.ShowMini))
        { config.ShowMini = !config.ShowMini; Changed(); }
        ImGui.SameLine();
        DrawVolume(ControlLabel("Volume", "Volume"), 220);
        DrawSeekBar("main-seek");
        if (player.Error != null) ImGui.TextWrapped(player.Error);
    }

    private readonly Dictionary<string, (int Revision, float Value, bool Active, bool Cancelled)> seekDrafts = [];
    private (int Elapsed, int Duration, string? Label) seekTime;
    private string SeekTimeLabel(float elapsed, float duration)
    {
        if (seekTime.Label == null || seekTime.Elapsed != (int)elapsed || seekTime.Duration != (int)duration)
            seekTime = ((int)elapsed, (int)duration, $"{ClockText(elapsed)} / {ClockText(duration)}");
        return seekTime.Label;
    }
    private static string ClockText(double seconds) => TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(seconds >= 3600 ? @"h\:mm\:ss" : @"m\:ss");
    private void DrawSeekBar(string id)
    {
        seekDrafts.TryGetValue(id, out var draft);
        var sameTrack = draft.Revision == player.PlaybackRevision;
        var value = draft.Active && sameTrack ? draft.Value : (float)player.Elapsed;
        var duration = (float)player.Duration;
        var enabled = player.CanSeek && duration > 0;
        var cancelled = (draft.Cancelled || draft.Active && !sameTrack) && ImGui.IsMouseDown(ImGuiMouseButton.Left);
        if (!enabled) value = 0;
        var label = enabled ? SeekTimeLabel(value, duration) : text[player.IsLoading ? "AudioLoading" : "SeekUnavailable"];
        ImGui.BeginDisabled(!enabled || cancelled);
        ImGui.SetNextItemWidth(-1);
        ImGui.SliderFloat(id == "mini-seek" ? "##mini-seek" : "##main-seek", ref value, 0, Math.Max(1, duration), label, ImGuiSliderFlags.NoInput);
        var active = ImGui.IsItemActive();
        if (enabled && sameTrack && !cancelled && !draft.Cancelled && ImGui.IsItemDeactivatedAfterEdit()) player.Seek(value);
        seekDrafts[id] = (player.PlaybackRevision, value, active, cancelled);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(text[enabled ? "SeekHint" : player.IsLoading ? "AudioLoading" : "SeekUnavailable"]);
    }

    private void DrawLanguageSettings()
    {
        var language = StandardPluginTabs.DrawLanguageSelector(text["DisplayLanguage"], text["LanguageHelp"], text.Language);
        if (language != null && language != config.Language)
        {
            config.Language = language; Changed(); LanguageChanged?.Invoke();
        }
        if (FontFailed?.Invoke() == true) ImGui.TextWrapped(text["FontError"]);
        ImGui.TextWrapped(text["GameDataLanguage"]);
    }

    private void DrawSettings()
    {
        revealSettings = false;
        ImGui.TextWrapped(text["SaveInfo"]);
        if (PersistenceStatus?.Invoke() is { } status)
        {
            ImGui.TextWrapped(text[status]);
            if (status is "SaveFailed" or "SaveStopped" or "BackupCleanupFailed")
                if (ImGui.Button(text.Label("RetrySave"))) RetrySave?.Invoke();
        }
        ImGui.Spacing(); ImGui.TextColored(Accent, text["Playback"]);
        ImGui.TextWrapped(text["VolumeInfo"]);
        ImGui.TextWrapped(text["LocalAudioInfo"]);
        var locked = config.LockBgm;
        if (ImGui.Checkbox(text.Label("LockBgm"), ref locked)) { config.LockBgm = locked; Changed(); }
        ImGui.TextWrapped(text["LockInfo"]);
        var repeat = (int)config.Repeat;
        ImGui.TextUnformatted(text["Repeat"]); ImGui.SetNextItemWidth(-1);
        if (ImGui.Combo("##repeat-setting", ref repeat, string.Join('\0', new[] { text["RepeatOff"], text["RepeatAll"], text["RepeatOne"] }) + "\0")) { config.Repeat = (RepeatMode)repeat; player.Queue.Repeat = config.Repeat; Changed(); }
        var advance = config.AutoAdvance;
        if (ImGui.Checkbox(text.Label("AutoAdvance"), ref advance)) { config.AutoAdvance = advance; Changed(); }
        var seconds = config.TrackSeconds;
        var useDuration = config.UseTrackDuration;
        if (ImGui.Checkbox(text.Label("UseDuration"), ref useDuration)) { config.UseTrackDuration = useDuration; Changed(); }
        ImGui.TextUnformatted(text["AdvanceSeconds"]); ImGui.SetNextItemWidth(-1);
        if (ImGui.SliderInt("##advance-seconds", ref seconds, 15, 1800)) { config.TrackSeconds = seconds; Changed(); }
        ImGui.TextWrapped(text["AdvanceInfo"]);
        ImGui.Spacing(); ImGui.Separator(); ImGui.TextColored(Accent, text["MiniPlayer"]);
        var show = config.ShowMini; if (ImGui.Checkbox(text.Label("ShowMini"), ref show)) { config.ShowMini = show; Changed(); }
        var corner = config.Corner;
        ImGui.TextUnformatted(text["Position"]); ImGui.SetNextItemWidth(-1);
        if (ImGui.Combo("##position", ref corner, string.Join('\0', new[] { text["FreePosition"], text["TopLeft"], text["TopRight"], text["BottomLeft"], text["BottomRight"] }) + "\0")) { config.Corner = corner; Changed(); }
        var pin = config.PinMini; if (ImGui.Checkbox(text.Label("PinPosition"), ref pin)) { config.PinMini = pin; Changed(); }
        ImGui.TextWrapped(text["MoveInfo"]);
        ImGui.TextUnformatted(text["Opacity"]); ImGui.SetNextItemWidth(-1);
        var opacity = config.Opacity; if (ImGui.SliderFloat("##opacity", ref opacity, 0.5f, 1, "%.2f")) { config.Opacity = opacity; Changed(); }
        ImGui.Spacing(); ImGui.Separator(); ImGui.TextColored(Accent, text["LibraryInfo"]);
        var reused = config.ShowReusedTracks;
        if (ImGui.Checkbox(text.Label("IncludeReusedTracks"), ref reused))
        {
            config.ShowReusedTracks = reused; genre = null; area = null; selectAllGenres = true; resetScroll = true; Changed();
        }
        ImGui.TextWrapped(text["IncludeReusedHelp"]);
        if (CatalogReady)
        {
            ImGui.TextUnformatted(text.Format("CatalogCount", catalog.Tracks.Count, catalog.MissingFiles));
            ImGui.TextWrapped(text["CatalogInfo"]);
            if (catalog.Warnings.Count > 0) ImGui.TextWrapped(text["CatalogWarning"]);
        }
        ImGui.TextWrapped(text["CommandHelp"]);
        if (ImGui.Button(text.Label("RestoreBgm"))) player.Stop();
        DrawSeekBar("main-seek");
        if (player.Error != null) ImGui.TextWrapped(player.Error);
    }
    private void DrawSupport()
    {
        try
        {
            StandardPluginTabs.DrawSupportContent("BGMPlayer · Roxyz0501", text["SupportInfo"], text["SupportRecipient"], text["SupportButton"]);
        }
        catch { player.Error = "BrowserError"; }
        DrawSeekBar("main-seek");
        if (player.Error != null) ImGui.TextWrapped(player.Error);
    }
    private void Changed() { revision++; markChanged(); }

    private void DrawVolume(string label, float width)
    {
        var percent = config.VolumePercent;
        ImGui.SetNextItemWidth(width);
        if (ImGui.SliderInt(label, ref percent, 0, BgmVolumeSession.MaxPercent, "%d%%", ImGuiSliderFlags.AlwaysClamp)) { config.VolumePercent = percent; markChanged(); }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(text["VolumeHint"]);
    }

    private static Vector2 ClampMiniPosition(Vector2 position, Vector2 viewport, Vector2 size) =>
        Vector2.Clamp(position, Vector2.Zero, Vector2.Max(Vector2.Zero, viewport - size));

    private bool FavoriteButton(bool selected)
    {
        var clicked = ImGui.Button("##favorite", new Vector2(22, 22));
        var center = (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) / 2;
        var color = ImGui.ColorConvertFloat4ToU32(selected ? Accent : Muted);
        var draw = ImGui.GetWindowDrawList();
        for (var i = 0; i < 10; i++)
        {
            Vector2 Point(int n) => center + new Vector2(MathF.Cos(n * MathF.PI / 5 - MathF.PI / 2), MathF.Sin(n * MathF.PI / 5 - MathF.PI / 2)) * (n % 2 == 0 ? 7 : 3);
            draw.AddLine(Point(i), Point((i + 1) % 10), color, selected ? 2 : 1);
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(selected ? text["RemoveFavorite"] : text["AddFavorite"]);
        return clicked;
    }

    private static unsafe bool TextInput(string label, ref string value, int capacity)
    {
        // Call the public native InputText API with a bounded UTF-8 buffer.
        // This avoids the internal InputTextEx path used by the string wrapper.
        Span<byte> buffer = stackalloc byte[capacity * 4 + 1];
        Span<byte> labelBuffer = stackalloc byte[Encoding.UTF8.GetByteCount(label) + 1];
        buffer.Clear(); labelBuffer.Clear();
        Encoding.UTF8.GetBytes(value.AsSpan(0, Math.Min(value.Length, capacity)), buffer);
        Encoding.UTF8.GetBytes(label, labelBuffer);
        fixed (byte* text = buffer)
        fixed (byte* id = labelBuffer)
        {
            if (ImGuiNative.InputText(id, text, (nuint)buffer.Length, ImGuiInputTextFlags.None, default, null) == 0) return false;
        }
        var length = buffer.IndexOf((byte)0);
        var decoded = Encoding.UTF8.GetString(buffer[..(length < 0 ? buffer.Length : length)]);
        value = decoded.Length <= capacity ? decoded : decoded[..capacity];
        return true;
    }
}
