using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace SkillProgression.Plugin.Services;

/// <summary>
/// Downloads a missing map from BeatSaver and registers it with SongCore (TECH_FINDINGS "Self-contained mode" §4,
/// same approach as BetterSongSearch). Must be awaited from the main thread (SongCore refresh).
/// </summary>
internal sealed class MapDownloader
{
    private readonly HttpClient _http;

    public MapDownloader(HttpClient http) => _http = http;

    public static bool IsDownloaded(string hash) => SongCore.Loader.GetLevelByHash(hash) != null;

    /// <summary>
    /// BeatSaver's song preview (mp3 excerpt) of a map version: the API's <c>previewURL</c> (verified 2026-12-20:
    /// https://cfcdn.beatsaver.com/{hash}.mp3, audio/mpeg), else that URL when the lookup fails.
    /// </summary>
    public async Task<string> PreviewUrlAsync(string hash, CancellationToken ct = default)
    {
        var lower = hash.ToLowerInvariant();
        try
        {
            using var response = await _http.GetAsync($"https://api.beatsaver.com/maps/hash/{lower}", ct);
            if (response.IsSuccessStatusCode)
            {
                var meta = JObject.Parse(await response.Content.ReadAsStringAsync());
                var url = meta["versions"]?.FirstOrDefault(v => string.Equals(v["hash"]?.Value<string>(), lower, StringComparison.OrdinalIgnoreCase))?["previewURL"]?.Value<string>();
                if (!string.IsNullOrEmpty(url)) return url!;
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            Plugin.Log.Debug($"BeatSaver preview lookup failed for {lower}: {e.Message}");
        }
        return $"https://cfcdn.beatsaver.com/{lower}.mp3";
    }

    public async Task DownloadAsync(string hash, CancellationToken ct = default)
    {
        var failed = await DownloadAllAsync(new[] { (hash, "") }, null, ct);
        if (failed.Count > 0) throw failed[0].Error;
    }

    /// <summary>
    /// Downloads every missing map, then refreshes SongCore once at the end instead of after each map. A map that fails
    /// doesn't stop the others: it is returned with its error.
    /// </summary>
    /// <param name="onDownloading">Called with each map's name before it downloads (status text).</param>
    public async Task<IReadOnlyList<(string Name, Exception Error)>> DownloadAllAsync(
        IEnumerable<(string Hash, string Name)> maps, Action<string>? onDownloading = null, CancellationToken ct = default)
    {
        var failed = new List<(string Name, Exception Error)>();
        var extracted = new List<(string Hash, string Name)>();
        foreach (var map in maps.Where(m => !IsDownloaded(m.Hash)).GroupBy(m => m.Hash.ToLowerInvariant()).Select(g => g.First()))
        {
            ct.ThrowIfCancellationRequested();
            onDownloading?.Invoke(map.Name);
            try
            {
                await FetchAsync(map.Hash, ct);
                extracted.Add(map);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                failed.Add((map.Name, e));
            }
        }
        if (extracted.Count == 0) return failed;

        await RefreshAsync(ct);
        foreach (var map in extracted.Where(m => !IsDownloaded(m.Hash)))
            failed.Add((map.Name, new InvalidDataException("The map was downloaded but SongCore could not load it.")));
        return failed;
    }

    /// <summary>Downloads a map from BeatSaver and extracts it into CustomLevels (not yet registered with SongCore).</summary>
    private async Task FetchAsync(string hash, CancellationToken ct)
    {
        var lower = hash.ToLowerInvariant();

        // Metadata gives the folder name; the zip itself comes from the CDN.
        var meta = JObject.Parse(await _http.GetStringAsync($"https://api.beatsaver.com/maps/hash/{lower}"));
        var key = meta["id"]?.Value<string>() ?? lower.Substring(0, 8);
        var name = meta["metadata"]?["songName"]?.Value<string>() ?? "";
        var mapper = meta["metadata"]?["levelAuthorName"]?.Value<string>() ?? "";
        var url = meta["versions"]?.FirstOrDefault(v => string.Equals(v["hash"]?.Value<string>(), lower, StringComparison.OrdinalIgnoreCase))?["downloadURL"]?.Value<string>()
                  ?? $"https://r2cdn.beatsaver.com/{lower}.zip";

        var bytes = await Task.Run(async () =>
        {
            using var response = await _http.GetAsync(url, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        }, ct);

        var folder = Path.Combine(CustomLevelPathHelper.customLevelsDirectoryPath, Sanitize($"{key} ({name} - {mapper})"));
        await Task.Run(() => Extract(bytes, folder), ct);
    }

    private static async Task RefreshAsync(CancellationToken ct)
    {
        // Register with SongCore and wait until the levels are loaded. RefreshSongs is ignored while a load is running
        // (e.g. the startup scan), and that load may have listed the folders before ours existed: wait for it first.
        await WaitUntil(() => !SongCore.Loader.AreSongsLoading, 180, "SongCore is still loading songs, try again in a moment.", ct);

        // Wait for the whole refresh, not just the level: SongCore lists the level before the refresh finishes, and
        // starting a map cancels an unfinished refresh. The resumed refresh skips the level and drops its save data
        // (folder path etc.), which breaks mods reading it, like BetterSongList's Download Date sort.
        var loaded = false;
        void OnSongsLoaded(SongCore.Loader _, ConcurrentDictionary<string, BeatmapLevel> __) => loaded = true;
        SongCore.Loader.SongsLoadedEvent += OnSongsLoaded;
        try
        {
            SongCore.Loader.Instance.RefreshSongs(false);
            await WaitUntil(() => loaded, 60, "The map was downloaded but SongCore did not load it in time.", ct);
        }
        finally
        {
            SongCore.Loader.SongsLoadedEvent -= OnSongsLoaded;
        }
    }

    private static async Task WaitUntil(Func<bool> condition, int seconds, string timeoutMessage, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException(timeoutMessage);
            await Task.Delay(250, ct);
        }
    }

    private static void Extract(byte[] zip, string folder)
    {
        Directory.CreateDirectory(folder);
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        foreach (var entry in archive.Entries)
        {
            // Flat map zips only; refuse paths and oversized entries.
            if (entry.FullName.Contains('/') || entry.FullName.Contains('\\') || entry.Length > 200_000_000) continue;
            entry.ExtractToFile(Path.Combine(folder, entry.Name), overwrite: true);
        }
        if (!File.Exists(Path.Combine(folder, "Info.dat")) && !File.Exists(Path.Combine(folder, "info.dat")))
            throw new InvalidDataException("Downloaded map has no Info.dat.");
    }

    private static string Sanitize(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Length > 80 ? name.Substring(0, 80) : name;
    }
}
