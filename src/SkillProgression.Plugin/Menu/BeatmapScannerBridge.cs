using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Zenject;

namespace SkillProgression.Plugin.Menu;

/// <summary>
/// Runs BeatmapScanner's analysis for the map selected in Training or Explore (user request, 2026-12-20; option
/// "reflection" over a BeatmapScanner API or driving Solo's level detail). BeatmapScanner only reacts to Solo's level
/// detail (a postfix on <c>StandardLevelDetailView.RefreshContent</c>, <c>BeatmapScanner.HarmonyPatches.BSPatch</c>);
/// its panels hang on the game's leaderboard, which our right screen shows. So its private <c>Postfix</c> is called with a
/// hidden, never-activated <see cref="StandardLevelDetailView"/> of our own holding what it reads: the level, the key,
/// the player data (song speed) and the levels model (map data). Solo's own detail view is never touched.
/// Brittle by nature: verified against BeatmapScanner on 1.40.8 and 1.47.0; when its internals change this logs once and does nothing.
/// </summary>
internal sealed class BeatmapScannerBridge : IDisposable
{
    [Inject] private readonly PlayerDataModel _playerDataModel = null!;
    [Inject] private readonly BeatmapLevelsModel _beatmapLevelsModel = null!;

    private static readonly FieldInfo? KeyField =
        typeof(StandardLevelDetailView).GetField("<beatmapKey>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
    /// <summary>Readonly (Zenject-injected) in the game, so set by reflection like the key.</summary>
    private static readonly FieldInfo? LevelsModelField =
        typeof(StandardLevelDetailView).GetField("_beatmapLevelsModel", BindingFlags.Instance | BindingFlags.NonPublic);

    private bool _resolved;
    private MethodInfo? _postfix;
    private GameObject? _host;
    private StandardLevelDetailView? _view;

    /// <summary>Analyses an installed map's difficulty, as selecting it in Solo would. No-op without BeatmapScanner.</summary>
    public void Analyze(BeatmapLevel level, in BeatmapKey key)
    {
        if (Postfix() is not { } postfix || View() is not { } view) return;
        try
        {
            view._beatmapLevel = level;
            KeyField!.SetValue(view, key);
            view._playerData = _playerDataModel.playerData;
            LevelsModelField!.SetValue(view, _beatmapLevelsModel);
            postfix.Invoke(null, new object[] { view });
        }
        catch (Exception e)
        {
            Plugin.Log.Warn($"BeatmapScanner analysis of {key.levelId} failed: {e.InnerException?.Message ?? e.Message}");
        }
    }

    public void Dispose()
    {
        if (_host != null) UnityEngine.Object.Destroy(_host);
    }

    private MethodInfo? Postfix()
    {
        if (_resolved) return _postfix;
        _resolved = true;
        var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "BeatmapScanner");
        if (assembly == null) return null; // not installed: nothing to do
        _postfix = assembly.GetType("BeatmapScanner.HarmonyPatches.BSPatch")?.GetMethod("Postfix",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(StandardLevelDetailView) }, null);
        if (_postfix == null || KeyField == null || LevelsModelField == null)
            Plugin.Log.Warn("BeatmapScanner is installed but its analysis entry point was not found (its version changed?); " +
                            "Training and Explore won't trigger it.");
        if (KeyField == null || LevelsModelField == null) _postfix = null;
        return _postfix;
    }

    /// <summary>
    /// Inactive GameObject: the component's Awake / OnEnable never run, so it has no UI and nothing else sees it.
    /// BeatmapScanner's "analyze all difficulties" stops when the view isn't active, so only the selected one is analysed.
    /// </summary>
    private StandardLevelDetailView? View()
    {
        if (_view != null) return _view;
        _host = new GameObject("SkillProgression BeatmapScanner host");
        _host.SetActive(false);
        _view = _host.AddComponent<StandardLevelDetailView>();
        return _view;
    }
}
