using System;
using UnityEngine;
using Zenject;

namespace SkillProgression.Plugin.Gameplay;

/// <summary>
/// Game-scene listener for plugin-started plays: energy reaching 0 with No Fail (a soft fail the results report as a
/// clear), pauses and good cuts (full combo accuracy, D-076). For plays started from the normal level select it only flags a soft fail
/// (<see cref="PlaySession.SceneSoftFailed"/>), except the map handed to Solo with "To Solo" (D-057), whose full tracking
/// starts here because the plugin didn't start it.
/// The energy is read every frame: on 1.40.8 the energy counter's "reached 0" event and noFail flag don't reflect the
/// No Fail modifier (FPFC tests 2026-11-10), so No Fail comes from the modifiers the plugin started the level with.
/// </summary>
internal class GameplayTracker : IInitializable, ITickable, IDisposable
{
    [Inject] private readonly PlaySession _session = null!;
    [InjectOptional] private readonly GameEnergyCounter? _injectedEnergy = null;
    [InjectOptional] private readonly PauseController? _pause = null;
    [InjectOptional] private readonly IScoreController? _injectedScore = null;
    [InjectOptional] private readonly IAudioTimeSource? _time = null;
    [InjectOptional] private readonly GameplayCoreSceneSetupData? _setup = null;

    private GameEnergyCounter? _energy;
    private IScoreController? _score;
    private bool _loggedEnergy;
    private bool _noFail;

    public void Initialize()
    {
        _session.SceneSoftFailed = false;
        if (!_session.Active) BeginHandoff();
        else _session.NewAttempt(); // a restart: each game scene is one attempt
        // Every No Fail play is watched for a soft fail (SceneSoftFailed: Solo tab clears, D-049).
        _noFail = (_session.Active && _session.NoFail) || (_setup?.gameplayModifiers.noFailOn0Energy ?? false);
        if (!_session.Active) return;
        if (_pause != null) _pause.didPauseEvent += HandlePaused;
        else Plugin.Log.Warn("Pause tracking unavailable: no PauseController in this scene.");
        _score = _injectedScore ?? UnityEngine.Object.FindObjectOfType<ScoreController>();
        if (_score != null) _score.scoringForNoteFinishedEvent += HandleNoteScored;
        else Plugin.Log.Warn("Full combo accuracy unavailable: no ScoreController in this scene.");
    }

    public void Dispose()
    {
        if (_pause != null) _pause.didPauseEvent -= HandlePaused;
        if (_score != null) _score.scoringForNoteFinishedEvent -= HandleNoteScored;
    }

    public void Tick()
    {
        if (!_noFail || _session.SceneSoftFailed) return;
        _energy ??= _injectedEnergy != null ? _injectedEnergy : UnityEngine.Object.FindObjectOfType<GameEnergyCounter>();
        if (_energy == null || !_energy.isInitialized) return;
        if (!_loggedEnergy)
        {
            _loggedEnergy = true;
            Plugin.Log.Debug($"Energy tracking: energy={_energy.energy:F2}");
        }
        // Without No Fail the level fails and the results say so; only No Fail plays need the flag.
        if (_energy.energy <= 1e-5f)
        {
            _session.SceneSoftFailed = true;
            var songTime = _time?.songTime ?? 0;
            if (_session.Active) _session.SoftFailSongTime = songTime;
            Plugin.Log.Info($"No Fail soft fail at {songTime:F1}s");
        }
    }

    private void HandlePaused() => _session.Pauses++;

    /// <summary>The game's own final cut score and full combo multiplier; misses, bad cuts and bombs are other element types.</summary>
    private void HandleNoteScored(ScoringElement element)
    {
        if (element is GoodCutScoringElement)
            _session.FullCombo.AddGoodCut(element.cutScore, element.maxPossibleCutScore, element.maxMultiplier);
    }

    /// <summary>D-057: the handed-off map started from Solo (again after a restart) is tracked like a plugin start.</summary>
    private void BeginHandoff()
    {
        if (_session.Handoff is not { } handoff || _setup == null) return;
        try
        {
            var key = _setup.beatmapKey;
            var hash = SongCore.Collections.GetCustomLevelHash(key.levelId);
            if (!string.Equals(hash, handoff.Map.Hash, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(key.beatmapCharacteristic.serializedName, handoff.Map.Characteristic, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(key.difficulty.ToString(), handoff.Map.Difficulty, StringComparison.OrdinalIgnoreCase)) return;
            _session.Begin(_setup.gameplayModifiers.noFailOn0Energy, fromSolo: true);
        }
        catch (Exception e)
        {
            Plugin.Log.Warn($"Could not track the To Solo play: {e.Message}");
        }
    }
}
