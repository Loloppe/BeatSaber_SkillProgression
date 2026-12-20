using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HMUI;
using Reactive;
using SkillProgression.Core.Maps;
using SkillProgression.Core.Model;
using SkillProgression.Core.Plays;
using SkillProgression.Core.Profiles;
using SkillProgression.Core.Progression;
using SkillProgression.Plugin.Gameplay;
using SkillProgression.Plugin.Services;
using SkillProgression.Plugin.Solo;
using SkillProgression.Plugin.UI;
using Zenject;

namespace SkillProgression.Plugin.Menu;

/// <summary>
/// Explore side feature (user request 2026-11-10). Independent of the Training objectives, but plays go through the
/// same launcher and play log, so they can still complete a milestone or step.
/// </summary>
internal class ExploreViewController : ViewController
{
    [Inject] private readonly ProgressionService _service = null!;
    [Inject] private readonly LevelLauncher _launcher = null!;
    [Inject] private readonly MapDownloader _downloader = null!;
    [Inject] private readonly ToImproveTab _toImprove = null!;
    [Inject] private readonly ToSoloHandoff _handoff = null!;
    [Inject] private readonly MapSelection _selection = null!;
    private LiveRowData? _liveData;
    private LiveRowData _live => _liveData ??= new LiveRowData(_service);

    /// <summary>Asks the flow to open the Solo menu on a level category with this level selected (D-049, D-057).</summary>
    public Action<SelectLevelCategoryViewController.LevelCategory, BeatmapLevelPack, BeatmapLevel, BeatmapKey>? SoloRequested { get; set; }

    private ExploreView? _view;
    private List<ExploreItem> _items = new();
    private int _seed = Environment.TickCount;
    private int _requestId;
    /// <summary>Curated picked in Explore (session only; Training keeps its ranked pool, D-045).</summary>
    private bool _curated;

    public override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
    {
        if (firstActivation)
        {
            _view = new ExploreView
            {
                OnSelect = row => _selection.Select(row.Map, preview: true),
                OnChanged = () => _ = LoadAsync(), OnNewList = NewList, OnPlay = row => Play(row, toSolo: false), OnToSolo = row => Play(row, toSolo: true), OnOpenInSolo = OpenInSolo,
                OnPoolChanged = pool =>
                {
                    _curated = pool == MapPool.Curated;
                    if (!_curated) _service.SetMapPool(pool);
                    // AccSaber swaps the styles for its tracks and back (D-061); ScoreSaber measures the same style there (D-062).
                    var current = _view!.Style.Value;
                    _view.Select(pool == MapPool.AccSaber
                        ? AccSaberTracks.IsTrack(current) ? current : DefaultStyle(pool)
                        : AccSaberTracks.IsTrack(current) ? DefaultStyle(pool)
                        : pool == MapPool.ScoreSaber ? ScoreSaberStyles.Id(ScoreSaberStyles.Style(current))
                        : ScoreSaberStyles.Style(current));
                    _ = LoadAsync();
                },
                OnUploadedSinceChanged = since => { _service.SetUploadedSince(since); _ = LoadAsync(); },
            };
            _view.Use(transform);
            _view.WithRectExpand();
            _selection.Changed += MarkSelected;
        }

        if (addedToHierarchy && _view != null)
        {
            _view.Pool.Value = _curated ? MapPool.Curated : _service.State.MapPool;
            _view.SetUploadedSince(_service.State.UploadedSinceUtc);
            _view.Select(DefaultStyle(_view.Pool.Value));
            _ = LoadAsync();
        }
    }

    /// <summary>Training's focus for the pool: its AccSaber track with AccSaber (D-061), else its style.</summary>
    private string DefaultStyle(MapPool pool)
    {
        if (pool == MapPool.AccSaber)
            return AccSaberTracks.IsTrack(_service.State.AccSaberFocus) ? _service.State.AccSaberFocus : AccSaberTracks.TrueAcc;
        var focus = _service.State.FocusPath;
        var style = string.IsNullOrEmpty(focus) ? Destinations.Midspeed : focus;
        return pool == MapPool.ScoreSaber ? ScoreSaberStyles.Id(style) : style;
    }

    private void NewList()
    {
        _seed++;
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_view == null) return;
        var request = ++_requestId;
        _view.Working.Value = true;
        _view.Status.Value = "Finding maps";
        try
        {
            var (result, counts) = await _service.ExploreAsync(_view.Style.Value, _view.Mode.Value, _view.Offset.Value, _seed, _view.Pool.Value, ExploreView.MaxRows);
            if (request != _requestId) return; // a newer request (slider moved) superseded this one
            var items = result.Items;
            _items = items;
            _view.Counts.Value = Format.ExploreCounts(counts, _view.Offset.Value, _view.Mode.Value);
            _view.Range.Value = Format.ExploreRange(_view.Style.Value, result);
            _view.Rows.Value = Rows(items);
            _selection.Offer(items.Select(i => i.Map).ToList());
            _live.Load(items.Select(i => i.Map), () => RefreshRows(keepDownloading: true));
            _view.Status.Value = items.Count == 0
                ? (_view.Mode.Value == ExploreMode.Improve ? "No scores to improve at this difficulty - try another one." : "No new maps at this difficulty - try another one.")
                : "";
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e);
            if (request == _requestId) _view.Status.Value = "Could not build a list. See the log for details.";
        }
        finally
        {
            if (request == _requestId) _view.Working.Value = false;
        }
    }

    /// <summary>
    /// D-049: saves these settings (Improve a score or Never played) as the source of the Solo tab, downloads its missing
    /// maps, rebuilds the tab and opens Solo on it with the first map selected.
    /// </summary>
    private async void OpenInSolo()
    {
        if (_view == null) return;
        try
        {
            _view.Busy.Value = true;
            _view.Working.Value = true;
            _view.Status.Value = "Preparing the Solo tab";
            _service.SetToImprove(_view.Mode.Value, _view.Style.Value, _view.Pool.Value, _view.Offset.Value);
            var items = await _service.ToImproveAsync();
            var failed = await _downloader.DownloadAllAsync(items.Select(i => (i.Map.Hash, i.Name)),
                name => _view.Status.Value = $"Downloading {name}");
            foreach (var (name, error) in failed) Plugin.Log.Warn($"Could not download {name} for the Solo tab: {error.Message}");
            await _toImprove.RebuildAsync();
            var first = items.Select(i => (item: i, level: SongCore.Loader.GetLevelByHash(i.Map.Hash))).FirstOrDefault(x => x.level != null);
            var pack = _toImprove.Pack;
            if (pack == null || first.level == null)
            {
                _view.Status.Value = _view.Mode.Value == ExploreMode.Improve
                    ? "No scores to improve here - try another difficulty." : "No new maps here - try another difficulty.";
                return;
            }
            var key = first.level.GetBeatmapKeys().FirstOrDefault(k =>
                string.Equals(k.beatmapCharacteristic.serializedName, first.item.Map.Characteristic, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(k.difficulty.ToString(), first.item.Map.Difficulty, StringComparison.OrdinalIgnoreCase));
            _view.Status.Value = "";
            SoloRequested?.Invoke(ToImproveTab.Category, pack, first.level, key);
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e);
            _view.Status.Value = "Could not open the Solo tab. See the log for details.";
        }
        finally
        {
            _view.Working.Value = false;
            _view.Busy.Value = false;
        }
    }

    /// <param name="toSolo">"To Solo" (D-057): hand the map to the Solo menu instead of starting it.</param>
    private async void Play(MapRow row, bool toSolo)
    {
        if (_view == null) return;
        var item = _items.FirstOrDefault(i => i.Map.Equals(row.Map));
        if (item == null) return;
        try
        {
            _view.Busy.Value = true;
            if (!MapDownloader.IsDownloaded(row.Map.Hash))
            {
                _view.Status.Value = $"Downloading {row.Name}";
                _view.Working.Value = true;
                _view.Rows.Value = _view.Rows.Value.Select(r => r.Map.Equals(row.Map) ? r with { PlayText = "Downloading" } : r).ToList();
                try { await _downloader.DownloadAsync(row.Map.Hash); }
                finally { _view.Working.Value = false; }
            }

            if (toSolo)
            {
                HandOff(row.Map, item.ExpectedAccuracy);
                return;
            }
            var error = _launcher.Start(row.Map, record => OnLevelFinished(item, record), item.ExpectedAccuracy);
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

    private void HandOff(MapKey map, double target)
    {
        var error = _handoff.Prepare(map, target, out var level, out var key);
        _view!.Busy.Value = false;
        RefreshRows();
        if (error != null)
        {
            _view.Status.Value = error;
            return;
        }
        _view.Status.Value = "";
        SoloRequested?.Invoke(SelectLevelCategoryViewController.LevelCategory.All, SongCore.Loader.CustomLevelsPack, level, key);
    }

    private void OnLevelFinished(ExploreItem item, PlayRecord? record)
    {
        if (_view == null) return;
        _view.Busy.Value = false;
        // Never played (user, 2026-11-22): a clear is a score now, whatever the accuracy, so the map leaves the list
        // (same rule as the evidence: passes outside practice).
        if (_view.Mode.Value == ExploreMode.NewMaps && record != null && record.IsPass() && !record.Practice)
            _items = _items.Where(i => !i.Map.Equals(item.Map)).ToList();
        RefreshRows();
        _view.Status.Value = Format.ExploreResult(item, record);
    }

    /// <summary>Rebuilds the rows, resetting a "Downloading" button and showing newly downloaded maps.</summary>
    /// <param name="keepDownloading">Live data arrived (D-060): keep a running download's button.</param>
    private void RefreshRows(bool keepDownloading = false)
    {
        if (_view == null) return;
        var downloading = !keepDownloading ? new List<MapKey>() : _view.Rows.Value.Where(r => r.PlayText == "Downloading").Select(r => r.Map).ToList();
        _view.Rows.Value = Rows(_items).Select(r => downloading.Contains(r.Map) ? r with { PlayText = "Downloading" } : r).ToList();
    }

    private List<MapRow> Rows(IReadOnlyList<ExploreItem> items)
    {
        var pool = MapPools.Effective(_view!.Pool.Value, _view.Style.Value);
        return items.Select(i => Format.ExploreRow(_view.Style.Value, _view.Mode.Value, i, MapDownloader.IsDownloaded(i.Map.Hash),
            _live.Context(i.Map, pool)) with { Selected = i.Map.Equals(_selection.Current) }).ToList();
    }

    /// <summary>The selected map changed (D-075): re-highlight the rows.</summary>
    private void MarkSelected()
    {
        if (_view == null) return;
        _view.Rows.Value = _view.Rows.Value.Select(r => r with { Selected = r.Map.Equals(_selection.Current) }).ToList();
    }
}
