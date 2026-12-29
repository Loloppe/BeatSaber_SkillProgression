using System.Linq;
using HMUI;
using SkillProgression.Plugin.Gameplay;
using UnityEngine;
using Zenject;

namespace SkillProgression.Plugin.Menu;

/// <summary>
/// Self-contained flow (D-006): presented over the main menu, so the main menu, the BSML mods panel and BeatLeader's
/// noticeboard disappear. The left screen shows the game's own gameplay setup panel (modifiers, player options,
/// environments, colors — user request), set up exactly like solo mode; the right screen shows the selected map's
/// leaderboard, as in Solo (D-075: BeatLeader / ScoreSaber when installed). The game's back arrow next to the title
/// is the only way out (user preference, like other game menus).
/// Levels started from here return to this flow, because the menu scene stays loaded under gameplay. A clear or a fail
/// shows the game's own results screen first, as Solo does (player request 2026-12-29: level-cleared tune, fireworks,
/// lights, Continue / Restart).
/// </summary>
internal class SkillProgressionFlowCoordinator : FlowCoordinator
{
    [Inject] private readonly TrainingViewController _trainingViewController = null!;
    [Inject] private readonly MapSelection _selection = null!;
    [Inject] private readonly ExploreViewController _exploreViewController = null!;
    [Inject] private readonly AchievementsViewController _achievementsViewController = null!;
    [Inject] private readonly PlaySession _session = null!;
    [Inject] private readonly LevelLauncher _launcher = null!;
    [Inject] private readonly ResultsViewController _resultsViewController = null!;
    [Inject] private readonly MenuLightsManager _menuLightsManager = null!;

    private const string Title = "Skill Progression";
    /// <summary>Title of the current screen, restored after the results screen (which has none, as in Solo).</summary>
    private string _screenTitle = Title;
    [Inject] private readonly GameplaySetupViewController _gameplaySetupViewController = null!;

    public override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
    {
        if (firstActivation)
        {
            SetTitle(Title);
            showBackButton = true;
            _trainingViewController.ExploreRequested = OpenExplore;
            _trainingViewController.AchievementsRequested = () => Open(_achievementsViewController, "Achievements");
            _exploreViewController.SoloRequested = OpenSolo;
            _trainingViewController.SoloRequested = OpenSolo;
            _selection.LeaderboardReady += ShowLeaderboard;
            _launcher.ResultsReady += ShowResults;
        }

        if (addedToHierarchy)
        {
            // Back in the plugin (main menu button or Solo's back arrow): a "To Solo" handoff ends here (D-057).
            _session.Handoff = null;
            SetScreenTitle(Title); // reopened from Solo or the main menu: Training, whatever screen it was left on
            // The results screen is shared with Solo, which subscribes only while it is open too.
            _resultsViewController.continueButtonPressedEvent += HandleResultsContinue;
            _resultsViewController.restartButtonPressedEvent += HandleResultsRestart;
            // Opening the plugin from the main menu resyncs BeatLeader (scores set elsewhere, e.g. from Solo, user 2026-11-11).
            _trainingViewController.SyncOnNextLoad();
            // Same setup as SoloFreePlayFlowCoordinator on 1.40.8; the panel saves changes to player data itself.
            _gameplaySetupViewController.Setup(
                showModifiers: true, showEnvironmentOverrideSettings: true, showColorSchemesSettings: true,
                showMultiplayer: false, PlayerSettingsPanelController.PlayerSettingsPanelLayout.Singleplayer);
            // The leaderboard goes on the right only once it has a map (MapSelection.LeaderboardReady): shown without
            // one, BeatLeader throws on the empty key. Returning with a map selected sets it again right away.
            _leaderboardShown = true; // ProvideInitialViewControllers places it below, not LeaderboardReady
            _selection.RefreshLeaderboard();
            ProvideInitialViewControllers(_trainingViewController, leftScreenViewController: _gameplaySetupViewController,
                rightScreenViewController: _selection.HasLeaderboard ? _selection.Leaderboard : null);
            _leaderboardShown = _selection.HasLeaderboard;
        }
    }

    public override void DidDeactivate(bool removedFromHierarchy, bool screenSystemDisabling)
    {
        if (removedFromHierarchy && _resultsViewController != null)
        {
            _resultsViewController.continueButtonPressedEvent -= HandleResultsContinue;
            _resultsViewController.restartButtonPressedEvent -= HandleResultsRestart;
        }
    }

    private bool _leaderboardShown;

    /// <summary>First map selected since the plugin opened: its leaderboard appears on the right screen.</summary>
    private void ShowLeaderboard()
    {
        // Not over the results screen: it appears when the player continues (TopViewControllerWillChange).
        if (_leaderboardShown || !isActivated || topViewController == _resultsViewController) return;
        _leaderboardShown = true;
        SetRightScreenViewController(_selection.Leaderboard, ViewController.AnimationType.In);
    }

    private void OpenExplore() => Open(_exploreViewController, "Explore");

    /// <summary>
    /// Leaves the plugin for the game's Solo menu with a map selected: on the "To improve" tab (D-049) or on All with the
    /// custom levels pack ("To Solo", D-057). BetterSongSearch's route on 1.40.8: SoloFreePlayFlowCoordinator.Setup(state),
    /// then the main menu's Solo button. The game ignores the state's difficulty; the level is selected.
    /// </summary>
    private void OpenSolo(SelectLevelCategoryViewController.LevelCategory category, BeatmapLevelPack pack, BeatmapLevel level, BeatmapKey key)
    {
        var solo = Resources.FindObjectsOfTypeAll<SoloFreePlayFlowCoordinator>().FirstOrDefault();
        if (solo == null)
        {
            Plugin.Log.Warn("Solo flow coordinator not found.");
            return;
        }
        solo.Setup(new LevelSelectionFlowCoordinator.State(category, pack, in key, level));
        _selection.StopPreview();
        _parentFlowCoordinator.DismissFlowCoordinator(this, immediately: true,
            finishedCallback: () => GameObject.Find("SoloButton")?.GetComponent<NoTransitionsButton>()?.onClick.Invoke());
    }

    private void Open(ViewController viewController, string title)
    {
        ReplaceTopViewController(viewController, animationType: ViewController.AnimationType.In);
        SetScreenTitle(title);
    }

    private void SetScreenTitle(string title)
    {
        _screenTitle = title;
        SetTitle(title);
    }

    /// <summary>Same as SoloFreePlayFlowCoordinator.ProcessLevelCompletionResultsAfterLevelDidFinish (1.44.1) after its stats update.</summary>
    private void ShowResults(LevelResults r)
    {
        if (!isActivated || topViewController == _resultsViewController) return;
        var cleared = r.Results.levelEndStateType == LevelCompletionResults.LevelEndStateType.Cleared;
        SetLights(cleared ? Solo?._resultsClearedLightsPreset : Solo?._resultsFailedLightsPreset, animated: true);
        var key = r.Key;
        _resultsViewController.Init(r.Results, r.BeatmapData, in key, r.Level, practice: false, r.NewHighScore);
        PresentViewController(_resultsViewController, animationDirection: ViewController.AnimationDirection.Horizontal, immediately: true);
    }

    private void HandleResultsContinue(ResultsViewController viewController)
    {
        DismissViewController(viewController);
        SetLights(Solo?._defaultLightsPreset, animated: true);
    }

    private void HandleResultsRestart(ResultsViewController viewController)
    {
        var error = _launcher.Restart(() =>
        {
            DismissViewController(viewController, ViewController.AnimationDirection.Horizontal, null, immediately: true);
            SetLights(Solo?._defaultLightsPreset, animated: false);
        });
        if (error != null)
        {
            Plugin.Log.Warn($"Restart from the results screen failed: {error}");
            HandleResultsContinue(viewController);
        }
    }

    /// <summary>The results screen takes the whole view, as in Solo; leaving it brings back the side screens and title.</summary>
    public override void TopViewControllerWillChange(ViewController oldViewController, ViewController newViewController,
        ViewController.AnimationType animationType)
    {
        if (newViewController == _resultsViewController)
        {
            SetLeftScreenViewController(null, animationType);
            SetRightScreenViewController(null, animationType);
            SetTitle(null, animationType);
            showBackButton = false;
        }
        else if (oldViewController == _resultsViewController)
        {
            SetLeftScreenViewController(_gameplaySetupViewController, animationType);
            // The new score shows on the leaderboard (Solo sets its data again here too).
            _selection.RefreshLeaderboard();
            _leaderboardShown = _selection.HasLeaderboard;
            if (_leaderboardShown) SetRightScreenViewController(_selection.Leaderboard, animationType);
            SetTitle(_screenTitle, animationType);
            showBackButton = true;
        }
    }

    /// <summary>The menu lights presets live on Solo's flow coordinator (serialized fields), shared with it.</summary>
    private SoloFreePlayFlowCoordinator? _solo;
    private SoloFreePlayFlowCoordinator? Solo => _solo != null ? _solo : _solo = Resources.FindObjectsOfTypeAll<SoloFreePlayFlowCoordinator>().FirstOrDefault();

    private void SetLights(MenuLightsPresetSO? preset, bool animated)
    {
        if (preset != null) _menuLightsManager.SetColorPreset(preset, animated);
    }

    public override void BackButtonWasPressed(ViewController topViewController)
    {
        // Back from Explore / Achievements returns to Training; back from Training leaves the plugin.
        if (topViewController != _trainingViewController)
        {
            ReplaceTopViewController(_trainingViewController, animationType: ViewController.AnimationType.Out);
            SetScreenTitle(Title);
            return;
        }
        _selection.StopPreview();
        _parentFlowCoordinator.DismissFlowCoordinator(this);
    }
}
