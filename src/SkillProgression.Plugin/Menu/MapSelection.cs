using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkillProgression.Core.Maps;
using SkillProgression.Plugin.Services;
using UnityEngine;
using UnityEngine.Networking;
using Zenject;

namespace SkillProgression.Plugin.Menu;

/// <summary>
/// The map selected in Training or Explore (D-075): the right screen shows its leaderboard, and clicking a row plays its
/// song preview, like the Solo menu. The leaderboard is the game's own <see cref="PlatformLeaderboardViewController"/>:
/// BeatLeader and ScoreSaber attach to it through LeaderboardCore (its <c>SetData</c> patch), as in Solo and multiplayer,
/// so whichever of them is installed appears there.
/// </summary>
internal sealed class MapSelection : IDisposable
{
    /// <summary>Loudness correction for BeatSaver previews (no per-level value for maps not installed; BetterSongSearch's).</summary>
    private const float DownloadedPreviewVolume = -5f;

    [Inject] private readonly PlatformLeaderboardViewController _leaderboard = null!;
    [Inject] private readonly SongPreviewPlayer _previewPlayer = null!;
    [Inject] private readonly AudioClipAsyncLoader _audioLoader = null!;
    [Inject] private readonly PerceivedLoudnessPerLevelModel _loudness = null!;
    [Inject] private readonly BeatmapCharacteristicCollection _characteristics = null!;
    [Inject] private readonly MapDownloader _downloader = null!;
    [Inject] private readonly BeatmapScannerBridge _scanner = null!;

    private CancellationTokenSource? _previewCts;
    /// <summary>The map whose preview is loading or playing, and its clip once playing.</summary>
    private MapKey? _previewing;
    private AudioClip? _previewClip;

    /// <summary>The selected map; null until a list shows one.</summary>
    public MapKey? Current { get; private set; }

    /// <summary>The selection changed (rows re-highlight).</summary>
    public event Action? Changed;

    /// <summary>Right screen of the flow (replaces the style / platforms panel, user request 2026-12-20).</summary>
    public PlatformLeaderboardViewController Leaderboard => _leaderboard;

    /// <summary>
    /// The leaderboard got an installed map (<c>SetData</c>): it can go on the right screen. Shown before that,
    /// BeatLeader reads an empty key and throws (crash on opening the plugin, seen on 1.47.0 and 1.44.1).
    /// </summary>
    public event Action? LeaderboardReady;

    /// <summary>The leaderboard has been given an installed map (BeatLeader has a key).</summary>
    public bool HasLeaderboard { get; private set; }

    /// <summary>
    /// Selects a map: its leaderboard on the right, and its song preview when <paramref name="preview"/>. A click
    /// (<paramref name="preview"/>) always sets the leaderboard again, like picking a difficulty in Solo, even when the
    /// map was already selected (the first row is selected without a click).
    /// </summary>
    public void Select(MapKey map, bool preview)
    {
        var changed = !map.Equals(Current);
        Current = map;
        if (changed || preview) ShowLeaderboard(map);
        if (changed) Changed?.Invoke();
        if (preview && !IsPreviewing(map)) _ = PlayPreviewAsync(map);
    }

    /// <summary>
    /// Back in the plugin: the game's leaderboard is shared with Solo and may show another map, so the selected one is
    /// set again (nothing until a list selects a map).
    /// </summary>
    public void RefreshLeaderboard()
    {
        HasLeaderboard = false;
        if (Current is { } map) ShowLeaderboard(map);
    }

    /// <summary>A list was (re)built: keeps the selection when the map is still listed, else selects its first map (no preview).</summary>
    public void Offer(System.Collections.Generic.IReadOnlyList<MapKey> maps)
    {
        if (maps.Count == 0 || (Current is { } c && maps.Contains(c))) return;
        Select(maps[0], preview: false);
    }

    /// <summary>Back to the menu music (leaving the plugin, opening Solo).</summary>
    public void StopPreview()
    {
        _previewCts?.Cancel();
        _previewing = null;
        if (_previewPlayer != null) _previewPlayer.CrossfadeToDefault();
    }

    public void Dispose() => _previewCts?.Cancel();

    /// <summary>Loading or still playing: another click on the row doesn't restart it (Solo doesn't either).</summary>
    private bool IsPreviewing(MapKey map) =>
        map.Equals(_previewing) && (_previewClip == null || _previewPlayer.activeAudioClip == _previewClip);

    private void ShowLeaderboard(MapKey map)
    {
        try
        {
            if (Key(map, out var level) is not { } key)
            {
                Plugin.Log.Warn($"No leaderboard key for {map}.");
                return;
            }
            _leaderboard.SetData(key);
            // BeatmapScanner (if installed) analyses the difficulty like a Solo selection; it needs the map's files.
            if (level != null) _scanner.Analyze(level, key);
            // BeatLeader ignores maps that aren't installed (LeaderboardManager.OnLeaderboardSet needs the level) and
            // keeps an empty key: shown then, it throws on it (seen on 1.44.1 after a fresh start, first map not downloaded).
            if (!HasLeaderboard && level != null)
            {
                HasLeaderboard = true;
                LeaderboardReady?.Invoke();
            }
        }
        catch (Exception e)
        {
            // A leaderboard mod failing on this map must not break the list.
            Plugin.Log.Error($"Leaderboard for {map} failed: {e}");
        }
    }

    /// <summary>
    /// The installed level's own key when the map is downloaded (SongCore's level id), else a custom-level key built
    /// from the hash: leaderboards only need the level id, characteristic and difficulty.
    /// </summary>
    private BeatmapKey? Key(MapKey map, out BeatmapLevel? installedLevel)
    {
        installedLevel = null;
        var level = SongCore.Loader.GetLevelByHash(map.Hash);
        if (level != null)
        {
            var installed = level.GetBeatmapKeys().FirstOrDefault(k =>
                string.Equals(k.beatmapCharacteristic.serializedName, map.Characteristic, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(k.difficulty.ToString(), map.Difficulty, StringComparison.OrdinalIgnoreCase));
            if (installed != default)
            {
                installedLevel = level;
                return installed;
            }
        }
        var characteristic = _characteristics.GetBeatmapCharacteristicBySerializedName(map.Characteristic);
        if (characteristic == null || !Enum.TryParse<BeatmapDifficulty>(map.Difficulty, ignoreCase: true, out var difficulty)) return null;
        return new BeatmapKey($"custom_level_{map.Hash.ToUpperInvariant()}", characteristic, difficulty);
    }

    /// <summary>
    /// Installed maps: the level's preview with its loudness correction, as the Solo level list does
    /// (<c>LevelCollectionViewController.SongPlayerCrossfadeToLevelAsync</c>). Others: BeatSaver's preview mp3.
    /// </summary>
    private async Task PlayPreviewAsync(MapKey map)
    {
        _previewCts?.Cancel();
        var cts = _previewCts = new CancellationTokenSource();
        _previewing = map;
        _previewClip = null;
        try
        {
            var level = SongCore.Loader.GetLevelByHash(map.Hash);
            if (level != null)
            {
                var clip = await _audioLoader.LoadPreview(level);
                if (cts.IsCancellationRequested || clip == null)
                {
                    _audioLoader.UnloadPreview(level);
                    Failed(cts);
                    return;
                }
                _previewClip = clip;
                _previewPlayer.CrossfadeTo(clip, _loudness.GetLoudnessCorrectionByLevelId(level.levelID), level.previewStartTime,
                    level.previewDuration, () => _audioLoader.UnloadPreview(level));
                return;
            }

            var url = await _downloader.PreviewUrlAsync(map.Hash, cts.Token);
            if (cts.IsCancellationRequested) return;
            var downloaded = await DownloadClipAsync(url, cts.Token);
            if (downloaded == null)
            {
                Failed(cts);
                return;
            }
            if (cts.IsCancellationRequested)
            {
                UnityEngine.Object.Destroy(downloaded);
                return;
            }
            _previewClip = downloaded;
            _previewPlayer.CrossfadeTo(downloaded, DownloadedPreviewVolume, 0f, downloaded.length, () => UnityEngine.Object.Destroy(downloaded));
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            Plugin.Log.Warn($"Song preview of {map} failed: {e.Message}");
            Failed(cts);
        }
    }

    /// <summary>A preview that didn't start can be retried by clicking its row again (unless a newer one replaced it).</summary>
    private void Failed(CancellationTokenSource cts)
    {
        if (ReferenceEquals(_previewCts, cts)) _previewing = null;
    }

    /// <summary>Downloads an mp3 as an AudioClip on the main thread (UnityWebRequest); null on failure.</summary>
    private static async Task<AudioClip?> DownloadClipAsync(string url, CancellationToken ct)
    {
        using var request = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG);
        var done = new TaskCompletionSource<bool>();
        request.SendWebRequest().completed += _ => done.TrySetResult(true);
        using (ct.Register(() => { request.Abort(); done.TrySetCanceled(); }))
            await done.Task;
        if (request.result != UnityWebRequest.Result.Success)
        {
            Plugin.Log.Warn($"Song preview download failed ({url}): {request.error}");
            return null;
        }
        var clip = DownloadHandlerAudioClip.GetContent(request);
        return clip != null && clip.loadState == AudioDataLoadState.Loaded ? clip : null;
    }
}
