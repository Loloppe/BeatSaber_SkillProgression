using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkillProgression.Core.Achievements;
using SkillProgression.Core.Maps;
using SkillProgression.Core.Model;
using SkillProgression.Core.Plays;
using SkillProgression.Core.Profiles;
using SkillProgression.Core.Progression;
using SkillProgression.Core.Scoring;
using SkillProgression.Data.BeatLeader;
using SkillProgression.Data.Model;
using SkillProgression.Data.Platforms;
using SkillProgression.Data.Plays;
using SkillProgression.Data.ScoreSaber;
using SkillProgression.Data.State;

namespace SkillProgression.Plugin.Services;

/// <summary>Everything the Training screen shows, computed off the main thread.</summary>
internal sealed class TrainingSnapshot
{
    public PlayerReport Report { get; init; } = new();
    public string FocusPath { get; init; } = "";
    public PathProgress? Focus { get; init; }
    /// <summary>True when the focus style has no progress yet and Next up shows starter maps.</summary>
    public bool Starter { get; init; }
    public IReadOnlyList<ShortTermStep> Steps { get; init; } = Array.Empty<ShortTermStep>();
    public IReadOnlyList<NextUpItem> NextUp { get; init; } = Array.Empty<NextUpItem>();
    /// <summary>Fresh-start calibration in progress on the focus style (D-040): Next up holds its single map.</summary>
    public CalibrationStatus? Calibration { get; init; }
    public DateTime? LastSyncUtc { get; init; }
    public bool Offline { get; init; }
    /// <summary>Achievements unlocked by this refresh (not retroactive): celebrated in the UI.</summary>
    public IReadOnlyList<Achievement> NewAchievements { get; init; } = Array.Empty<Achievement>();
    /// <summary>ScoreSaber pool without any ScoreSaber score (no profile, or none synced yet, D-062).</summary>
    public bool NoScoreSaberScores { get; init; }
    /// <summary>Style mix from ScoreSaber scores, weighted by SS pp ("YOUR STYLE" with the ScoreSaber pool).</summary>
    public StyleMix ScoreSaberStyleMix { get; init; } = new();
}

/// <summary>Achievements screen data.</summary>
internal sealed class ProgressOverview
{
    public IReadOnlyList<Achievement> Unlocked { get; init; } = Array.Empty<Achievement>();
    public ProgressSnapshot? Last { get; init; }
    public IReadOnlyList<ProgressSnapshot> Snapshots { get; init; } = Array.Empty<ProgressSnapshot>();
    /// <summary>Rank history per platform ("BeatLeader", "ScoreSaber", "AccSaber").</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<RankPoint>> RankHistories { get; init; } = new Dictionary<string, IReadOnlyList<RankPoint>>();
    /// <summary>Number of milestones per style (model).</summary>
    public IReadOnlyDictionary<string, int> MilestoneCounts { get; init; } = new Dictionary<string, int>();
}

/// <summary>
/// Orchestrates Data + Core for the plugin (docs/ARCHITECTURE.md). No Unity types: callers await it from the main
/// thread and get continuations back there (Unity's synchronization context); heavy work runs on the thread pool.
/// </summary>
internal sealed class ProgressionService
{
    private readonly string _dataDir;
    private readonly PlayLogStore _playLog;
    private readonly UserStateStore _stateStore;
    private readonly ScoreCache _scoreCache;
    /// <summary>Clears made from the game's Solo menu, scores only (D-049).</summary>
    private readonly SoloScoreStore _soloScores;
    /// <summary>
    /// Unranked PBs, synced with the ranked ones: progression on SS / AccSaber-ranked maps BeatLeader doesn't rank
    /// (D-054), Explore's Curated pool (D-045). The ranked catalog ignores maps ranked nowhere.
    /// </summary>
    private readonly ScoreCache _unrankedCache;
    private IReadOnlyList<PlayEvidence> _unrankedScores = Array.Empty<PlayEvidence>();
    /// <summary>Ranked ScoreSaber scores: evidence for the ScoreSaber-measured styles only (D-062).</summary>
    private readonly ScoreSaberScoreCache _scoreSaberCache;
    private IReadOnlyList<PlayEvidence> _scoreSaberScores = Array.Empty<PlayEvidence>();
    private readonly ScoreSaberClient _scoreSaber;
    private readonly BeatLeaderClient _beatLeader;
    private readonly PlatformStatsClient _platforms;
    /// <summary>Live per-map platform data for rows and cards (D-060).</summary>
    private readonly LiveMapClient _live;
    private ProgressionEngine? _engine;
    private ModelFile? _model;
    private IReadOnlyList<PlayEvidence> _beatLeaderScores = Array.Empty<PlayEvidence>();
    private readonly ProgressStore _progress;
    private IReadOnlyList<PlatformStats> _lastPlatforms = Array.Empty<PlatformStats>();
    private readonly object _progressLock = new();

    public UserState State { get; private set; }

    public ProgressionService(string dataDir, PlayLogStore playLog, BeatLeaderClient beatLeader, PlatformStatsClient platforms, LiveMapClient live,
        ScoreSaberClient scoreSaber)
    {
        _scoreSaber = scoreSaber;
        _scoreSaberCache = new ScoreSaberScoreCache(Path.Combine(dataDir, "scoresaber-scores.json"));
        _live = live;
        _dataDir = dataDir;
        _playLog = playLog;
        _beatLeader = beatLeader;
        _platforms = platforms;
        _stateStore = new UserStateStore(Path.Combine(dataDir, "state.json"));
        _scoreCache = new ScoreCache(Path.Combine(dataDir, "beatleader-scores.json"));
        _soloScores = new SoloScoreStore(Path.Combine(dataDir, "solo-scores.json"));
        _unrankedCache = new ScoreCache(Path.Combine(dataDir, "beatleader-unranked-scores.json"), ScoreType.Unranked);
        _progress = new ProgressStore(Path.Combine(dataDir, "progress.json"));
        State = _stateStore.Load();
    }

    /// <summary>A model map (ranked or curated), for pool flags and ratings in rows (D-060).</summary>
    public MapEntry? FindMap(MapKey key) => _engine != null && _engine.ExploreCatalog.TryGet(key, out var map) ? map : null;

    /// <summary>ScoreSaber / AccSaber curves for row values (D-060); null when they could not be loaded.</summary>
    public async Task<LiveCurves?> LiveCurvesAsync(CancellationToken ct = default)
    {
        try { return await Task.Run(() => _live.GetCurvesAsync(DateTime.UtcNow, ct), ct); }
        catch (Exception e) when (!(e is OperationCanceledException)) { Plugin.Log.Warn($"Platform curves failed: {e.Message}"); return null; }
    }

    /// <summary>Live platform data of a model map (D-060); null when unknown to the model or nothing could be fetched.</summary>
    public async Task<LiveMapInfo?> LiveMapAsync(MapKey key, CancellationToken ct = default)
    {
        if (FindMap(key) is not { } map) return null;
        try { return await Task.Run(() => _live.GetAsync(key, map, DateTime.UtcNow, ct), ct); }
        catch (Exception e) when (!(e is OperationCanceledException)) { Plugin.Log.Warn($"Live map data failed for {key}: {e.Message}"); return null; }
    }

    public string ModelPath => Path.Combine(_dataDir, "model.json.gz");

    public DateTime? LastSyncUtc => _scoreCache.LastSyncUtc;

    /// <summary>The next sync downloads everything: no ranked or no unranked PBs cached yet (unranked added by D-054).</summary>
    public bool NeedsFullImport => _scoreCache.LastSyncUtc == null || _unrankedCache.LastSyncUtc == null;

    public void SaveState() => _stateStore.Save(State);

    /// <summary>Changes the start mode (D-029: the UI asks for confirmation before calling this).</summary>
    public void SetStartMode(StartMode mode, DateTime nowUtc)
    {
        State.StartMode = mode;
        State.FreshStartUtc = mode == StartMode.Fresh ? nowUtc : null;
        State.Calibrations.Clear();
        SaveState();
    }

    /// <summary>
    /// Focuses a style, or an AccSaber track (D-061: saved apart, so each pool keeps its own focus). A ScoreSaber style
    /// (D-062) shares the style focus.
    /// </summary>
    public void SetFocus(string path)
    {
        path = ScoreSaberStyles.Style(path);
        if (AccSaberTracks.IsTrack(path)) State.AccSaberFocus = path;
        else State.FocusPath = path;
        if (!State.Paths.Contains(path)) State.Paths.Add(path);
        SaveState();
    }

    /// <summary>AccSaber pool: Training follows the AccSaber tracks instead of the styles (D-061).</summary>
    public void SetMapPool(MapPool pool)
    {
        State.MapPool = pool;
        SaveState();
    }

    /// <summary>Upload date filter (D-070), shared by Training and Explore: null = any date.</summary>
    public void SetUploadedSince(DateTime? since)
    {
        State.UploadedSinceUtc = since;
        SaveState();
    }

    /// <summary>Training's "Unplayed only" (D-071); Explore keeps its own Improve / Never played modes.</summary>
    public void SetUnplayedOnly(bool on)
    {
        State.UnplayedOnly = on;
        SaveState();
    }

    /// <summary>The saved recommendation filters on both catalogs (pools are set by each caller).</summary>
    private void ApplyFilters()
    {
        _engine!.Catalog.UploadedSince = State.UploadedSinceUtc;
        _engine.ExploreCatalog.UploadedSince = State.UploadedSinceUtc;
        _engine.Catalog.UnplayedOnly = State.UnplayedOnly;
    }

    /// <summary>
    /// The focus for the current pool: the saved AccSaber track with the AccSaber pool (else the track with the most AP),
    /// the saved style otherwise (else the suggested one). Null report = no suggestion (callers' own default).
    /// </summary>
    public string Focus(PlayerReport? report = null)
    {
        if (State.MapPool == MapPool.AccSaber)
            return !string.IsNullOrEmpty(State.AccSaberFocus) ? State.AccSaberFocus
                : report == null ? AccSaberTracks.TrueAcc
                : AccSaberTracks.All.OrderByDescending(t => report.Paths.TryGetValue(t, out var p) ? p.State.PathPp : 0).First();
        var style = !string.IsNullOrEmpty(State.FocusPath) ? State.FocusPath : report == null ? "" : SuggestFocus(report);
        // ScoreSaber pool (D-062): the same style, measured on ScoreSaber.
        return State.MapPool == MapPool.ScoreSaber && style.Length > 0 ? ScoreSaberStyles.Id(style) : style;
    }

    /// <summary>
    /// The ranked system + the style Training shows (snapshot focus: SS / AccSaber ids included): where a skip is made
    /// and what "Reset skips" clears (D-074).
    /// </summary>
    private string SkipScope(string focusPath) => UserState.SkipScope(State.MapPool, focusPath);

    public void Skip(MapKey map, string focusPath)
    {
        State.Skip(map, SkipScope(focusPath));
        // Skipping the calibration map: drop the pick so the next refresh chooses another one at the same level.
        foreach (var c in State.Calibrations.Values)
            if (c.Picks.Count > 0 && c.Picks[c.Picks.Count - 1].Map == map.ToString()) c.Picks.RemoveAt(c.Picks.Count - 1);
        SaveState();
    }

    /// <summary>Skips "Reset skips" would bring back for the ranked system + style shown (D-074).</summary>
    public int SkippedCount(string focusPath) => State.SkippedCount(SkipScope(focusPath));

    /// <summary>
    /// The maps skipped in the ranked system + style shown are recommended normally again (D-067, scoped by D-074; the
    /// UI asks for confirmation first).
    /// </summary>
    public void ResetSkips(string focusPath)
    {
        State.ResetSkips(SkipScope(focusPath));
        SaveState();
    }

    /// <summary>Loads the model (once), syncs BeatLeader PBs when importing, then analyses. Network failures fall back to the cache.</summary>
    public async Task<TrainingSnapshot> RefreshAsync(string playerId, bool sync, IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        if (State.PlayerId != playerId)
        {
            State.PlayerId = playerId;
            SaveState();
        }

        await EnsureEngineAsync(ct);
        _engine!.Catalog.Pool = State.MapPool;
        ApplyFilters();

        var offline = false;
        if (State.StartMode == StartMode.ImportBeatLeader || State.StartMode == StartMode.Fresh)
        {
            try
            {
                if (sync)
                {
                    // Ranked, unranked then ScoreSaber scores fill the import bar.
                    _beatLeaderScores = await _scoreCache.SyncAsync(_beatLeader, playerId, DateTime.UtcNow, ct,
                        Scaled(progress, 0, 0.4));
                    _unrankedScores = await _unrankedCache.SyncAsync(_beatLeader, playerId, DateTime.UtcNow, ct,
                        Scaled(progress, 0.4, 0.4));
                    await SyncScoreSaberAsync(playerId, Scaled(progress, 0.8, 0.2), ct);
                }
                else
                {
                    if (_beatLeaderScores.Count == 0) _beatLeaderScores = _scoreCache.Cached();
                    if (_unrankedScores.Count == 0) _unrankedScores = _unrankedCache.Cached();
                    if (_scoreSaberScores.Count == 0) _scoreSaberScores = _scoreSaberCache.Cached();
                }
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                Plugin.Log.Warn($"BeatLeader sync failed, using cached scores: {e.Message}");
                _beatLeaderScores = _scoreCache.Cached();
                _unrankedScores = _unrankedCache.Cached();
                _scoreSaberScores = _scoreSaberCache.Cached();
                offline = true;
            }
        }

        if (sync && !offline)
        {
            // History back-fill from each platform's API, once, so charts are not empty on day one.
            await BackfillAsync("BeatLeader", () => _beatLeader.GetRankHistoryAsync(playerId, cancellationToken: ct));
            await BackfillAsync("ScoreSaber", () => _platforms.GetScoreSaberHistoryAsync(playerId, ct));
            await BackfillAsync("AccSaber", () => _platforms.GetAccSaberHistoryAsync(playerId, ct));
        }

        return await Task.Run(() => Analyze(), ct);

        TrainingSnapshot Analyze()
        {
            var log = _playLog.ReadAll(out _);
            var evidence = Evidence(log);
            var skipped = State.SkippedKeys();
            _engine!.Catalog.StartedInPlugin = TrainingPlanner.StartedInPlugin(log, evidence.Concat(_scoreSaberScores));
            // AccSaber tracks too, whatever the pool: their milestones count as achievements (D-061).
            var report = _engine!.Analyze(evidence, Destinations.All.Concat(AccSaberTracks.All), Since, skipped: skipped);
            // ScoreSaber styles on ScoreSaber's own scores (D-062), whatever the pool, so their milestones accrue too.
            var ssEvidence = ScoreSaberEvidence(log);
            var ssReport = _engine.Analyze(ssEvidence, ScoreSaberStyles.All, Since, skipped: skipped);
            var ssMix = StyleMixCalculator.ComputeScoreSaber(ssEvidence.Where(e => Since == null || e.TimeUtc >= Since.Value)
                .Select(_engine.Catalog.Rate).Where(r => r != null).Select(r => r!), _model!.Thresholds);
            foreach (var kv in ssReport.Paths) report.Paths[kv.Key] = kv.Value;
            foreach (var kv in ssReport.Starters) report.Starters[kv.Key] = kv.Value;
            var newAchievements = TrackProgress(report, evidence);

            var focus = Focus(report);
            if (State.MapPool == MapPool.AccSaber && string.IsNullOrEmpty(State.AccSaberFocus))
            {
                State.AccSaberFocus = focus; // the suggestion sticks, so Explore and Achievements open on it too
                SaveState();
            }
            var focusEvidence = ScoreSaberStyles.IsSsPath(focus) ? ssEvidence : evidence;
            var (calibration, startLevel) = Calibrate(focus, report, log, focusEvidence);
            if (startLevel is double level && !report.Paths.ContainsKey(focus)
                && _engine.Analyze(focusEvidence, new[] { focus }, Since, new Dictionary<string, double> { [focus] = level }, skipped)
                    .Starters.TryGetValue(focus, out var levelled))
                report.Starters[focus] = levelled;
            report.Paths.TryGetValue(focus, out var path);
            var steps = StepSizer.StepsPerGap(log.Where(p => OnPath(p, focus)));
            // No progress on this style yet (fresh start / unplayed style): starter maps on the easier side.
            report.Starters.TryGetValue(focus, out var starter);
            return new TrainingSnapshot
            {
                Report = report,
                FocusPath = focus,
                Focus = calibration == null ? path : null,
                Starter = calibration == null && path == null && starter != null,
                Calibration = calibration,
                Steps = calibration == null ? path?.Objectives.Select(o => TrainingPlanner.Step(o, steps)).ToList() ?? new List<ShortTermStep>() : new List<ShortTermStep>(),
                NextUp = calibration != null ? CalibrationItems(calibration)
                    : path != null
                    ? TrainingPlanner.NextUp(path, log, skipped)
                    : TrainingPlanner.NextUpFromObjectives(starter != null ? new[] { starter } : Array.Empty<Objective>(), log, skipped),
                LastSyncUtc = _scoreCache.LastSyncUtc,
                Offline = offline,
                NewAchievements = newAchievements,
                NoScoreSaberScores = State.MapPool == MapPool.ScoreSaber && _scoreSaberScores.Count == 0,
                ScoreSaberStyleMix = ssMix,
            };
        }
    }

    /// <summary>Snapshot of today + achievement detection (approved list 2026-11-10). Runs on the thread pool.</summary>
    private IReadOnlyList<Achievement> TrackProgress(PlayerReport report, List<PlayEvidence> evidence)
    {
        if (report.Profile == null) return Array.Empty<Achievement>();
        var now = DateTime.UtcNow;
        var t = _model!.Thresholds;
        var rated = evidence.Where(e => Since == null || e.TimeUtc >= Since.Value)
            .Select(_engine!.Catalog.Rate).Where(r => r != null).Select(r => r!).ToList();
        var best = ProfileBuilder.BestPerMap(rated);
        var local = rated.Where(r => r.Evidence.Source == EvidenceSource.LocalPlayLog).ToList();
        var platforms = _lastPlatforms.Where(p => p.Rank is int)
            .Select(p => new PlatformRank { Platform = p.Platform, Category = p.Category, Rank = p.Rank!.Value,
                                            Points = p.Points ?? 0, Unit = p.Unit }).ToList();

        lock (_progressLock)
        {
            var snapshot = AchievementEngine.Snapshot(report, best, local, t, platforms, now);
            var found = AchievementEngine.Detect(_progress.LastSnapshot, snapshot, _progress.UnlockedIds(), now);
            _progress.Add(found);
            _progress.PutSnapshot(snapshot);
            // Today's official rank for each platform (AccSaber: overall) extends the API history.
            foreach (var r in platforms.Where(r => string.IsNullOrEmpty(r.Category) || r.Category == "Overall"))
                _progress.MergeRankHistory(r.Platform, new[] { new RankPoint { DateUtc = now.Date, Rank = r.Rank, Pp = r.Points } });
            _progress.Save();
            return found.Where(a => !a.Retroactive).ToList();
        }
    }

    private async Task BackfillAsync(string platform, Func<Task<IReadOnlyList<RankPoint>>> fetch)
    {
        lock (_progressLock)
            if (_progress.RankHistory(platform).Count > 1) return;
        try
        {
            var history = await fetch();
            lock (_progressLock) { _progress.MergeRankHistory(platform, history); _progress.Save(); }
        }
        catch (Exception e) when (!(e is OperationCanceledException)) { Plugin.Log.Warn($"{platform} history failed: {e.Message}"); }
    }

    public ProgressOverview Overview()
    {
        lock (_progressLock)
        {
            var last = _progress.LastSnapshot;
            return new ProgressOverview
            {
                Unlocked = _progress.Achievements.OrderByDescending(a => a.UnlockedUtc).ToList(),
                Last = last,
                Snapshots = _progress.Snapshots.ToList(),
                RankHistories = new[] { "BeatLeader", "ScoreSaber", "AccSaber" }
                    .ToDictionary(k => k, k => (IReadOnlyList<RankPoint>)_progress.RankHistory(k).ToList()),
                MilestoneCounts = _model?.Paths.ToDictionary(p => p.Destination, p => p.Waypoints.Count) ?? new Dictionary<string, int>(),
            };
        }
    }

    private DateTime? Since => State.StartMode == StartMode.Fresh ? State.FreshStartUtc : null;

    private List<PlayEvidence> Evidence(IReadOnlyList<PlayRecord> log) => _beatLeaderScores
        .Concat(_unrankedScores)
        .Concat(_soloScores.All())
        .Concat(log.Where(p => p.IsPass() && !p.Practice).Select(ToEvidence))
        .ToList();

    /// <summary>
    /// D-062 (user): ScoreSaber styles count ScoreSaber's own scores, plus plays made through the plugin (and Solo) until
    /// ScoreSaber has them; BeatLeader scores never count there.
    /// </summary>
    private List<PlayEvidence> ScoreSaberEvidence(IReadOnlyList<PlayRecord> log) => _scoreSaberScores
        .Concat(_soloScores.All())
        .Concat(log.Where(p => p.IsPass() && !p.Practice).Select(ToEvidence))
        .ToList();

    /// <summary>Evidence a path is measured on: ScoreSaber's for ScoreSaber styles, BeatLeader's otherwise.</summary>
    private List<PlayEvidence> EvidenceFor(string path, IReadOnlyList<PlayRecord> log) =>
        ScoreSaberStyles.IsSsPath(path) ? ScoreSaberEvidence(log) : Evidence(log);

    /// <summary>A player without a ScoreSaber profile just has no ScoreSaber scores; other failures keep the cache.</summary>
    private async Task SyncScoreSaberAsync(string playerId, IProgress<double>? progress, CancellationToken ct)
    {
        try { _scoreSaberScores = await _scoreSaberCache.SyncAsync(_scoreSaber, playerId, DateTime.UtcNow, ct, progress); }
        catch (ScoreSaberException) { _scoreSaberScores = Array.Empty<PlayEvidence>(); }
        catch (Exception e) when (!(e is OperationCanceledException))
        {
            Plugin.Log.Warn($"ScoreSaber sync failed, using cached scores: {e.Message}");
            _scoreSaberScores = _scoreSaberCache.Cached();
        }
    }

    private async Task EnsureEngineAsync(CancellationToken ct)
    {
        if (_engine != null) return;
        _model = await Task.Run(() => ModelLoader.Load(ModelPath), ct);
        _engine = new ProgressionEngine(_model);
        if (_beatLeaderScores.Count == 0) _beatLeaderScores = _scoreCache.Cached();
        if (_unrankedScores.Count == 0) _unrankedScores = _unrankedCache.Cached();
        if (_scoreSaberScores.Count == 0) _scoreSaberScores = _scoreSaberCache.Cached();
    }

    /// <summary>Maps a sync's 0..1 progress onto [start, start + length] of the overall bar.</summary>
    private static IProgress<double>? Scaled(IProgress<double>? progress, double start, double length) =>
        progress == null ? null : new ScaledProgress(progress, start, length);

    private sealed class ScaledProgress : IProgress<double>
    {
        private readonly IProgress<double> _inner;
        private readonly double _start, _length;

        public ScaledProgress(IProgress<double> inner, double start, double length)
        {
            _inner = inner;
            _start = start;
            _length = length;
        }

        public void Report(double value) => _inner.Report(_start + value * _length);
    }

    /// <summary>
    /// Explore side feature: a fresh list for a style, mode and difficulty offset (uses cached scores). The pool is
    /// Explore's own choice: a ranked pool (shared with Training) or Curated (D-045).
    /// </summary>
    public async Task<(ExploreResult result, int[] counts)> ExploreAsync(string path, ExploreMode mode, int offset, int seed,
        MapPool pool, int count = Explorer.DefaultCount, CancellationToken ct = default) =>
        await ExploreCoreAsync(path, mode, offset, seed, pool, count, randomPick: true, ct);

    /// <summary>A clear from the Solo menu (D-049): kept as a score only, used as evidence until BeatLeader has it.</summary>
    public void AddSoloScore(PlayEvidence play) => _soloScores.Add(play);

    /// <summary>Saves the Explore settings (mode, style, pool, slider) the Solo tab is rebuilt from (D-049).</summary>
    public void SetToImprove(ExploreMode mode, string path, MapPool pool, int offset)
    {
        State.ToImprove = new ToImproveSettings { Mode = mode, Path = path, Pool = pool, Offset = offset };
        SaveState();
    }

    /// <summary>
    /// The Solo tab (D-049): Explore's list for the saved mode and settings, top candidates in order (no
    /// shuffle, so it only changes when scores do). Empty until settings were saved from Explore.
    /// </summary>
    public async Task<IReadOnlyList<ExploreItem>> ToImproveAsync(int count = Explorer.DefaultCount, CancellationToken ct = default)
    {
        if (State.ToImprove is not { } s || string.IsNullOrEmpty(s.Path)) return Array.Empty<ExploreItem>();
        var (result, _) = await ExploreCoreAsync(s.Path, s.Mode, s.Offset, 0, s.Pool, count, randomPick: false, ct);
        return result.Items;
    }

    /// <summary>Explore lists and "To improve" rebuilds share the Explore catalog's pool setting: one at a time.</summary>
    private readonly SemaphoreSlim _exploreLock = new(1, 1);

    private async Task<(ExploreResult result, int[] counts)> ExploreCoreAsync(string path, ExploreMode mode, int offset, int seed,
        MapPool pool, int count, bool randomPick, CancellationToken ct)
    {
        await _exploreLock.WaitAsync(ct);
        try { return await ExploreLockedAsync(path, mode, offset, seed, pool, count, randomPick, ct); }
        finally { _exploreLock.Release(); }
    }

    private async Task<(ExploreResult result, int[] counts)> ExploreLockedAsync(string path, ExploreMode mode, int offset, int seed,
        MapPool pool, int count, bool randomPick, CancellationToken ct)
    {
        await EnsureEngineAsync(ct);
        _engine!.Catalog.Pool = State.MapPool; // Training's pool, for Training's level below
        var catalog = _engine.ExploreCatalog;
        catalog.Pool = pool;
        ApplyFilters();
        return await Task.Run(() =>
        {
            var log = _playLog.ReadAll(out _);
            var all = EvidenceFor(path, log);
            // D-047: slider 0 = the difficulty Training works at on this style (same evidence, ranked maps only); after a
            // fresh start, starter maps aim at the calibrated level as in Training.
            var startLevel = FreshStartLevel(path, log, all);
            var report = _engine!.Analyze(all, new[] { path }, Since,
                startLevel is double s ? new Dictionary<string, double> { [path] = s } : null);
            var level = Explorer.TrainingLevel(report, path);
            // Unranked PBs on maps ranked nowhere count here only (Curated, D-045).
            var rated = all.Where(e => Since == null || e.TimeUtc >= Since.Value)
                .Select(catalog.Rate).Where(r => r != null).Select(r => r!).ToList();
            var best = ProfileBuilder.BestPerMap(rated);
            return (Explorer.Suggest(path, mode, offset, best, _model!, catalog, seed, count, level, randomPick),
                    Explorer.Counts(path, mode, best, _model!, catalog, level));
        }, ct);
    }

    /// <summary>
    /// Fresh start (D-040), read-only (Explore, D-047): the level a style's starter maps aim at — the calibration estimate
    /// once done, the level of the next calibration map while it runs, the cautious level when skipped — as
    /// <see cref="Calibrate"/> gives Training, without picking maps. Null outside a fresh start or without an old level.
    /// </summary>
    private double? FreshStartLevel(string path, IReadOnlyList<PlayRecord> log, List<PlayEvidence> evidence)
    {
        if (State.StartMode != StartMode.Fresh) return null;
        if (!_engine!.Analyze(evidence, new[] { path }).Paths.TryGetValue(path, out var old)) return null;
        var oldLevel = old.State.Difficulty;
        if (State.Calibrations.TryGetValue(path, out var c) && c.Skipped) return Calibrator.CautiousLevel(oldLevel);
        var status = Calibrator.Status(oldLevel, Calibrator.Bottom(path, _model!, _engine.Catalog) ?? 0, State.CalibrationPicks(path), log);
        return status.Done ? status.Estimate : status.Level;
    }

    public async Task<IReadOnlyList<PlatformStats>> GetPlatformStatsAsync(string playerId, CancellationToken ct = default)
    {
        _lastPlatforms = await _platforms.GetAllAsync(playerId, ct);
        return _lastPlatforms;
    }

    /// <summary>Main established style, else the strongest leaning (D-008: inferred, the player can switch).</summary>
    /// <summary>
    /// Fresh-start calibration of the focus style (D-040). Returns the status while it runs, or the level starter maps
    /// should aim at (calibrated estimate, or a cautious one when skipped / not needed). Nothing without an old level.
    /// </summary>
    private (CalibrationStatus? status, double? startLevel) Calibrate(string focus, PlayerReport report, IReadOnlyList<PlayRecord> log,
        List<PlayEvidence> evidence)
    {
        if (State.StartMode != StartMode.Fresh) return (null, null);
        // Old level = the style's difficulty from the full history (BeatLeader PBs before the fresh start included).
        if (!_engine!.Analyze(evidence, new[] { focus }).Paths.TryGetValue(focus, out var old)) return (null, null);
        var oldLevel = old.State.Difficulty;
        var picks = State.CalibrationPicks(focus);
        var skipped = State.Calibrations.TryGetValue(focus, out var c) && c.Skipped;
        // Only from the start: a style that already has progress since the fresh start doesn't need it.
        if (skipped || (picks.Count == 0 && report.Paths.ContainsKey(focus))) return (null, Calibrator.CautiousLevel(oldLevel));

        var bottom = Calibrator.Bottom(focus, _model!, _engine.Catalog) ?? 0;
        var status = Calibrator.Status(oldLevel, bottom, picks, log);
        if (status.Done) return (null, status.Estimate);
        if (status.Current == null)
        {
            var exclude = State.SkippedKeys();
            foreach (var p in picks) exclude.Add(p.Map);
            var pick = Calibrator.Pick(focus, status.Level, _model!, _engine.Catalog, exclude, DateTime.UtcNow, _engine.OldPeers(evidence));
            if (pick == null) return (null, Calibrator.CautiousLevel(oldLevel));
            State.AddCalibrationPick(focus, pick);
            SaveState();
            status = Calibrator.Status(oldLevel, bottom, State.CalibrationPicks(focus), log);
        }
        return (status, null);
    }

    /// <summary>A plugin play on a map of this style (effective ratings, speed modifiers included).</summary>
    private bool OnPath(PlayRecord p, string path) =>
        p.Hash.Length > 0 && p.Difficulty.Length > 0
        && _engine!.Catalog.Rate(ToEvidence(p)) is { } rated && PathRules.IsRelevant(path, rated, _model!.Thresholds);

    private List<NextUpItem> CalibrationItems(CalibrationStatus status)
    {
        var pick = status.Current;
        if (pick == null || !_engine!.Catalog.TryGet(pick.Map, out var map)) return new List<NextUpItem>();
        return new List<NextUpItem>
        {
            new()
            {
                Kind = ObjectiveKind.Push,
                TargetAccuracy = pick.TargetAccuracy,
                Recommendation = new MapRecommendation
                {
                    Map = pick.Map, Name = map.Name, Mapper = map.Mapper, AxisRating = pick.Axis, Stars = map.Ratings[""].Stars, Njs = map.Njs, Nps = map.Nps,
                    TargetAccuracy = pick.TargetAccuracy,
                },
            },
        };
    }

    private static string SuggestFocus(PlayerReport report)
    {
        if (report.StyleMix.Established.Count > 0) return report.StyleMix.Main;
        return report.Leaning.Count > 0 ? report.Leaning.OrderByDescending(kv => kv.Value).First().Key : Destinations.Midspeed;
    }

    /// <summary>NF is left out like on BeatLeader: evidence is passes only (<see cref="PlayRecord.IsPass"/>, energy never
    /// reached 0); the path-relevance check also rates other plays, where NF doesn't matter.</summary>
    private static PlayEvidence ToEvidence(PlayRecord p) =>
        new(new MapKey(p.Hash, p.Characteristic, p.Difficulty), p.Accuracy, NoFail.PassModifiers(p.Modifiers), p.PlayedAtUtc, EvidenceSource.LocalPlayLog);
}
