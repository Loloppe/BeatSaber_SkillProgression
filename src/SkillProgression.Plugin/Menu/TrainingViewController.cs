using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HMUI;
using Reactive;
using SkillProgression.Core.Maps;
using SkillProgression.Core.Model;
using SkillProgression.Core.Plays;
using SkillProgression.Core.Profiles;
using SkillProgression.Core.Progression;
using SkillProgression.Data.State;
using SkillProgression.Plugin.Gameplay;
using SkillProgression.Plugin.Services;
using SkillProgression.Plugin.Solo;
using SkillProgression.Plugin.UI;
using Zenject;

namespace SkillProgression.Plugin.Menu;

/// <summary>
/// Hosts the Training view and wires it to the services. Runs on the Unity main thread; awaits come back here.
/// </summary>
internal class TrainingViewController : ViewController
{
    [Inject] private readonly ProgressionService _service = null!;
    [Inject] private readonly LevelLauncher _launcher = null!;
    [Inject] private readonly MapDownloader _downloader = null!;
    [InjectOptional] private readonly IPlatformUserModel? _platformUserModel = null;
    [Inject] private readonly MapSelection _selection = null!;
    [Inject] private readonly ToSoloHandoff _handoff = null!;
    private LiveRowData? _liveData;
    private LiveRowData _live => _liveData ??= new LiveRowData(_service);

    /// <summary>Asks the flow to open the Solo menu with this level selected ("To Solo", D-057).</summary>
    public Action<SelectLevelCategoryViewController.LevelCategory, BeatmapLevelPack, BeatmapLevel, BeatmapKey>? SoloRequested { get; set; }

    internal Action? ExploreRequested { get; set; }
    internal Action? AchievementsRequested { get; set; }

    private TrainingView? _view;
    private TrainingSnapshot? _snapshot;
    private string? _playerId;
    /// <summary>What "Confirm" on the confirmation screen does.</summary>
    private Action? _pendingConfirm;
    private bool _synced;

    /// <summary>
    /// The next load syncs with BeatLeader (incremental: scores since the last sync). Called each time the plugin is
    /// opened from the main menu; coming back from Explore / Achievements inside the plugin doesn't resync.
    /// </summary>
    public void SyncOnNextLoad() => _synced = false;

    public override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
    {
        if (firstActivation)
        {
            _view = new TrainingView
            {
                OnChooseStart = importBeatLeader => ChooseStart(importBeatLeader ? StartMode.ImportBeatLeader : StartMode.Fresh),
                OnFocusChanged = ChangeFocus,
                OnPoolChanged = ChangePool,
                OnUploadedSinceChanged = ChangeUploadedSince,
                OnUnplayedOnlyChanged = ChangeUnplayedOnly,
                OnSelect = row => _selection.Select(row.Map, preview: true),
                OnPlay = row => Play(row, toSolo: false),
                OnToSolo = row => Play(row, toSolo: true),
                OnSkip = Skip,
                OnRequestStartChange = RequestStartChange,
                OnRequestResetSkips = RequestResetSkips,
                OnConfirm = Confirm,
                OnOpenExplore = () => ExploreRequested?.Invoke(),
                OnOpenAchievements = () => AchievementsRequested?.Invoke(),
            };
            _view.Use(transform);
            _view.WithRectExpand();
            _selection.Changed += MarkSelected;
        }

        if (addedToHierarchy) _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_view == null) return;
        try
        {
            _view.Screen.Value = TrainingScreen.Loading;
            _view.Message.Value = "Loading your profile";
            if (_playerId == null && _platformUserModel != null)
                _playerId = (await _platformUserModel.GetUserInfo(CancellationToken.None))?.platformUserId;
            if (string.IsNullOrEmpty(_playerId))
            {
                ShowError("Could not identify your account.");
                return;
            }

            if (_service.State.StartMode == StartMode.Unset)
            {
                Plugin.Log.Info("No start mode yet: asking how to start.");
                _view.Screen.Value = TrainingScreen.ChooseStart;
                return;
            }

            await RefreshAsync(sync: !_synced, showImport: _service.NeedsFullImport && _service.State.StartMode == StartMode.ImportBeatLeader);
            _synced = true;
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e);
            ShowError(e is System.IO.FileNotFoundException
                ? $"Model file missing: {_service.ModelPath}"
                : "Something went wrong while loading. See the log for details.");
        }
    }

    private async Task RefreshAsync(bool sync, bool showImport = false)
    {
        if (_view == null || _playerId == null) return;
        _view.Busy.Value = true;
        if (showImport)
        {
            // First import can take a while: full-screen progress (user request).
            _view.Screen.Value = TrainingScreen.Loading;
            _view.Message.Value = "Importing your BeatLeader and ScoreSaber scores";
            _view.ImportProgress.Value = 0f;
            _view.Importing.Value = true;
        }
        else if (sync && _view.Screen.Value != TrainingScreen.Training)
        {
            // From the first-run question or a confirmation (start fresh): the status line below is on the hidden
            // Training screen, so show the loading screen instead of leaving the question up while it syncs.
            _view.Screen.Value = TrainingScreen.Loading;
            _view.Message.Value = "Syncing with BeatLeader";
        }
        else if (sync)
        {
            _view.Status.Value = "Syncing with BeatLeader";
            _view.Working.Value = true;
        }
        // Progress<T> captures the Unity main-thread context: reports arrive on the main thread.
        var progress = new Progress<double>(p => _view.ImportProgress.Value = (float)p);
        try
        {
            _snapshot = await _service.RefreshAsync(_playerId, sync, progress);
        }
        finally
        {
            _view.Importing.Value = false;
            _view.Working.Value = false;
            _view.Busy.Value = false;
        }
        Show(_snapshot);
        if (sync) _view.Status.Value = _snapshot.Offline ? "Offline — using cached scores." : "";
    }

    private void Show(TrainingSnapshot s)
    {
        if (_view == null) return;
        _view.Screen.Value = TrainingScreen.Training;
        if (AccSaberTracks.IsTrack(s.FocusPath)) _view.TrackFocus.Value = s.FocusPath;
        else _view.Focus.Value = ScoreSaberStyles.Style(s.FocusPath);
        _view.Pool.Value = _service.State.MapPool;
        _view.SetUploadedSince(_service.State.UploadedSinceUtc);
        _view.UnplayedOnly.Value = _service.State.UnplayedOnly;
        if (s.Calibration is { } c)
        {
            _view.Milestone.Value = Format.CalibrationTitle(c);
            _view.HasProgress.Value = true;
            _view.Progress.Value = (float)(c.Step - 1) / c.Total;
            _view.Steps.Value = Format.CalibrationLast(c);
            _view.StepsNote.Value = "";
        }
        else
        {
            _view.Milestone.Value = Format.Milestone(s.Focus, s.Starter);
            _view.HasProgress.Value = s.Focus != null;
            _view.Progress.Value = (float)(s.Focus?.ProgressToNext ?? 0);
            _view.Steps.Value = Format.Steps(s.FocusPath, s.Focus?.State, s.Steps);
            _view.StepsNote.Value = Format.StepsNote(s.FocusPath, s.Focus?.State, s.Steps);
        }
        _view.NextUp.Value = Rows(s);
        _selection.Offer(s.NextUp.Select(n => n.Recommendation.Map).ToList());
        _live.Load(s.NextUp.Select(n => n.Recommendation.Map), () => RefreshRows(keepDownloading: true));
        if (s.NoScoreSaberScores)
            _view.Status.Value = "No ScoreSaber scores found - starting from easier maps.";
        else if (s.NextUp.Count == 0)
            _view.Status.Value = NoMaps;
        // A filter / pool / style change brought maps back: the line no longer applies (other messages, e.g. a play
        // result, stay).
        else if (_view.Status.Value == NoMaps)
            _view.Status.Value = "";
    }

    private const string NoMaps = "No maps to recommend for this style right now.";

    private void ShowError(string message)
    {
        if (_view == null) return;
        _view.Screen.Value = TrainingScreen.Error;
        _view.Message.Value = message;
    }

    private async void ChooseStart(StartMode mode)
    {
        Plugin.Log.Info($"Start mode chosen: {mode}");
        try
        {
            _service.SetStartMode(mode, DateTime.UtcNow);
            await RefreshAsync(sync: true, showImport: mode == StartMode.ImportBeatLeader && _service.NeedsFullImport);
        }
        catch (Exception e) { Plugin.Log.Error(e); ShowError("Loading failed. See the log for details."); }
    }

    private void RequestStartChange()
    {
        if (_view == null) return;
        var mode = _service.State.StartMode == StartMode.Fresh ? StartMode.ImportBeatLeader : StartMode.Fresh;
        _view.ConfirmText.Value = mode == StartMode.Fresh
            ? "Start fresh from now? Your score history (BeatLeader, ScoreSaber, AccSaber) will be ignored."
            : "Import your scores? Your full history (BeatLeader, ScoreSaber, AccSaber) will be used again.";
        _pendingConfirm = () => ChooseStart(mode);
        _view.Screen.Value = TrainingScreen.Confirm;
    }

    private void RequestResetSkips()
    {
        if (_view == null || _snapshot is not { } s) return;
        // Only the ranked system + style shown (D-074).
        var focus = s.FocusPath;
        var count = _service.SkippedCount(focus);
        var where = SkipScopeName(focus);
        if (count == 0)
        {
            _view.Status.Value = $"You haven't skipped any maps in {where}.";
            return;
        }
        _view.ConfirmText.Value = count == 1
            ? $"Bring back the map you skipped in {where}? It can be recommended again like any other map."
            : $"Bring back the {count} maps you skipped in {where}? They can be recommended again like any other map.";
        _pendingConfirm = () => ResetSkips(focus);
        _view.Screen.Value = TrainingScreen.Confirm;
    }

    /// <summary>"Midspeed (Any ranked)", "Speed (ScoreSaber)", "True Acc (AccSaber)".</summary>
    private string SkipScopeName(string focusPath)
    {
        var pool = _service.State.MapPool switch
        {
            Core.Model.MapPool.AnyRanked => "Any ranked",
            var p => p.ToString(),
        };
        return $"{ScoreSaberStyles.Style(focusPath)} ({pool})";
    }

    private async void ResetSkips(string focusPath)
    {
        _service.ResetSkips(focusPath);
        try { await RefreshAsync(sync: false); }
        catch (Exception e) { Plugin.Log.Error(e); }
        if (_view != null && _snapshot?.NextUp.Count > 0) _view.Status.Value = "Skipped maps can be recommended again.";
    }

    private void Confirm(bool confirmed)
    {
        var action = _pendingConfirm;
        _pendingConfirm = null;
        if (confirmed && action != null) action();
        else if (_snapshot != null) Show(_snapshot);
    }

    private async void ChangeFocus(string path)
    {
        if (_snapshot != null && path == _snapshot.FocusPath) return;
        _service.SetFocus(path);
        try { await RefreshAsync(sync: false); }
        catch (Exception e) { Plugin.Log.Error(e); }
    }

    private async void ChangePool(Core.Model.MapPool pool)
    {
        _service.SetMapPool(pool);
        try { await RefreshAsync(sync: false); }
        catch (Exception e) { Plugin.Log.Error(e); }
    }

    private async void ChangeUploadedSince(DateTime? since)
    {
        _service.SetUploadedSince(since);
        try { await RefreshAsync(sync: false); }
        catch (Exception e) { Plugin.Log.Error(e); }
    }

    private async void ChangeUnplayedOnly(bool on)
    {
        _service.SetUnplayedOnly(on);
        try { await RefreshAsync(sync: false); }
        catch (Exception e) { Plugin.Log.Error(e); }
    }

    private async void Skip(MapRow row)
    {
        if (_snapshot == null) return;
        _service.Skip(row.Map, _snapshot.FocusPath);
        try { await RefreshAsync(sync: false); }
        catch (Exception e) { Plugin.Log.Error(e); }
    }

    /// <param name="toSolo">"To Solo" (D-057): hand the map to the Solo menu instead of starting it.</param>
    private async void Play(MapRow row, bool toSolo)
    {
        if (_view == null || _snapshot == null) return;
        var item = _snapshot.NextUp.FirstOrDefault(n => n.Recommendation.Map.Equals(row.Map));
        if (item == null) return;
        try
        {
            _view.Busy.Value = true;
            if (!MapDownloader.IsDownloaded(row.Map.Hash))
            {
                _view.Status.Value = $"Downloading {row.Name}";
                _view.Working.Value = true;
                _view.NextUp.Value = _view.NextUp.Value.Select(r => r.Map.Equals(row.Map) ? r with { PlayText = "Downloading" } : r).ToList();
                try { await _downloader.DownloadAsync(row.Map.Hash); }
                finally { _view.Working.Value = false; }
                _view.Status.Value = "Starting";
            }

            if (toSolo)
            {
                var handoffError = _handoff.Prepare(row.Map, item.TargetAccuracy, out var level, out var key);
                _view.Busy.Value = false;
                RefreshRows();
                _view.Status.Value = handoffError ?? "";
                if (handoffError == null)
                    SoloRequested?.Invoke(SelectLevelCategoryViewController.LevelCategory.All, SongCore.Loader.CustomLevelsPack, level, key);
                return;
            }

            var calibrating = _snapshot.Calibration != null;
            var error = _launcher.Start(row.Map, record => OnLevelFinished(item, record, calibrating), item.TargetAccuracy);
            if (error != null)
            {
                _view.Status.Value = error;
                _view.Busy.Value = false;
                RefreshRows();
            }
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e);
            _view.Status.Value = "Could not start this map. See the log for details.";
            _view.Busy.Value = false;
            RefreshRows();
        }
    }

    /// <summary>Rebuilds the Next up rows, resetting a "Downloading" button and showing newly downloaded maps.</summary>
    /// <param name="keepDownloading">Live data arrived (D-060): keep a running download's button.</param>
    private void RefreshRows(bool keepDownloading = false)
    {
        if (_view == null || _snapshot is not { } s) return;
        var downloading = !keepDownloading ? new List<MapKey>() : _view.NextUp.Value.Where(r => r.PlayText == "Downloading").Select(r => r.Map).ToList();
        _view.NextUp.Value = Rows(s).Select(r => downloading.Contains(r.Map) ? r with { PlayText = "Downloading" } : r).ToList();
    }

    private List<MapRow> Rows(TrainingSnapshot s)
    {
        var pool = MapPools.Effective(_service.State.MapPool, s.FocusPath);
        return s.NextUp.Select(n => Format.Row(s.FocusPath, n, MapDownloader.IsDownloaded(n.Recommendation.Map.Hash),
            _live.Context(n.Recommendation.Map, pool)) with { Selected = n.Recommendation.Map.Equals(_selection.Current) }).ToList();
    }

    /// <summary>The selected map changed (D-075): re-highlight the rows.</summary>
    private void MarkSelected()
    {
        if (_view == null) return;
        _view.NextUp.Value = _view.NextUp.Value.Select(r => r with { Selected = r.Map.Equals(_selection.Current) }).ToList();
    }

    private async void OnLevelFinished(NextUpItem item, PlayRecord? record, bool calibrating)
    {
        if (_view == null) return;
        _view.Busy.Value = false;
        var result = calibrating ? Format.CalibrationResult(item, record) : Format.Result(item, record);
        _view.Status.Value = result;
        try { await RefreshAsync(sync: false); }
        catch (Exception e) { Plugin.Log.Error(e); }
        _view.Status.Value = result + Format.Unlocks(_snapshot?.NewAchievements); // refresh may overwrite the line
    }
}
