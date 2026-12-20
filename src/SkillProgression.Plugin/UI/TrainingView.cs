using System;
using System.Collections.Generic;
using Reactive;
using Reactive.BeatSaber.Components;
using Reactive.Components;
using Reactive.Components.Basic;
using Reactive.Yoga;
using SkillProgression.Core.Maps;
using SkillProgression.Core.Model;
using SkillProgression.Core.Profiles;
using TMPro;
using UnityEngine;
using Label = Reactive.BeatSaber.Components.Label;

namespace SkillProgression.Plugin.UI;

internal enum TrainingScreen
{
    Loading,
    ChooseStart,
    Training,
    /// <summary>Yes / no question (start mode change, reset skips) with <see cref="TrainingView.ConfirmText"/>.</summary>
    Confirm,
    Error,
}

/// <summary>
/// Training screen (D-029). Presentation only: state is pushed in by the view controller, actions go out through
/// callbacks. Text avoids ':' — Beat Saber's font renders it as a dot (user feedback 2026-11-10).
/// </summary>
internal class TrainingView : ReactiveComponent
{
    private static readonly Color Dim = new(0.72f, 0.72f, 0.72f);
    private static readonly Color Accent = new(0.6f, 0.85f, 1f);
    private const float TitleWidth = 74f;
    private readonly MapCardOverlay _card = new();

    private static readonly Dictionary<string, BsSegmentedControlItem> FocusItems = new()
    {
        [Destinations.Accuracy] = new("Accuracy", null),
        [Destinations.Midspeed] = new("Midspeed", null),
        [Destinations.HighTech] = new("Tech", null),
        [Destinations.Speed] = new("Speed", null),
        [Destinations.Extreme] = new("Extreme", null),
    };

    /// <summary>With the AccSaber pool the style buttons become AccSaber's three categories (D-061).</summary>
    internal static readonly Dictionary<string, BsSegmentedControlItem> TrackItems = new()
    {
        [AccSaberTracks.TrueAcc] = new("True Acc", null),
        [AccSaberTracks.StandardAcc] = new("Standard Acc", null),
        [AccSaberTracks.TechAcc] = new("Tech Acc", null),
    };

    public State<TrainingScreen> Screen { get; } = new(TrainingScreen.Loading);
    public State<string> Message { get; } = new("Loading");
    public State<bool> Importing { get; } = new(false);
    public State<float> ImportProgress { get; } = new(0f);
    public State<string> Focus { get; } = new(Destinations.Midspeed);
    /// <summary>Focused AccSaber track (D-061): its own state, the track buttons can't hold a style.</summary>
    public State<string> TrackFocus { get; } = new(AccSaberTracks.TrueAcc);
    public State<MapPool> Pool { get; } = new(MapPool.AnyRanked);

    /// <summary>Map pool choice (D-041), "Any ranked" first (the default). AccSaber switches to its tracks (D-061).</summary>
    internal static readonly Dictionary<MapPool, BsDropdownItem> PoolItems = new()
    {
        [MapPool.AnyRanked] = new("Any ranked", null),
        [MapPool.BeatLeader] = new("BeatLeader", null),
        [MapPool.ScoreSaber] = new("ScoreSaber", null),
        [MapPool.AccSaber] = new("AccSaber", null),
    };
    public State<string> Milestone { get; } = new("");
    public State<bool> HasProgress { get; } = new(false);
    public State<float> Progress { get; } = new(0f);
    public State<string> Steps { get; } = new("");
    /// <summary>What the step targets are measured on, under them (user, 2026-11-22).</summary>
    public State<string> StepsNote { get; } = new("");
    public State<IReadOnlyList<MapRow>> NextUp { get; } = new(Array.Empty<MapRow>());
    public State<string> Status { get; } = new("");
    public State<bool> Busy { get; } = new(false);
    /// <summary>Spinner next to the status line (map download, sync).</summary>
    public State<bool> Working { get; } = new(false);
    public State<string> ConfirmText { get; } = new("");

    public Action<bool>? OnChooseStart { get; set; }           // true = import from BeatLeader, false = fresh
    public Action<string>? OnFocusChanged { get; set; }
    public Action<MapPool>? OnPoolChanged { get; set; }
    /// <summary>Upload date filter moved (D-070): null = any date.</summary>
    public Action<DateTime?>? OnUploadedSinceChanged { get; set; }

    private readonly UploadDateSlider _uploadSlider = new();

    /// <summary>"Unplayed only" (D-071): Next up lists maps never cleared.</summary>
    public State<bool> UnplayedOnly { get; } = new(false);
    public Action<bool>? OnUnplayedOnlyChanged { get; set; }

    /// <summary>Shows the saved upload date filter without raising <see cref="OnUploadedSinceChanged"/>.</summary>
    public void SetUploadedSince(DateTime? since) => _uploadSlider.Set(since);
    /// <summary>A row's map was clicked: leaderboard + song preview (D-075).</summary>
    public Action<MapRow>? OnSelect { get; set; }
    public Action<MapRow>? OnPlay { get; set; }
    public Action<MapRow>? OnSkip { get; set; }
    /// <summary>"To Solo" (D-057): play the row's map from the game's Solo menu.</summary>
    public Action<MapRow>? OnToSolo { get; set; }
    public Action? OnRequestStartChange { get; set; }
    public Action? OnRequestResetSkips { get; set; }
    public Action<bool>? OnConfirm { get; set; }                // true = confirmed
    public Action? OnOpenExplore { get; set; }
    public Action? OnOpenAchievements { get; set; }

    protected override GameObject Construct()
    {
        _uploadSlider.OnChanged = since => OnUploadedSinceChanged?.Invoke(since);

        return new Layout
        {
            FlexController = { FlexDirection = FlexDirection.Column, JustifyContent = Justify.Center, AlignItems = Align.Stretch },
            Children =
            {
                // Loading / import / error
                new Layout
                {
                    sEnabled = Screen.Map(s => s == TrainingScreen.Loading || s == TrainingScreen.Error),
                    FlexItem = { FlexGrow = 1 },
                    FlexController = { FlexDirection = FlexDirection.Column, JustifyContent = Justify.Center, AlignItems = Align.Center, Gap = 2.pt },
                    Children =
                    {
                        new Spinner { FlexItem = { Size = 8.pt }, sEnabled = Screen.Map(s => s == TrainingScreen.Loading) },
                        new Label { sText = Message, FontSize = 4f, Color = Dim },
                        new ProgressBar { sProgress = ImportProgress, Width = 60f, Height = 1.8f, sEnabled = Importing },
                    }
                },

                // First run: start fresh or import (D-029)
                new Layout
                {
                    sEnabled = Screen.Map(s => s == TrainingScreen.ChooseStart),
                    FlexItem = { FlexGrow = 1 },
                    FlexController = { FlexDirection = FlexDirection.Column, JustifyContent = Justify.Center, AlignItems = Align.Center, Gap = 2.5f.pt },
                    Children =
                    {
                        new Label { Text = "How do you want to start?", FontSize = 5.5f, FontStyle = FontStyles.Bold },
                        new Label { Text = "Import your scores (BeatLeader, ScoreSaber, AccSaber), or start fresh (for example after a long break).", FontSize = 3.4f, Color = Dim },
                        new Layout
                        {
                            FlexController = { Gap = 3.pt },
                            Children =
                            {
                                new BsPrimaryTextButton { Text = "Import my scores", FlexItem = { Size = new() { x = 42.pt, y = 7.pt } }, OnClick = () => OnChooseStart?.Invoke(true) },
                                new BsTextButton { Text = "Start fresh", FlexItem = { Size = new() { x = 30.pt, y = 7.pt } }, OnClick = () => OnChooseStart?.Invoke(false) },
                            }
                        },
                        new Label { Text = "You can change this later.", FontSize = 2.8f, Color = Dim },
                    }
                },

                // Confirmation: changing the start mode later (D-029), resetting skips (D-067)
                new Layout
                {
                    sEnabled = Screen.Map(s => s == TrainingScreen.Confirm),
                    FlexItem = { FlexGrow = 1 },
                    FlexController = { FlexDirection = FlexDirection.Column, JustifyContent = Justify.Center, AlignItems = Align.Center, Gap = 2.5f.pt },
                    Children =
                    {
                        new Label { sText = ConfirmText, FontSize = 4f },
                        new Layout
                        {
                            FlexController = { Gap = 3.pt },
                            Children =
                            {
                                new BsPrimaryTextButton { Text = "Confirm", FlexItem = { Size = new() { x = 26.pt, y = 7.pt } }, OnClick = () => OnConfirm?.Invoke(true) },
                                new BsTextButton { Text = "Cancel", FlexItem = { Size = new() { x = 26.pt, y = 7.pt } }, OnClick = () => OnConfirm?.Invoke(false) },
                            }
                        },
                    }
                },

                // Training
                new Layout
                {
                    sEnabled = Screen.Map(s => s == TrainingScreen.Training),
                    FlexItem = { FlexGrow = 1 },
                    FlexController = { FlexDirection = FlexDirection.Column, JustifyContent = Justify.SpaceBetween, AlignItems = Align.Center,
                                       Padding = new() { top = 1.5f.pt, bottom = 1.5f.pt } },
                    Children =
                    {
                        // Styles + pool, and the upload date filter under them (D-070): no room beside the pool.
                        new Layout
                        {
                            FlexController = { FlexDirection = FlexDirection.Column, AlignItems = Align.Center, Gap = 1.pt },
                            Children =
                            {
                                new Layout
                                {
                                    FlexController = { AlignItems = Align.Center, Gap = 2.pt },
                                    Children =
                                    {
                                        new BsSegmentedControl<string>
                                        {
                                            sEnabled = Pool.Map(p => p != MapPool.AccSaber),
                                            FlexItem = { Size = new() { x = 100.pt, y = 5.5f.pt } },
                                            Items = FocusItems,
                                            sKey = Focus,
                                            OnKeyChanged = k => OnFocusChanged?.Invoke(k),
                                        },
                                        new BsSegmentedControl<string>
                                        {
                                            sEnabled = Pool.Map(p => p == MapPool.AccSaber),
                                            FlexItem = { Size = new() { x = 100.pt, y = 5.5f.pt } },
                                            Items = TrackItems,
                                            sKey = TrackFocus,
                                            OnKeyChanged = k => OnFocusChanged?.Invoke(k),
                                        },
                                        new BsDropdown<MapPool>
                                        {
                                            FlexItem = { Size = new() { x = 28.pt, y = 5.5f.pt } },
                                            ModalParams = new() { MaxVisibleRows = 4 },
                                            Items = PoolItems,
                                            sKey = Pool,
                                            OnKeyChanged = p => { if (p != Pool.Value) { Pool.Value = p; OnPoolChanged?.Invoke(p); } },
                                        },
                                    }
                                },
                                new Layout
                                {
                                    FlexController = { AlignItems = Align.Center, Gap = 1.5f.pt },
                                    Children =
                                    {
                                        _uploadSlider,
                                        // D-071: Next up without replays; the accuracy objective uses new maps.
                                        new Label { Text = "Unplayed only", FontSize = 3f, Color = Dim },
                                        new BsToggle
                                        {
                                            FlexItem = { Size = new() { x = 12.pt, y = 5.pt } },
                                            sToggled = UnplayedOnly,
                                            OnToggleStateChanged = on => { if (on != UnplayedOnly.Value) { UnplayedOnly.Value = on; OnUnplayedOnlyChanged?.Invoke(on); } },
                                        },
                                    }
                                },
                            }
                        },
                        new Label { sText = Milestone, FontSize = 3.4f },
                        new Layout
                        {
                            sEnabled = HasProgress,
                            FlexController = { AlignItems = Align.Center, Gap = 1.5f.pt },
                            Children =
                            {
                                new ProgressBar { sProgress = Progress, Width = 70f, Height = 1.4f },
                                new Label { sText = Progress.Map(p => $"{p:P0}"), FontSize = 3f, Color = Dim },
                            }
                        },
                        new Layout
                        {
                            FlexController = { FlexDirection = FlexDirection.Column, AlignItems = Align.Center },
                            Children =
                            {
                                new Label { sText = Steps, FontSize = 3.3f, Color = Accent, Alignment = TextAlignmentOptions.Center },
                                new Label { sText = StepsNote, FontSize = 2.6f, Color = Dim, Alignment = TextAlignmentOptions.Center,
                                            sEnabled = StepsNote.Map(n => n.Length > 0) },
                            }
                        },
                        new Repeater<MapRow, Layout>
                        {
                            FlexController = { FlexDirection = FlexDirection.Column, AlignItems = Align.Center, Gap = 0.6f.pt },
                            SelectionMode = SelectionMode.None,
                            sItems = NextUp,
                            ConstructCell = cell => new Layout
                            {
                                FlexController = { AlignItems = Align.Center, JustifyContent = Justify.Center, Gap = 2.pt },
                                FlexItem = { Size = new() { y = MapRowCell.Height.pt } },
                                Children =
                                {
                                    MapRowCell.Build(cell, TitleWidth, _card, row => OnSelect?.Invoke(row)),
                                    new BsPrimaryTextButton { sText = cell.Map(c => c.Item.PlayText), FlexItem = { Size = new() { x = 20.pt, y = 5.5f.pt } },
                                                              sInteractable = Busy.Map(b => !b), OnClick = () => OnPlay?.Invoke(cell.Item) },
                                    new BsTextButton { Text = "To Solo", FlexItem = { Size = new() { x = 16.pt, y = 5.5f.pt } },
                                                       sInteractable = Busy.Map(b => !b), OnClick = () => OnToSolo?.Invoke(cell.Item) },
                                    new BsTextButton { Text = "Skip", FlexItem = { Size = new() { x = 12.pt, y = 5.5f.pt } },
                                                       sInteractable = Busy.Map(b => !b), OnClick = () => OnSkip?.Invoke(cell.Item) },
                                }
                            }
                        },
                        _card,
                        new Layout
                        {
                            FlexController = { AlignItems = Align.Center, Gap = 1.pt },
                            Children =
                            {
                                new Spinner { FlexItem = { Size = 4.pt }, sEnabled = Working },
                                new Label { sText = Status, FontSize = 3.2f, Color = Accent },
                            }
                        },
                        new Layout
                        {
                            FlexController = { Gap = 3.pt },
                            Children =
                            {
                                new BsTextButton { Text = "Start mode", FlexItem = { Size = new() { x = 22.pt, y = 5.pt } },
                                                   sInteractable = Busy.Map(b => !b), OnClick = () => OnRequestStartChange?.Invoke() },
                                new BsTextButton { Text = "Reset skips", FlexItem = { Size = new() { x = 24.pt, y = 5.pt } },
                                                   sInteractable = Busy.Map(b => !b), OnClick = () => OnRequestResetSkips?.Invoke() },
                                new BsTextButton { Text = "Explore", FlexItem = { Size = new() { x = 22.pt, y = 5.pt } },
                                                   sInteractable = Busy.Map(b => !b), OnClick = () => OnOpenExplore?.Invoke() },
                                new BsTextButton { Text = "Achievements", FlexItem = { Size = new() { x = 26.pt, y = 5.pt } },
                                                   sInteractable = Busy.Map(b => !b), OnClick = () => OnOpenAchievements?.Invoke() },
                            }
                        },
                    }
                },
            }
        }.Use();
    }
}
