# Decisions

Format: ID — date — decision — rationale. Open questions listed below with current recommendation.

## Made

- **D-001 — 2026-11-10 — Target Beat Saber 1.40.8 (for now).**
  User decision. 1.40.8 is also the best-supported version on BeatMods (135 verified mods; BeatLeader,
  ScoreSaber, PlaylistManager have nothing newer there). Keep game-touching code thin so later ports
  (1.42–1.44 = Unity 6000.0, 1.45 = Unity 6000.3) only touch the plugin/UI adapter layer.

- **D-002 — 2026-11-10 — Use Reactive v2** (unreleased `v2-dev` branch of reactive-mono). User decision.
  Avoids an imminent v1→v2 migration. Distribution/coexistence with BeatLeader's v1 on 1.40.8 must be solved (see Q-003).

- **D-003 — 2026-11-10 — Progression model = Option C (hybrid).** User decision.
  The plugin is primarily about tracking *skills*; each platform's actual progress (BL / SS / AccSaber
  rank, pp, AP) is still visible as reference.

- **D-004 — 2026-11-10 — Skill model must be data-driven from the BeatLeader player population.**
  User requirement. Map-type tags and the BL acc/pass/tech split alone are NOT sufficient. Analyze many BL
  player profiles; find lower-ranked players whose profile (difficulty of maps played, accuracy, etc.)
  resembles higher-ranked players, and chart a concrete progression from the lower profile toward the higher.
  Multiple top-end styles are viable on BL and must be modelled as distinct archetypes:
  low-star accuracy, mid-star (midspeed or tech) accuracy, high tech, speed, extreme (very hard maps).

- **D-005 — 2026-11-10 — Two starting modes.** User requirement. (a) Snapshot: start from the player's current
  scores. (b) Fresh start: for players returning after a break who may have lost skill — historical scores
  must not be assumed to reflect current ability.

- **D-006 — 2026-11-10 — Self-contained experience.** User requirement. Opening the plugin from the main menu
  takes over: everything else disappears. Choosing a map in the plugin starts it immediately (no level
  selection). Quitting/finishing returns to the plugin menu.

- **D-007 — 2026-11-10 — Population data: both sources (option 3).** User decision.
  Fit the model (trajectories, frontier detection, archetypes) from the local portaBLe data (Database.db +
  attempts export); routine refreshes (new maps, reweights, live values) from the public BL API.
  **Constraint:** the attempts data may be used for statistics and model training, but raw attempts must
  never be shipped with or retrievable through the plugin or its published model. Publish aggregates only.

- **D-008 — 2026-11-10 — Destination selection = inferred, then confirmed (option C), multi-specialisation allowed.**
  User decision. Plugin suggests the best-matching destination archetypes (plus a "balanced" option) with
  match %, what top players of that style look like, and estimated distance; player confirms and can change later
  without losing history. Players may follow **several specialisations at once**. Shared "foundation" path below
  the level where archetype trajectories diverge (divergence point to be determined from data).

- **D-009 — 2026-11-10 — Waypoint progress = layered (option C).** User decision.
  Waypoints are defined by profile similarity (honest, data-driven). The player sees the 3–4 skill gaps that most
  separate them from the next waypoint, each phrased as a concrete objective with recommended maps. Objectives are
  regenerated as the profile changes. Waypoint reached when the profile matches (single lucky plays can't game it).
  Natural milestones: waypoint reached, gap closed, personal records.

- **D-010 — 2026-11-10 — Fresh start = calibration guided by the old profile (option C).** User decision.
  Old profile sets a sensible starting difficulty (slightly below old level) → short adaptive calibration (~4–6 maps
  covering speed/acc/tech). Past peak kept as a "recovery ceiling"; recovery rate estimated from attempts data
  ("back to your old level in ~N sessions"). Calibration skippable (conservative estimate that self-corrects).
  Plugin suggests fresh start when last ranked play > ~2–3 months ago, never forces it.

- **D-011 — 2026-11-10 — The plugin keeps its own local play log.** User decision.
  Every level started through the plugin records its result (clear/fail/quit/restart, acc, misses, modifiers, time…).
  This log is the primary evidence for the player's current profile in both starting modes; BL data seeds the
  initial profile. Rationale: BL stores PBs only, so post-break sub-PB plays are invisible via the public API.

- **D-012 — 2026-11-10 — Build order = two parallel tracks, model-led (option C).** User decision.
  Track 1 (model): offline pipeline on portaBLe data + CLI that prints any BL player's profile, archetype matches,
  next waypoint, gaps, objectives; validated by the user's expert review and a temporal back-test.
  Track 2 (plugin shell, de-risking): menu button + self-contained flow, download + direct start of a hard-coded map,
  return to our menu, BL upload still working, local play log, one Reactive v2 screen.
  Both share a Unity-free, fully tested Core library (profile/path/objective models and logic).

- **D-013 — 2026-11-10 — Model tooling = Python for training, C# for everything else (option B, "for now").**
  User decision. Feature extraction and player-side inference live ONLY in the C# Core (identical in CLI and
  plugin by construction). C# pipeline uses Core to extract features → tidy data files → Python (scikit-learn/pandas)
  explores and fits → versioned model JSON → consumed by Core. Revisit if Python step becomes a burden.

- **D-014 — 2026-11-10 — Repository layout & tooling.** User approved.
  git repo (branch `main`, local only); legacy BSMT template deleted (user approval). Layout: `src/` (Core
  netstandard2.0 no I/O; Data netstandard2.0 API/persistence; Plugin net48 — not yet created, waits for the
  Reactive v2 dev instance), `tools/` (Tools net10 console: extract / player / backtest), `training/` (Python),
  `tests/` (net10 xUnit), `data/` (gitignored, never committed). SDK pinned to .NET 10 via `global.json`
  (machine default is an 11 RC; Reactive.Compiler needs Roslyn 5 = .NET 10). Solution file = `SkillProgression.slnx`.

- **D-015 — 2026-11-10 — Population database = "Prod Autoreweighted".** User decision.
  File: `../portaBLerebalancer2/wwwroot/db-20261104211323-3944.db` (newest catalog entry "Current production
  (autoreweighted)"; 146,111 players, 4,415,434 scores, 3,968 leaderboards, scores up to 2026-10-28).
  Open the DB read-only (`mode=ro`). Other variants only for comparison.

- **D-016 — 2026-11-10 — Dev environment = the existing 1.40.8 instance (no separate copy).** User decision.
  Installed BL `reactive2`+1.40.8 patch build and Reactive v2 (`v2-dev` 5e6a0a0); removed stale
  Reactive.BeatSaber.Components.dll. Backup + restore steps: `data/dev-env/` (gitignored, local only).
  Consequence: this instance's BeatLeader lacks 0.10.666's extra features until restored.

- **D-017 — 2026-11-10 — Two-stage feature work (refines D-013).** User approved.
  Exploration: Python reads the population DB and attempts directly to prototype features (outputs stay in `data/`).
  Production: chosen features are implemented + unit-tested in C# Core; `extract` regenerates feature tables via Core;
  the published model is fitted only on Core-computed features. Python-only features are discarded.

- **D-018 — 2026-11-10 — Destinations are expert-defined rules; data tunes thresholds (option B).** User decision.
  Five destinations: **low-star acc** (most top-play pp on < 5★, very high acc; path never pushes toward midspeed),
  **mid-star acc** (5–9★, high acc; midspeed/tech variants to be checked with data), **high tech**, **speed**,
  **extreme** (most top-play pp at ≥ 13★ effective, mostly < 95%). All ratings modifier-adjusted.
  Speed modifiers are NOT a destination: a per-path option (training tool / higher effective stars), not suggested
  on low-star maps. Data supplies thresholds, population sizes, trajectories, divergence points, objectives.

- **D-019 — 2026-11-10 — Mid-star acc = accuracy + choice, split into midspeed and tech variants.** User decision.
  A mid-star acc player has high accuracy on ~5–9★ maps AND could clear harder maps but earns pp from accuracy there.
  The range splits into **mid-star midspeed acc** and **mid-star tech acc** (tech maps on the slower/easier side
  compared to high tech). Many players strongly prefer tech over non-tech midspeed → the plugin must offer both.
  Destinations are now six: low-star acc, mid-star midspeed acc, mid-star tech acc, high tech, speed, extreme
  (+ a "not yet specialised" state for players matching none).

- **D-020 — 2026-11-10 — Mid-star tech acc is a phase, not a destination; "mid-star" is defined by speed.** User decision.
  Supersedes the six-destination list of D-019. Destinations are back to five: **low-star acc, mid-star (midspeed)
  acc, high tech, speed, extreme**. Mid-star tech acc = an early phase of the high tech path (slower tech maps), which
  still satisfies D-019's "offer the tech option". "Mid-star" is delimited by **pass rating (speed)** of top plays,
  not stars (tech maps carry more stars for the same speed). High tech example player provided (anchor list, `data/anchors.json`).

- **D-021 — 2026-11-10 — Destination names and boundary rulings.** User decision.
  Names: **Accuracy** (was low-star acc), **Midspeed** (was mid-star acc), **High Tech** (short: Tech), **Speed**,
  **Extreme**, **Unspecialised**. Rulings: (1) Extreme = mostly very high-star maps (high pass AND tech at once),
  challenge-seeking, usually low accuracy there; naturally overlaps Speed/High Tech — if too hard to separate, fold
  into Speed (or High Tech). (2) High-acc players at pass ≈7–7.5 (ranks 18, 41, 42) are Midspeed (high end of
  midspeed). (3) The rank-1 player (pass 9.5 / tech 7.75) is High Tech (best high-tech player in the world,
  also decent at speed).

- **D-022 — 2026-11-10 — Waypoint level = hybrid (option C); improvement is two-dimensional.** User decision.
  Waypoints of each path are ordered by that path's own skill axis (Speed: pass rating; High Tech: tech rating;
  Accuracy: acc vs predicted on slow maps; Midspeed: acc on pass ~5–8 maps; Extreme: effective stars) and labelled
  with the typical equivalent global rank. User: on every path there are two kinds of improvement — **playing harder
  maps (higher ratings)** or **improving accuracy on the same ratings**. → Each waypoint has a difficulty part and an
  accuracy-at-difficulty part; gaps/objectives come as "push" (harder maps) and "polish" (better acc at current
  ratings). Claude proposal: order waypoints by path-specific weighted pp (pp already combines both), keep the two
  components separate inside each waypoint.

- **D-023 — 2026-11-10 — Map-pool focus after the MVP (option B).** User decision.
  MVP recommends BL-ranked maps only. From day one the data model and pipeline store, per map, pool membership
  (BL / ScoreSaber / AccSaber ranked) and BL ratings (available for all maps), so pool choice later = filter + SS/AccSaber
  panels. AccSaber focus only for the Accuracy destination.

- **D-024 — 2026-11-10 — Self-contained flow shows the game's gameplay setup panel.** User request (refines D-006).
  Our flow's left screen = the game's own GameplaySetupViewController (modifiers, player options, environments,
  colors), set up like solo mode; levels start with its values. Everything else in the menu stays hidden.
  Leaving the flow = the game's standard back arrow next to the title (user preference), no custom Exit button.

- **D-025 — 2026-11-10 — Recommendations = blend, then learn (option C).** User decision.
  Candidates from a gap-targeted difficulty window (slightly below the player's level → just past the next waypoint),
  ranked by what next-waypoint peers played, with a diversity rule (no single map type dominating). Push and polish
  both shown, ordered by normalised gap weighted by the path's prior (Accuracy → polish first, Extreme → push first).
  Later: use the plugin's play log to measure which recommendations were followed and whether those players reached
  the next waypoint faster, and re-weight the ranking.

- **D-026 — 2026-11-10 — Architecture approved; pp via lookup curves (option B).** User decision.
  docs/ARCHITECTURE.md (Core data flow, model.json contract) approved. Core does not port the population DB's pp
  formula: model.json ships per-map, per-speed-modifier acc→pp lookup curves; Core interpolates. Internal pp only.

- **D-027 — 2026-11-10 — There is always a next recommendation.** User requirement: even the best player in the
  game must get recommendations for what to play next to improve. Beyond a path's last waypoint the plugin generates
  an open-ended "next step" (beyond the player's own level by the path's typical step) instead of "top reached".

- **D-028 — 2026-11-10 — Style mix replaces the single "arrived" label; rank-milestone waypoints.** User approved.
  Player header = share of top-30 pp per style (each play in exactly one style: Extreme ≥13★ eff., Accuracy pass ≤3,
  High Tech = tech-led or BL-tagged "tech" (tag dropped by D-053), Midspeed pass ≤8, Speed otherwise) with **established** styles marked
  (share ≥25%, Extreme ≥40%, plus that destination's criteria on those plays). "Arrived" no longer shown: it read as
  "reached the top". Waypoints cut at equivalent-rank milestones (40k … 25/10) — finer near the top. Extreme path only
  counts maps ≥10★ effective.

- **D-029 — 2026-11-10 — In-game experience rules (UX review of the MVP structure).** User decisions.
  1. First run asks: **start fresh** or **import from BeatLeader**. The choice stays available later (settings) and
     changing it always requires confirmation.
  2. The player can **switch the style they focus on at any time**; recommendations switch automatically. "Next up"
     follows the **current focus style** (not a blend). Any recommendation can be **skipped** to get a new one.
  3. **Smaller steps:** add more, smaller steps between waypoints so objectives feel achievable in the short term.
  4. Right panel shows live **BeatLeader, ScoreSaber and AccSaber** rank/pp/AP (supersedes "SS/AccSaber later").
  5. Path detail / overall layout: user wants to judge it in-game before final decisions.

- **D-030 — 2026-11-10 — Missing a target never costs anything; 3 misses move a map down.** User approved.
  Profile uses best plays, so bad runs never lower the level; every play is still logged. Result line shows the delta
  to target / PB, map stays in Next up with Retry. After **3 unsuccessful attempts** on a map (fail, or clear below
  target — Claude's interpretation of "3 fails"), the map moves down the Next up list and an easier map for the same
  objective comes up. Skipping is always allowed and is not a miss.

- **D-031 — 2026-11-10 — "Explore" side feature.** User request. A button next to Start mode opens Explore (back arrow
  returns to Training): fresh lists of maps for a chosen style, mode **Improve a score** (played, expected to beat the
  PB) or **Never played**, a slider **Easier ↔ Harder** (steps of ~0.35 × the path's difficulty spread around the
  player's level), "New list" for a different random pick, and a personal **expected accuracy** per map
  (Claude design: map's BL predicted acc + the player's own residual vs prediction on that style as a pp-weighted
  linear function of difficulty, slope ≤ 0). Independent of objectives, but plays use the same launcher/log so they
  can complete a milestone/step. Difficulty labels everywhere: [E] [N] [H] [Ex] [Ex+] (user format).

- **D-032 — 2026-11-10 — Explore when maps run out: auto-widen + counts (A + B).** User decision.
  A: below 10 candidates the window widens one step at a time (max 4) and the screen says "Few maps here - range
  widened to …". B: a line under the slider shows candidates per position for the current mode/style. Fix: the window
  is clamped to where candidates of the current mode exist (Extreme/low High Tech pointed at empty ranges).
  Data point: the user has played 2,262 of 3,894 BL-ranked difficulties (e.g. 42 unplayed Midspeed maps at their
  level). Later (with D-023): unranked maps — BeatSaver catalogue (SongDetailsCache / API), BL ratings fetched per
  candidate, quality filter (upvote ratio, votes, curated/verified) — user unsure how it would work, open design.

- **D-033 — 2026-11-10 — Achievements & history (approved list).** Types: milestone reached (from milestone 2),
  short-term step completed, style established, personal record (hardest clear per path in 0.5 bands from 1.0),
  consistency (5 different maps at your level on a path, cleared through the plugin in a week), comeback (fresh start,
  back to a pre-fresh-start milestone), platform rank thresholds (10k … 10), and official points thresholds
  (user addition, tuned on live leaderboards 2026-11-10 to start at 8,000 pp / 4,000 AP and tighten near the
  top: pp 8k,10k,12k,13.5k,15k,16k … 22.5k in 500 steps; AccSaber Overall 4k,8k,12k,16k,20k,22.5k,24k … 33k;
  AccSaber categories 4k,5.5k,7k,8k,8.5k … 11.5k). Stable ids, never twice; first run and
  first-seen platforms recorded quietly as "earned before". Daily snapshots + BL daily rank history back-fill in
  `UserData/SkillProgression/progress.json`. UI: Achievements button → "Achievements | History" (Almost there with
  progress bars, Unlocked list; global-rank line chart (log, inverted) and focus-style milestone chart); unlocks
  appended to the result line after a play.

- **D-034 — 2026-11-10 — Achievements by type, history by source (user review of D-033).** Achievements tab: a
  dropdown picks the type (Almost there, Milestones, Personal records, Short-term steps, Styles, Consistency,
  Comebacks, Platform ranks, Platform pp / AP); the list shows every achievement of that type in order, unlocked
  (✓ + date or "earned before") and locked (progress bar on the next one, "locked" after). Unfinished progress is
  never shown as 100%: record progress is measured from the previous 0.5 band and capped at 99%, percentages are
  rounded down. History tab: a dropdown picks BeatLeader / ScoreSaber / AccSaber rank (each back-filled once from
  its API: BL daily since 2022, SS ~7 months, AccSaber a few points — extended by daily snapshots) or a style's
  milestone chart (defaults to BeatLeader). Wording "milestone 8, 40% toward milestone 9" replaces "Milestone 8.4".

- **D-035 — 2026-11-10 — Achievement set trimmed and made style-aware (user review of D-034).** Style buttons (as on
  Training, opening on the focus style) filter Milestones and Consistency; Almost there = the selected style + the
  style-free types. Types now: Almost there, Milestones, Consistency, Personal records, Platform ranks, Platform pp / AP.
  Removed: styles established (players specialise, so the set can't be completed), short-term steps (unclear),
  comebacks (don't push players into a fresh start). Consistency = tiers 5/10/15/20/25 different maps at your level on
  the style, cleared through the plugin within 7 days. Personal records are style-free, in 1-point tiers: hardest
  star (1-15), pass (1-18), tech (1-17) and acc (1-16) rating cleared (caps = top of the ranked pool). "Hide achieved"
  button. Retired achievements stay in progress.json but aren't shown; records seen for the first time on an older
  progress file are recorded quietly. "Highest accuracy on X stars" = a records table (best accuracy on N to N+1 star
  maps, effective ratings), not achievements (user choice), shown in History ("Best accuracy per star" source).
  Lists show only the next locked achievement of each series (user): unlocked ones + e.g. "top 100" at rank 250;
  "top 50" appears once top 100 is unlocked. Clear records have no progress bar or %: cleared or not (user); they never appear in
  Almost there.

- **D-036 — 2026-11-10 — Play log v2: No Fail soft fails and pauses (user go-ahead).** PlayRecord version 2 adds
  `SoftFailed` (No Fail on and energy reached 0 during a plugin-started play: the game reports a clear),
  `SoftFailSongTime` and `Pauses`, tracked in the standard game scene (SiraUtil Location.StandardPlayer,
  `GameplayTracker`; only while a plugin-started play is active, restarts tracked afresh). A soft fail is not a pass:
  it is not evidence, never meets a target and counts as a miss (3-miss rule); the result line is the normal
  "Failed" one (user). Detection: energy <= 0 each frame while the play was started with No Fail (the energy counter's
  event and noFail flag don't reflect the modifier on 1.40.8; verified in FPFC). Version 1
  records load unchanged (no soft fail, 0 pauses). Pauses are recorded only, for later use (adaptive steps, D-030).

- **D-037 — 2026-11-10 — Map rows (user).** Training Next up and Explore titles show the star rating after the
  difficulty ("Song [Ex+]  9.47★"; same ratings as the axis value, effective for speed-modifier PBs). The grey detail
  line uses fixed columns (TMP `<pos>`) so kind, axis rating, target / expected, now (0% when unplayed) / best and misses line up.

- **D-038 — 2026-11-10 — Polish around the next waypoint's difficulty (user choice).** A waypoint's accuracy target is
  what its players reach on maps of its typical difficulty; beating predicted acc is harder on harder maps. When the
  player's path difficulty is above the next waypoint's, accuracy (polish) objectives pick their played maps within
  ±0.75 of that difficulty (e.g. Accuracy 7→8: ~4.25★ instead of the player's 6.5★), keeping the same target. Falls
  back to the player's own level when nothing there needs polishing. Alternative not taken: difficulty-adjusted targets.

- **D-039 — 2026-11-10 — Progress bar = profile distance (implements D-009; user choice).** Progress toward the next
  milestone blends three dimensions — path pp, difficulty, accuracy vs predicted — each a 0..1 share of the step from
  the current to the next milestone's typical players, capped at 1 so a surplus can't hide a gap, weighted by the
  squared step size in player-spread units (pp's step = 1). Gated paths: the bar can't exceed difficulty progress.
  Milestones themselves are still reached by path pp (D-028). Per-dimension values kept in `DimensionProgress`.

- **D-040 — 2026-11-10 — Fresh-start calibration = adaptive, one map at a time (implements D-010; user choice).**
  After a fresh start, a style with an old level (from the full BeatLeader history) and no progress since the fresh
  start is calibrated when focused: Next up shows one map, first at 85% of the old level on the style's axis (start and steps revised by D-050); a success
  (pass, not a No Fail soft fail, at the target = predicted acc + nearest waypoint's residual) steps up, a miss steps
  down, first step 10% of the old level, halved at each change of direction; ends after 5 maps or once the step is
  under 2.5%. The estimate is capped at the old level (recovery ceiling). Afterwards, starter maps aim at the estimate
  until the style has enough plays for normal analysis. "Skip calibration" → cautious level (85% of the old level).
  Skipping a calibration map picks another at the same level. Picks are stored per style in state.json and cleared
  when the start mode changes. Not done: recovery-rate estimate (needs attempts data, D-007).

- **D-041 — 2026-11-10 — ScoreSaber / AccSaber pools = a recommendation filter (implements D-023; user choice).** A "Map
  pool" dropdown next to the style buttons (BeatLeader / ScoreSaber / AccSaber / Any ranked, saved in state.json)
  decides which maps Next up, calibration and Explore recommend (accuracy polish and Explore "Improve" too). Progress
  and milestones are measured the same way. AccSaber applies to the Accuracy style only; elsewhere it falls back to
  BeatLeader. The model now also holds the SS- / AccSaber-ranked maps that aren't BeatLeader-ranked, with BeatLeader's
  own ratings (`training/fetch_pool_ratings.py`, `/leaderboards/hash/{hash}`, cached in data/explore/08_pool_ratings)
  and acc→pp curves = mean of the 5 BeatLeader curves with the closest (pass, acc, tech, predicted acc) ratings (D-026
  lookup curves, no formula port). They have no peer popularity. Plays on them now also earn (estimated) pp.
  Default and first choice = "Any ranked" (user; state.json v2 migrates older files to it). The same dropdown sits next
  to the style buttons in Explore.

- **D-042 — 2026-11-10 — Adaptive step sizes (refines D-029/D-030; user choices).** Signals: success, fail, No Fail
  soft fail (pauses not used). Over the last 20 plugin plays on the focus style's maps (practice, quits, restarts
  ignored): reaching the target +1, fail / soft fail -1, clear under the target 0. The mean sets the short-term steps
  per waypoint gap: 4 - 1 x mean when >= 0 (down to 3), 4 - 2 x mean when < 0 (up to 6); 4 with fewer than 5 plays.
  The per-map accuracy gain cap (0.5% at 4 steps) scales by 4 / steps. PlayRecord now stores the target shown
  (`TargetAccuracy`: Next up / calibration target, Explore expected acc); older records without one count a pass as a
  success. Missing still never lowers the level (D-030).

- **D-043 — 2026-11-10 — Release and unranked maps (user).** Release = a .zip on a GitHub release with everything
  needed (plugin, `UserData/SkillProgression/model.json.gz`; Core/Data libs no longer separate since D-046; mod
  dependencies incl. the compression libs are declared in manifest.json, not bundled), shipped by the user only once Reactive v2 is
  public together with a matching BeatLeader build (closes Q-003 and model hosting: the model is bundled, no download).
  Unranked maps in Explore (D-032) postponed: BeatLeader ratings would have to be fetched per song for the whole
  BeatSaver catalogue (one call per song at ~3-4 / s), many hours to more than a day.
- **D-044 — 2026-11-11 — Mod requirement filter in Explore (user choices). SUPERSEDED same day by D-045: filter,
  `MapEntry.Requirements` and pipeline bits removed (BeatLeader doesn't rate modded maps, unrated maps are excluded).** A "Mods" dropdown in Explore: None
  (default) / Noodle / Mapping Ext. / Vivify / All, meaning **only that mod** (None = vanilla maps only, a mod = only maps
  using it, All = everything); applies to both Explore modes, not to Training; kept per session (not saved). Stored in
  model.json as `MapEntry.Requirements`, a list of **SongCore names** ("Noodle Extensions", "Mapping Extensions",
  "Vivify"), omitted when empty, so BeatLeader and future BeatSaver/curated sources map into one format. **Chroma is
  ignored** (counts as vanilla): sources can't tell required from suggested Chroma, and the launch check catches the rare
  map that truly requires it. Chosen over an automatic installed-mods filter because curated maps are planned for
  Explore. Source today: BL `difficulty.requirements` bits for the SS/AccSaber extras; BL-ranked maps are assumed vanilla
  (not verified; the population DB has no requirements column). Current pools contain **no** such rated map.
  Safety net: `LevelLauncher` refuses to start a map whose `_requirements` aren't registered SongCore capabilities.
- **D-045 — 2026-11-11 — Curated maps in Explore (user choices).** (a) **Explore only**: Training stays ranked, and
  plays on curated maps never count for progression — `ProgressionEngine.Catalog` holds ranked maps only, Explore uses
  `ExploreCatalog` (all maps); Explore's level and accuracy estimate also come from ranked plays only. (b) **Build time,
  in the model**: `training/fetch_curated.py` (BeatSaver curated list + BL ratings per song, cached) → `build_model.py`
  sets `Curated`/`BeatSaverScore` on model maps and adds rated curated maps ranked nowhere (ratings, no pp curves). Maps
  curated after a build appear with the next model. (c) **Unrated maps excluded**: BL doesn't rate modded maps, so the
  D-044 Mods filter was removed entirely (launch check kept). (d) **UI**: "Curated" is an extra entry in Explore's pool
  dropdown; ranked entries still sync with Training, Curated is Explore-only and kept per session. (e) **Improve a
  score** on Curated also uses the player's **unranked BeatLeader PBs** (`type=unranked`, own cache file
  `beatleader-unranked-scores.json`, synced once per session on first Curated use; never used by progression).
  Claude choice: Curated "never played" lists are ordered by BeatSaver score (no peer popularity without population
  scores).
  First build (2026-11-11): 13,020 curated songs → 29,210 rated Standard difficulties (1,336 unrated skipped); 3,816
  model maps flagged curated, 25,394 curated-only maps added; model 33,455 maps, 41.5 MB raw / 7.3 MB gz (was 4.2 MB);
  check-anchors 11/11.
- **D-046 — 2026-11-11 — One shipped DLL: Core/Data sources compiled into the plugin (user choice, option B).** The
  plugin project compiles `src/SkillProgression.Core/**/*.cs` and `src/SkillProgression.Data/**/*.cs` (linked, minus
  obj/bin and Core's duplicate `IsExternalInit`) instead of referencing the projects; nothing goes to `Libs/` any more
  (the game's Newtonsoft.Json stays external). Core and Data remain separate projects for the tests and the CLI, and the
  plugin must not reference them. Chosen over ILRepack (no extra build dependency, no post-build merge, PDB line numbers
  kept). All projects share LangVersion/Nullable via Directory.Build.props, so the code compiles identically.
- **D-047 — 2026-11-11 — Explore's "Your level" = the difficulty Training works at (user choice, option A).** Explore
  centred on the player's own level (pp-weighted median of top style plays), Training on its top objective: on Accuracy
  the user's own level was 6.45★ (low-pass maps up to 7.5★ count as Accuracy) while Training polished around the next
  waypoint's 4.25★ (D-038), so Explore showed 6–6.7★ maps. Now slider 0 = `Objective.MapCentre` of the style's top
  objective (push: next waypoint difficulty; polish: D-038 centre), else the starter's, else the player's own level;
  computed with Training's pool and evidence (ranked only). Applies to every style: push styles centre on the next
  milestone (user's data: Speed 6.66 → 8.16 pass, Extreme 10.41 → 12.95★). Follow-ups (user, same day): slider 0 is
  labelled **"Training level"**; after a **fresh start** Explore uses the calibrated level like Training (calibration
  estimate when done, next calibration map's level while running, cautious level when skipped; read-only, no picks);
  **easier positions are shares of the level** (-1/-2/-3 = 85% / 70% / 50%; harder stays level + 1..3 steps of
  0.35 × spread), because steps alone only reached ~0.8★ below the level on Accuracy (user's data now: 4.25 → 3.61 /
  2.97 / 2.12★). The window still clamps to where the style has maps (High Tech / Extreme bottom out at -2).
- **D-048 — 2026-11-11 — AccSaber pool = Accuracy only (user; refines D-041; style lock replaced by tracks, D-061).** Choosing AccSaber (Training or Explore)
  focuses the Accuracy style and locks the style buttons (Reactive's `BsSegmentedControl` can only disable the whole
  control, so all five look disabled with Accuracy selected). With AccSaber, every AccSaber map is an Accuracy map for
  **recommendations** (Next up, starters, calibration, Explore) via `PathRules.IsRecommendable` — 4 of ~600 have a pass
  rating above the Accuracy limit. Progress is still measured with the style rules (`IsRelevant`), pool-independent.
- **D-049 — 2026-11-11 — Solo menu "To improve" tab (user, from a player suggestion; option A over a playlist).**
  Revisits D-006 / Q-008 as an **optional extra path**: direct start from the plugin stays. Explore's Improve mode has
  "Open in Solo": it saves its settings (style, pool incl. Curated, slider position) in state.json `ToImprove`, downloads
  the list's missing maps and opens the game's Solo menu on a new level category tab (after Favorites / All, icon
  `Resources/to-improve.png`) holding a pack of Explore's Improve list for those settings (top candidates in order, no
  shuffle), first map selected (the game ignores the difficulty in the start state). The tab is Solo-only, shown once
  the list has downloaded maps, and **rebuilt after every Solo play** (after the results screen). **Solo plays = scores
  only** (user): cleared, non-practice Solo plays without a No Fail soft fail (2026-11-28, user: a No Fail clear whose
  energy never reached 0 counts, same rule as plugin plays; GameplayTracker now flags `PlaySession.SceneSoftFailed` for
  every No Fail play) go to `solo-scores.json` (best accuracy per map,
  `EvidenceSource.LocalSolo`), used as evidence like BeatLeader PBs; never in the play log (steps, 3-miss rule,
  calibration, achievements unchanged). **Resync on open** (user): opening the plugin from the main menu resyncs
  BeatLeader (incremental) and the next Curated list resyncs unranked PBs. Implementation: SiraUtil Affinity patches
  (menu-scoped), see TECH_FINDINGS. Known risks: game updates changing these methods; BetterSongList's saved category is
  reset to "All" when our tab is selected so removing the mod can't crash Solo. Same day (user): the button also works
  in **Never played**; the tab follows the mode Explore showed (label/pack "To improve" or "Never played", saved as
  `ToImprove.Mode`). Never played maps are downloaded when the button is pressed, not after plays (a SongCore refresh in
  the Solo menu could reset it), so that list shrinks as maps get played until the button is pressed again.

- **D-050 — 2026-11-11 — Calibration starts at the bottom of the style pool (revises D-040; user, after a real comeback).**
  Starting at 85% of the old level was far too hard after a long break. Calibration now runs between the easiest
  recommendable map of the style in the current pool (`Calibrator.Bottom`; the first pick's level once picked, so a pool
  change mid-calibration doesn't move it) and the old level ("range"). Growing steps (user choice over fixed steps or
  a lower share): first step 1/8 of the range, doubled after each success until the first miss, then halved at each change
  of direction; the level stays inside the range. Ends after 7 maps, once the step is under 10% of the range after a miss,
  on a miss at the bottom or on a success at the old level. Unchanged: target = predicted acc + waypoint residual, a
  Quit doesn't count, skipping a map picks another at the same level, "Skip calibration" → 85% of the old level.
  state.json v3 clears existing picks so running calibrations restart from the bottom. Result line after a calibration
  map says it counted and which way calibration moves (no more "Try again or skip": the map is replaced).
- **D-051 — 2026-11-11 — "New maps at your level" when only path pp is behind (user choice, option 1 of 3).**
  After a fresh start the user had 5 Midspeed clears at ~6.0 pass: milestone 1/8 by path pp, but already past
  milestone 2's typical difficulty (5.09), so the push gap was 0 and the push objective (all new maps) disappeared;
  Next up held a single polish replay. Now, when difficulty is at the next waypoint but path pp is below it, the push
  objective becomes `AtLevel`: unplayed maps within ±0.5 (`PathAnalyzer.AtLevelWindow`) of the player's difficulty,
  ranked by peers at the next waypoint, gap = missing share of the pp step (capped at 1), priority as push. Header:
  "Next clear target - new maps around 6.04 pass rating". Rejected: topping up short lists with new maps (hides the
  reason) and keeping starter maps after a fresh start (fixes only that case). Same session: the accuracy step is shown
  as the average accuracy to reach on the style's top plays plus the gain ("95.5% (+0.6%)"), not acc vs predicted.
  In-game fixes (user, same day): after a Solo play the list's missing maps **are** downloaded (SongCore's refresh keeps
  the selected tab, verified in its source) and the tab re-shows; tab row widened so the 5th tab is clickable; the list
  is shown like Favorites (no pack cover / header / "Buy" panel, order kept). Difficulty (user choice: auto-select
  only): songs from our tab open on the recommended difficulty/characteristic (prefix on StandardLevelDetailView.SetContent
  swapping the last-used defaults; the saved last-used difficulty is untouched); the list rows are unchanged.
- **D-052 — 2026-11-13 — Maps with missing ratings are left out of the model (user).** Every rated map fits at least
  one path (Accuracy / High Tech / Speed partition the pass-tech plane), but 28 unranked curated maps had BeatLeader
  stars/acc ratings with pass and tech 0 on every modifier, so they defaulted to Accuracy. `build_model.py`
  (`has_ratings`) now drops added pool/curated maps whose nomod Stars, Pass, Acc or Tech is not > 0 (no BL-ranked
  or SS/AccSaber map was affected). Model: 33,455 → 33,427 maps; anchors 11/11.
- **D-053 — 2026-11-13 — Style mix uses the paths' tech rule; BL "tech" tag dropped (user, option B; revises D-028).**
  The style mix counted BL-tagged "tech" maps as High Tech but the paths did not, so a player could be labelled Tech
  by maps the Tech path never counts or recommends. 118 of 731 tagged ranked maps weren't tech-led by ratings (median
  tech/pass 0.72, e.g. Count down 321, Feral, 666); user: those are mostly speed/extreme maps because of their pass
  rating. `StyleOf` now uses ratings only, the same rule as `PathRules.TechLed`. Rejected: adding the tag to the
  paths (A) and keeping the mismatch (C). Effect: the round-3 top High Tech anchor goes from Extreme 37 / High Tech 30 /
  Speed 27 to Extreme 37 / Speed 30 / High Tech 26, both still established, so the main style (largest established)
  is Speed. Leaning (separate model, still uses the tag as a feature) stays High Tech 78 %; anchors 11/11.
- **D-054 — 2026-11-14 — Unranked BeatLeader PBs count for progression on SS / AccSaber-ranked maps (user).** Player
  feedback (high-ranked AccSaber player): "current score 0%" on AccSaber maps they had all played. AccSaber scores are
  BeatLeader scores (`blScoreId`), but only 47 of the 602 AccSaber maps are BeatLeader-ranked; the other scores are
  `type=unranked` on BeatLeader, which we only fetched for Explore's Curated pool (D-045). That player: 598 AccSaber
  scores, 47 visible. Now the plugin syncs unranked PBs with the ranked ones on every Training sync (own cache file,
  incremental, second half of the import bar; full import screen also when only the unranked cache is missing) and they
  are evidence everywhere. The ranked catalog decides what counts: SS / AccSaber-ranked maps do (pp from the D-041
  curves), maps ranked nowhere still only serve Curated (D-045 unchanged). The separate once-per-session Curated sync was
  removed. CLI `player` / `check-anchors` use both lists; anchors 11/11 (e.g. an Extreme anchor now reads 4,285 PBs, 487 on ranked maps;
  the reporting player 1,968 rated instead of 885). Not covered: BeatLeader statuses other than ranked / unranked (e.g. qualified) are not fetched.
- **D-055 — 2026-11-14 — New-map accuracy targets = the player's usual accuracy + one short-term step (user, option A).**
  Same feedback: every AccSaber suggestion missed its target by 0.3–0.4%. Push / "new maps at your level" targets were
  predicted acc + the next waypoint's residual; past the last waypoint that is an open-ended step over the top-15 (most
  replayed) plays' residual: +0.4% for that player, who gets +0.01% vs predicted on AccSaber maps. Now a new map's target =
  Explore's `AccuracyEstimator` (pp-weighted fit of acc vs predicted over all the player's style plays, by difficulty)
  + (next waypoint residual - player's residual) / 4 when positive, capped at 99.95%; Training and Explore now agree.
  That player: ONE SPARK 99.4% → 99.0%. Unchanged: polish targets on played maps (waypoint residual, short-term gain
  cap), starter maps and calibration targets (waypoint residual), progress measurement. Rejected: a residual per pool (B)
  and only dropping the open-ended accuracy step (C, still ~0.2% too high). The step uses the default 4 steps, not the
  adaptive count (D-042).
- **D-056 — 2026-11-14 — NJS per map in the model, shown after the star rating (user: option A, NJS only).** Same
  feedback asked for info to choose a jump distance / reaction time. Every model map gets `Njs` (0 = unknown): BL-ranked
  maps from the population DB `Leaderboards.Njs`, SS / AccSaber and curated maps from BeatLeader's `/leaderboards/hash`
  responses already cached by fetch_pool_ratings.py / fetch_curated.py (`difficulty.njs`) — same coverage as a BeatSaver
  crawl (option A), without a new fetch. Offset (needed for jump distance / reaction time) not stored (user: NJS only).
  Map rows in Next up and Explore: "Mapper - Song [Ex+]  9.47★  18 NJS" (omitted when unknown). JDFixer with the
  plugin's direct start: untested.
- **D-057 — 2026-11-14 — "To Solo" button on map rows (user, from player feedback; option A).** So that mods working in
  the Solo menu (e.g. JDFixer's per-map preferences) apply, Next up and Explore rows get "To Solo" next to Play: it
  downloads the map if needed and opens the Solo menu on **All** (custom levels pack) with the song selected and its
  difficulty preselected (StandardLevelDetailView.SetContent prefix, like D-049). The handoff (map + the row's target:
  Next up / calibration target, Explore expected acc) lasts until the plugin is opened again. **Option A (user):** plays of
  that exact map and difficulty started from Solo count as **plugin plays** — play log entry with the target, so steps
  (D-042), the 3-miss rule (D-030), calibration (D-040) and achievements see them; soft fails and pauses are tracked
  (GameplayTracker starts when the game scene's beatmap key matches). Other Solo plays stay scores only (D-049; the
  handed-off map also gets its Solo score, a harmless duplicate). **Back arrow** (user: "easy way back"; native UI): during
  a handoff, Solo's back arrow returns to Skill Progression instead of the main menu (BetterSongSearch's route). Not done:
  Training's result line for a Solo play (Training just refreshes); "Open in Solo" (D-049) keeps returning to the main menu.
- **D-058 — 2026-11-14 — Peer-based accuracy targets: per-map accuracy by player level, shipped in the model (user
  idea; method approved by the user, scope still open).** Same AccSaber player: Training targets near or above the
  map's best score (e.g. 99.5% where the best is 99.51%). Cause: polish targets on played maps are still predicted acc
  + the next waypoint's residual (+0.4% past the last Accuracy waypoint, D-055 changed only new maps), capped at
  current + 0.5%, and polish is ranked by distance below that target, so the maps where BL's prediction is most
  optimistic come first. User idea: compare the player to peers of similar level and recommend the maps where they are
  below them. **Method (option 2, adjusted bands):** offline, a robust additive fit over no-modifier scores
  (acc[p, m] ≈ ease[m] + level[p], alternating medians, players with ≥ 30 maps of the pool) gives every population
  player one accuracy level; per map, the model stores on a level grid the median of (acc − level + grid level) of
  players near that level (window grown until ≥ 8 players). The plugin estimates the player's level from their own
  PBs (Core) and reads the map's value at that level = peer target; ease[m] + level only when a map has no band.
  Aggregate-only (D-007). Rejected: fetching each map's BeatLeader score list in the plugin (option 1: ~6 min and
  110 MB for the AccSaber pool on first use, costly refresh, API load), peers by global BL rank (C), additive only,
  additive fallback whenever a band is sparse, bands from recent scores only, blends. Evidence
  (`/leaderboard/{id}/scoregraph`, verified live anonymously 2026-11-14, also on unranked maps: every score of a map
  with player id, acc, rank, modifiers; all 611 AccSaber maps cached in data/explore/10_peers, local only): leave-one-out
  over 24 players, mean |target − actual| 0.268 vs 0.317 additive; within 0.03–0.05 of a direct peer search (20
  players just above + 20 just below on shared maps) for 3 of 4 named players. That player: polish targets 98.78–99.57
  instead of 99.00–99.93 (6 of their top 10 above the map's best score today); below target on 240 of 589 maps instead
  of 537. Known limits: the #1 player's targets are too hard (no one above, 18% at/above); a player inactive since
  2023 gets too-easy targets (85% at/above; harmless, polish only lists maps below target). Prototype scripts were
  throwaway (not in the repo). **Targets (user, option B):** every accuracy target the player sees — polish targets
  and their ranking (distance below the peer target), new-map / "at your level" targets and Explore's expected acc;
  today's rules stay as the fallback on maps without peer data. Calibration and starter targets unchanged (they aim at
  a waypoint, not at the player's current level). **Pools (user, option C):** all ranked pools — BL-ranked maps from
  the population DB (Scores: PlayerId, Accuracy, Modifiers; no fetch), AccSaber and SS-only maps (3,612) from
  `/leaderboard/{id}/scoregraph`, fetched once and cached by the training pipeline. Curated maps ranked nowhere keep
  today's rule. **Level scope (user, option C2 after a test):** one level per style × 3 difficulty bands (equal map
  counts along the style's axis: stars for Accuracy / Extreme, pass for Midspeed / Speed, tech for High Tech; 15 cells,
  each with its own fit and per-map bands; a map on several styles has bands per style); a player with < 10 maps in a
  band uses the style-wide level. Test (4.2M no-modifier scores, population DB + AccSaber cache; 97 held-out players:
  17 anchor/review, 20 of the top 400, 60 random; leave-one-out per map), mean |target − actual| / player ≥ target:
  one level 1.728 / 60%, per style 1.539 / 53%, pass bands (style-agnostic) 1.465 / 52%, **style × 3 bands 1.445 / 50%**,
  style × 2 bands 1.476 / 52%; best for 38 of 97 players; best on every style but High Tech (pass bands 2.134 vs
  2.153). That player's Accuracy maps: 0.112 (one level 0.386, per style 0.152). Results in data/explore/11_level_scope
  (local only). **Pipeline (user, option A):** the population fit runs in Python (`build_model.py`, like waypoints);
  Core does the player side (level per cell = median of acc − shipped ease, band lookup, fallbacks); the model ships
  band edges and per-map ease so Core never re-derives them; a CLI check compares Core's cell levels for the anchor
  players with Python's fitted ones after each build. Rejected: a C# Tools fit through Core (B: SQLite dependency in
  Tools, extra C# step, avoids ~3 lines of duplication). Claude defaults: `fetch_peer_scores.py` fetches scoregraphs of
  the SS-only and AccSaber maps once (compact cache: player, acc, modifiers, date); ~16 level points per map and
  style, each a median of ≥ 8 players. **Modifiers (user, option C):** scores count with no modifier or only OD (Old
  Dots: BeatLeader's tag for Old Dots mode / game versions before 1.20), PM, DA, GN, BE — none changes the song speed or
  makes the map easier — on both sides (`PeerTargets.Comparable` / `peer_targets.NEUTRAL_MODIFIERS`); speed and easier
  modifiers keep today's targets, and once the player has a peer level on the style, Accuracy rows and Explore
  "Improve" only list maps with a peer target, so fallback targets never mix into the ranking. Found in the first
  build: the reporting player's top 5 Accuracy rows were all OD / PM / FS PBs on the old rule (99.4–99.5%), 243 of their
  5,032 PBs use modifiers. **Built 2026-11-14:** `fetch_peer_scores.py` (4,167 maps, ~2.5 h first run, 108 MB cache),
  `peer_targets.py`, Core `PeerTargets` (Training polish targets + order, new-map targets, Explore expected), CLI
  `check-peers`; model 5.96M comparable PBs, 8,061 maps with curves, 9.4 MB gz (was 7.3); anchors 11/11; check-peers
  median |Core − fit| ≤ 0.03% for all 17 anchor/review players. That player's Accuracy rows: 98.8–99.0% targets, 0.1–0.2%
  above their PBs. Claude choices to confirm: new-map targets are the plain peer target (no D-055 "+ one step");
  Explore Improve keeps its +0.2% minimum gain (short lists for top players); the 4 AccSaber maps with pass > 3 have no
  Accuracy curve (today's rule).
- **D-059 — 2026-11-15 — NPS per map in the model, shown between the star rating and NJS (user: option 3 — NPS now,
  SPS later).** Player request: notes per second next to the stars. Every model map gets `Nps` (0 = unknown): SS /
  AccSaber and curated maps from BeatLeader's `/leaderboards/hash` `difficulty.nps` (already-cached responses,
  re-extracted by fetch_pool_ratings.py / fetch_curated.py); BL-ranked maps from the population DB as
  `NoteCount / NoteSpan` (no `Nps` column) — equals BeatLeader's nps within 0.01 on 1,705 of 1,779 difficulties present
  in both, the rest differ slightly (NoteCount / Duration was off by up to 35%). Map rows: "Mapper - Song [Ex+]  9.47★
  8.2 NPS  18 NJS" (each part omitted when unknown). **SPS (swings per second) considered instead (user question):**
  better speed measure (stacks / sliders / windows inflate NPS) but no source has it (BeatLeader and BeatSaver
  difficulties carry nps only; population DB has `PeakEbpm` for BL-ranked maps only, a peak, 0 elsewhere). It needs the
  Analyzer's swing detection (portaBLerebalancer2 `SwingCreation.cs`, MIT) run offline over every model map's .dat
  (BeatSaver zips, thousands of maps) → ROADMAP backlog. Not computed in the plugin: listed maps are usually not
  downloaded.
- **D-060 — 2026-11-22 — Map rows show each pool's own pp / AP; details on a hover card (user request).** Rows show
  cover, song + mapper and the goal line "Reach this acc   |   98.70% (500pp)  →  99.20% (530pp)" ("Clear this map" for
  push objectives and Explore's Never played; Explore's target = expected accuracy); everything else (difficulty, stars,
  pass / acc / tech, NPS, NJS, base JD, BPM, every platform's value, objective / misses or expected / best) is on a
  card shown while the row is hovered. **User choices:** pp on maps BeatLeader doesn't rank = the pool's own value
  (option 4: ScoreSaber pp, AccSaber AP); the row's value follows the pool (BeatLeader / ScoreSaber / AccSaber pools
  their own; Any ranked and Curated: BL pp if BL-ranked, else SS pp, else AP; the card lists all); the current value
  is read off the same curve at the accuracy shown, no modifiers (not the platform's stored score value: consistent
  arrow, works for local / Solo plays, no extra syncs; differs from the site for PBs with FS / SF etc.); hover popup
  card (not a fixed panel or click-to-expand). **Source:** live platform data, not the model's pp curves (D-026, a
  rebalanced pp space): BeatLeader `/pp/curve` (as PPCounter does since its PPv4 change — no formula port), ScoreSaber
  stars × 42.117 × curve, AccSaber curve × (complexity + 18) × 61 — all verified against live scores 2026-11-22
  (API_INTEGRATIONS.md). Fetched only for the rows on screen, cached a day (`UserData/SkillProgression/live-maps.json`);
  card ratings are BeatLeader's live ones, the model's until loaded. Base JD as the game computes it (half jump 4 beats,
  halved while > 18 m, + offset, ≥ 0.25 beats). **Claude defaults to confirm:** cover art on rows (BeatLeader's
  `coverImage`), card placed under the hovered row, Explore uses the same rows. Card is a Reactive `Overlay`, not a
  modal (modals add a full-screen raycast blocker that would steal the pointer from the row).
- **D-061 — 2026-11-22 — AccSaber pool: three category tracks True Acc / Standard Acc / Tech Acc (user request; revises
  D-048).** With the AccSaber pool, the style buttons become True Acc / Standard Acc / Tech Acc (AccSaber's three ranked
  categories) instead of five buttons locked to Accuracy. **User choices:** (1) option B, **separate tracks** (each its
  own level, steps, calibration, peer targets, focus and achievements), not filters on the Accuracy style;
  (2) **AccSaber-native** track definition: a track's maps = its category's AccSaber maps; difficulty axis = AccSaber
  complexity; play weight = AccSaber AP (curve(acc) × (complexity + 18) × 61) summed with AccSaber's own logistic
  weights (verified exact on 2 players, API_INTEGRATIONS.md); waypoints built **cross-sectionally** (no history: every
  BeatLeader score on the category's maps → each population player's category AP today → rank milestones, typical
  complexity and accuracy per milestone; push/polish prior = Accuracy's, not difficulty-gated); peer targets = D-058's
  fit per category (3 complexity bands each); (3) scope: Training (focus saved separately in state.json, starting on the
  category with the most AP; switching pools back restores the previous style), Explore (slider on complexity) and
  Achievements (milestones / consistency per category, milestone chart). Unchanged: the player header's style mix (five
  BL styles), the BL Accuracy style with the other pools, how progress is measured on the five styles.
  **Modifiers (user, 2026-11-22):** AccSaber bans No Obstacles, No Bombs, Slower Song and Small Notes (BL "SC");
  everything else counts at its raw accuracy, speed modifiers and Pro Mode included (confirmed on live scores: the
  True Acc #1's counted scores include 24 SF / FS PBs, a rank-1,000 player's two PM scores count). Track AP (Core
  `AccSaberTracks.Counts`, Python `BANNED_MODIFIERS`) uses that rule; residuals on tracks use the no-modifier predicted
  accuracy. Track peer targets keep D-058's comparable rule (they are about accuracy at equal difficulty).
  **Accuracy only (user, 2026-11-22: "clear doesn't really matter for AccSaber, it's all about improving accuracy";
  option A):** tracks never get a "clear harder maps" objective; their new-maps objective is always the D-051 one (new
  maps around the player's own complexity, for the AP they add); the progress bar weighs AP and accuracy only
  (complexity reported, not counted); the step line shows accuracy targets only; every track row (Next up and
  Explore's Never played) reads "Reach this acc", new maps tagged "New map objective".
  No Fail scores don't count (AccSaber's `/v1/modifiers` lists NF at x0.5, application unknown; user: leave it so).
  **Claude assumptions to confirm:** model stores each AccSaber map's category + complexity and the AccSaber
  curve / weight parameters at build time (offline; live values still shown on map cards, D-060).
  **New-map ranking on tracks (user, option 2 of 3):** peer popularity on tracks can only be cross-sectional (how many
  players near the next milestone have played the map — favours well-known maps, flattens near the top), so new maps
  in Next up and Explore's Never played are ordered by the AP a score at their target accuracy would add to the
  player's category total with AccSaber's weights (`AccSaberModel.Gain`, `PathRules.TrackGain`); popularity only breaks
  ties. Rejected: keep popularity as is; approximate history from score dates. Starter maps (< 5 plays) and calibration
  picks still order by closeness then popularity.
  **Implementation findings:** BeatLeader scores reproduce a player's AccSaber category AP exactly (rank-1 True Acc
  10,817 vs 10,816.9 live; a rank-1,000 player 6,688.6 vs 6,689, all 70 of their AccSaber scores found in the BL cache)
  but BL holds only ~3/4 of AccSaber's players (that player ranks 772 among them), so waypoints are cut at the AP
  AccSaber shows at each rank milestone (`/v1/leaderboards/{code}`, fetched at build time), not at ranks within the BL
  population; the Training header says "AccSaber True Acc rank 1,000". Complexity barely moves along a track (True
  ~3.5–3.8, Standard ~7.7, Tech ~10.3–10.7) while accuracy climbs: tracks are polish paths, as expected. Track AP
  counts plays without a banned modifier (`RatedPlay.Ap`), like the population side. Limitation: BeatLeader keeps one
  PB per map (by pp), while AccSaber keeps the best accuracy, so where a higher-pp SF / FS PB replaced a better
  no-modifier score on BeatLeader (29 of the True Acc #1's maps) AccSaber counts the older score we can't see; the AP
  still matches (10,816.9) because only the top ~30 scores weigh. That player: 118 counted plays vs AccSaber's 132. Tracks are analysed whatever the pool so
  their milestones accrue; the first time a progress file sees tracks, their achievements are quiet (no burst of
  celebrations after the update). With the AccSaber pool and no saved track, Training suggests the track with the most
  AP and saves it so Explore / Achievements open on it.
- **D-062 — 2026-11-22 — ScoreSaber pool: the five styles measured on ScoreSaber (user request; built).**
  Today the ScoreSaber pool only filters recommendations (D-041); levels are BeatLeader's. **User choices:** (1) keep the
  five style buttons, each style measured ScoreSaber-natively — SS pp, milestones at SS global ranks — with style
  membership and difficulty axis from BeatLeader's ratings (every SS map has them, D-041); (2) scores = the player's
  ScoreSaber scores (synced from SS's API, cached) + plugin plays until SS has them; no SS profile → starter maps.
  Verified facts (API_INTEGRATIONS.md): player scores best-first 100/page; pp = stars × 42.117 × curve(base acc),
  modifiers give no bonus, NF halves; total = Σ pp_i × 0.965^i (exact on the rank-1 player); global ranking 50/page
  (37,096 players; rank 1,000 = 12,174 pp). Waypoints cross-sectional like D-061, from ~60 SS players sampled around
  each rank milestone (their top scores; ~1,000–3,000 calls, minutes).
  **Defaults confirmed by the user:** (a) separate path ids ("SS Speed" etc., shown as the style name) so SS and BL
  milestones / achievements don't collide; titles "Speed (ScoreSaber) milestone 3"; (b) the style focus is shared
  between BL pools and ScoreSaber; (c) styles are rated at no-modifier ratings on SS (SS ignores speed modifiers);
  NF plays count at half pp like SS; (d) accuracy targets stay D-058's BeatLeader peer targets, map popularity stays
  BeatLeader's; (e) model gains each SS map's stars + the SS curve at build time; (f) rank ladder 30,000 … 10.
  **Implementation:** `training/fetch_scoresaber.py` (6,243 ranked leaderboards, curve, pp at milestones, top 300 scores
  of 1,019 players sampled around them; ~40 min) and `training/scoresaber_styles.py`; Core `ScoreSaberStyles`,
  `ScoreSaberModel`, `RatedPlay.SsPp`; Data `ScoreSaberClient` / `ScoreSaberScoreCache` (scoresaber-scores.json);
  the plugin analyses the SS styles on SS scores + plugin / Solo plays (whatever the pool, so milestones accrue) and
  merges them into the report; CLI `player <id> --source scoresaber`. SS pp modifiers: only negative realm values
  apply (NF -0.5 verified; NO / NB / SS / NA from the realm's `modifierValues`, unverified on scores).
  **Claude change to confirm:** waypoints use every sampled player with >= 5 plays of the style, not only players who
  arrived at it (04's rule): with no history the arrived filter left 4 Accuracy / 1 Extreme players in a quarter of the
  sample. Result: 10–12 milestones per style, 35–80 players each. Checks: Core's SS pp matches ScoreSaber (a rank-1,000
  player's Extreme path pp 12,174.7 vs his 12,174.0 total; the #1 21,996 vs 22,030); that player lands at the "rank
  ~1,000" milestone on Speed, High Tech and Extreme (gated styles). On the ungated styles (Accuracy, Midspeed: placed
  by path pp only) the same player first reached the rank-50 Accuracy and rank-100 Midspeed milestones (top players who
  only dabble pull the milestones' path pp down). **Accuracy gating (user, option 1 of 3):** SS Accuracy / Midspeed are
  `AccuracyGated`: no placement past a milestone whose (non-decreasing) accuracy vs predicted isn't reached within a
  quarter of the step from the previous milestone (a spread-based tolerance was ~2% on the 78–99% SS sample, too
  loose); the progress bar is capped by the accuracy share. Now: that player at rank ~1,000 (Accuracy) / ~2,000
  (Midspeed); the #1 at ~100 / ~25. Rejected: specialists-only milestones (thin at the top); keep as is.
- **D-063 — 2026-11-22 — User review round: full targets on improve rows, UI follows the ranked system.**
  (1) **"Skip calibration" removed** (user: skipping could leave no maps to play); old state files' skipped flags are
  still honoured. (2) **Start mode** covers every platform (it already did: Import = full BL history, which AccSaber's
  scores are, plus SS scores; Fresh ignores earlier scores on BL, AccSaber and SS) — texts now say so ("Import my
  scores"). (3) **Improve rows aim at the full target** (user, option A): the +0.5% per-map short-term step (D-029 /
  D-042, `ShortTermAccuracy`, `MaxPolishGainPerStep`) is gone; a 91.91% PB showed 92.58% while new maps asked 97.73%.
  The impossible targets the user remembered came from the old residual rule, fixed by D-058, not from that step.
  The header's step line keeps the short-term steps. **Peer curves stop at their top** (user, option 1 of 3): above
  the highest stored level the target stays at the curve's last value instead of rising one for one (D-058's known
  limit for the very top players); below the curve it still moves with the level. Rejected: step + full target on the
  card; an extra max jump over the current score. (4) **"YOUR STYLE" follows the pool** (user, option A): BL / Any
  ranked = BL style mix; ScoreSaber = the same five styles' shares weighted by SS pp from SS scores
  (`StyleMixCalculator.ComputeScoreSaber`, no-modifier ratings); AccSaber = AP and milestone per category track.
  (5) History's BeatLeader style milestones read "BL Tech milestones" etc. (6) **Achievements: ranked-system dropdown**
  (BeatLeader / ScoreSaber / AccSaber) next to the style buttons, opening on Training's system (Any ranked → BL); it
  picks the styles / tracks for milestones, consistency and Almost there; records and platform ranks stay shared.
  (8) The step targets say what they are measured on (user: they read like one map's target), in a small grey line
  under the step line to save space (user): "Typical pass rating and average accuracy of your top 15 Midspeed plays"
  (clear target = pp-weighted median rating, accuracy target = pp-weighted average, PathState.TopK; "new maps
  around …" needs no note).
  (7) Fixed: the style buttons overlapped the category dropdown and the Achievements / History tabs (wrapper without a
  size).
- **D-064 — 2026-11-22 — Incremental model update without retraining (user request).** `training/update_model.py`
  refreshes data/model from the platforms' current lists in minutes: BeatLeader `/leaderboards?type=ranked` (verified
  2026-11-22: 100 per page, each with ratings incl. `modifiersRating` SS / FS / SF, NJS, NPS, type, duration,
  `rankedTime`; 3,972 ranked, 3,898 Standard), ScoreSaber ranked list (now with `RankedAt`), AccSaber difficulties,
  BeatSaver curated list. Existing maps: pool flags, SS stars, AccSaber category / complexity, curated flag / score
  refreshed; BL ratings, pp curves and peer data kept as built (consistent with the fits); maps ranked nowhere and no
  longer curated dropped. Maps that become ranked: BL ratings, acc→pp curves from the 5 closest curves
  (`build_model.knn_curves`), peer curves from their BL scores (scoregraph, cached) against the levels of the last full
  build (`peer_targets.map_curve`; the full build now saves every population player's level per cell and the band
  edges locally: data/explore/12_peer_scores/levels.csv.gz, band_edges.json — never published, D-007). **Popularity
  without attempts data (user, option 1 of 3):** per style, exploration-04 training-set players at each milestone (latest
  snapshot) who set a score on the map after it was ranked (a score on a new map ≈ a new clear at their current
  milestone); SS-style keys copied from the nearest-rank BL milestone; AccSaber track popularity left empty (tie-break
  only). Rejected: zero until a full build; scaled cross-section. Unchanged until a full build: milestones, fitted
  levels, style rules, AccSaber / SS ladders, existing maps' BL ratings (reweights). First run: 74 maps added, 45 newly
  ranked (4 BL, 42 SS), all with peer targets and popularity, 46 more curated, 10 curated-only maps dropped (no longer
  curated); anchors 11/11, check-peers OK. New maps' popularity is low (median 15 vs 150 for older BL maps: few
  scores yet), so they come after popular maps in "clear harder" lists; counts grow with later updates.
- **D-065 — 2026-11-22 — Peer level from the player's last 12 months (user question on stale PBs; variant C).**
  Question: PBs a player never improved after climbing are tied to their current level in the D-058 fit — a bias?
  **Measured** (5.96M comparable PBs; data/explore/15_score_age, local): residual (acc − ease − level) falls with the
  score's age before the player's latest score, e.g. Speed +0.34 (< 3 months) → −0.23 (24+ months), Extreme +0.55 →
  −0.33, Accuracy +0.12 → −0.08, AccSaber tracks ±0.05; > half of all PBs are > 1 year old. **Held-out test**
  (data/explore/16_recency_test, local): history = PBs before 2026-08-01, test = the 432,267 PBs set after, same set
  for every variant, prediction ease + level (additive): A today mean |err| 2.708 / bias +1.03 / 68% at or above /
  1.9% above the map's best; B ease and level on each player's last 12 months 2.595 / +0.77 / 64% / 2.4%; **C ease on
  all PBs, player level on their last 12 months 2.578 / +0.71 / 64% / 1.9%** (best on every style and track); D 24
  months 2.665 / +0.95 / 67% / 2.0%. So the bias is mostly the player's level (stale PBs understate improving
  players), not map ease; the remaining +0.7 is inherent (new PBs are moments players beat their level).
  **Decision (user, option C with fallback):** Core `PeerTargets` takes the player's level per cell from their
  comparable PBs in the 12 months before their latest score, falling back to all PBs when a cell has fewer than the
  minimum maps there; model, population fit and map curves unchanged; CLI check-peers compares all-PB levels (the
  fit's rule, `window: null`). Rejected: B (more targets above the map's best), D, no fallback, keep today's rule.

- **D-066 — 2026-11-22 — Skipped maps are replaced, and come back last instead of vanishing (refines D-029; user,
  option C).** Bug report: a player skipped every Accuracy map and Next up went empty. Cause: each objective kept its
  10 best maps and skipped ones were dropped from that list afterwards, so every skip shrank it for good instead of
  bringing in "a new one" (D-029). **Decision:** the skipped set reaches objective building (`ProgressionEngine.Analyze`
  / `PathAnalyzer.Analyze` / `Starter`, optional `skipped`): each objective takes its 10 best non-skipped maps (same
  diversity rule) and fills up with the best skipped ones only when there aren't enough others; Next up orders fresh
  maps, then demoted ones (D-030), then skipped ones last. Next up never empties while an objective has any candidate.
  Skips stay permanent and global (no un-skip / reset; not needed now that the list can't run out). Rejected: A (refill
  only, can still empty), B (move to bottom only, skipped maps come back after ~20 skips).

- **D-067 — 2026-11-22 — "Reset skips" button (user request).** Training's bottom row gets "Reset skips" (between
  Start mode and Explore). It asks for confirmation on the Training confirmation screen, now shared with the start-mode
  change ("Bring back the N maps you skipped?"), then clears every skip (all styles and pools) and refreshes. With no
  skips it only says so on the status line. Calibration picks are untouched. **Scoped by D-074** (only the ranked system + style shown). Before this the only way was editing
  `UserData/SkillProgression/state.json` (`"Skipped": []`, game closed).
- **D-068 — 2026-11-22 — Starter maps fill upward when the easier side runs out (bug fix, refines D-040 / D-027).**
  Player report: fresh start, Midspeed, any ranked pool; one calibration map later Next up was empty. The first
  calibration map is the pool's easiest (pass 3.00, Midspeed's floor is LowPass 3.0); missed under its target, calibration
  ended at the bottom (estimate 3.00), and starter maps were only searched in [level − 2 spreads, level], where nothing
  but the played map exists. Now, when fewer than 10 unskipped maps are left on the easier side, the closest maps up to
  one difficulty spread above the start level fill the list (after the easier ones, nearest first). Lists that already
  have 10 easier maps are unchanged. Claude fix within D-027 ("always a next recommendation"); the one-spread cap is a
  Claude choice (keeps far harder maps out, as the existing starter test requires).
- **D-069 — 2026-11-22 — Calibration and starter targets = the typical player on the map, capped at the player's
  level (user, option "typical player, capped").** User: 97.58% on the first calibration map (Suzume Expert, pass 3.0)
  is extremely high for someone starting over. Cause: predicted acc (98.58%, BL's AI ≈ a strong player) + the first
  waypoint's residual (−1.0%, from rank-40k players' top plays, not first attempts). The map's peer curve (D-058) puts
  the typical player at ~92% there; 97.58% is the top few percent. Now calibration picks and starter maps target the
  peer curve at level 0 (the population median), or at the player's own peer level when it is lower — from the full
  history, fresh start or not (band cell first, then style, as `Target`). The old rule stays only for maps without a
  curve. Rejected: the player's old level (strict, a returning player who lost accuracy misses everywhere), old level
  minus a margin (new knob), a fixed discount on the old rule (not grounded per map). Picks saved before the change
  keep their stored target.
- **D-070 — 2026-11-28 — Upload year + bsr on the hover card, and a global upload date filter (user choices).**
  (a) **Data**: the model now holds `BeatSaverKey` and `UploadTime` (first BeatSaver upload, Unix s; 0 = unknown) per
  map, from BeatSaver `/maps/hash/{50 hashes}` (`training/fetch_song_info.py`, cached in data/explore/17_songs; falls
  back to BeatLeader's cached song `id` / `uploadTime`). Checked first: BL's `uploadTime` matched BeatSaver's `uploaded`
  within 2 days on 49/50 sampled maps (the 50th had none), key 50/50; BeatSaver returned all 14,361 model songs.
  "Uploaded" = the map's first upload, not its latest version. (b) **Hover card**: subtitle "mapper · difficulty · year
  · !bsr key" (user: year + bsr). (c) **Filter scope = recommendations only** (user, option A over "remove from
  progression"): maps first uploaded before the cutoff are never recommended (Next up, calibration, starters, Explore
  incl. Improve and Curated, Solo "To improve"), like the pool (D-041); plays on them still count for levels,
  milestones and achievements, so moving the cutoff never moves the level. Maps with no known date always pass.
  Already-saved calibration picks keep their map. (d) **UI**: one month slider (user: month precision, slider over
  year+month dropdowns): far left "Any upload date", then "Uploaded since Jun 2018" … the current month (cutoff = 1st of
  the month, UTC), shared by Training and Explore, saved as state.json `UploadedSinceUtc` (null = any). User asked for
  it next to the pool dropdown; that row is full (styles 100 + pool 28), so it sits on its own row right under it on
  both screens (Claude choice, pending the in-game check). Lists reload once the slider rests 0.4 s.
- **D-071 — 2026-11-28 — "Unplayed only" toggle in Training (user request; option C).** Next up then lists only maps
  never cleared. The accuracy (polish) objective keeps its gap, window (D-038 centre, same width) and target rule (peer
  target at the player's level, else predicted + the next waypoint's residual) but draws new maps instead of cleared
  ones, ordered like other new maps. User's point, confirmed in code: the accuracy dimension is the pp-weighted average
  residual of the top plays, so any clear that enters them above the average raises it, replay or not; replays were
  only the more efficient route (a replay always counts; first attempts land ~0.3% lower, D-055). Rejected: A (fall back
  to new maps at the player's level when only accuracy is behind: not aimed at the goal), B (empty Next up with a note).
  Progress, milestones and steps are unchanged; calibration / starters were already new maps. Training only (Explore
  has its own Improve / Never played modes), saved as state.json `UnplayedOnly`; a toggle beside the upload date slider
  (`MapCatalog.UnplayedOnly`, set on Training's catalog only).
  **Addendum 2026-11-29 (user; option A):** a clear under the target made the map vanish ("Try again or skip" with
  nothing to retry). Maps whose first attempt (clear or fail) is in the plugin play log, with no BeatLeader / ScoreSaber
  / Solo score more than 5 min before it (`TrainingPlanner.StartedInPlugin` → `MapCatalog.StartedInPlugin`), now stay
  in the new-map list they came from (accuracy objective, at-level / AccSaber track "New map" rows) — first, same
  window and target rule — until the target is reached; misses (D-030) and skips (D-029) apply as usual. Not on
  "Clear this map" rows: the clear was the goal. (First version kept them only in the accuracy objective's window;
  in-game 2026-11-29 an AccSaber Standard Acc at-level row still vanished, the window being around 7.7 vs 9.3.) Maps cleared before outside the plugin stay excluded. Explore plays count as
  plugin plays (the log doesn't record which screen started a play). Rejected: B (freeze the cleared set when the
  toggle is turned on: extra state, confusing on/off), C (keep only the last map until leaving the result screen).
- **D-072 — 2026-11-29 — No Fail left out of clears whose energy never reached 0 (user).** The play log keeps the
  game's modifiers (NF included), but plugin plays and Solo clears become scores without NF
  (`NoFail.PassModifiers`), as BeatLeader stores them. Before, NF made them earn no AccSaber AP (banned modifier) and
  not comparable with peers (D-058), and a plugin play could stay the map's best over its BeatLeader copy (float
  rounding), so this lasted after the sync too. Soft fails are not scores anyway (D-030 / D-049).
- **D-073 — 2026-12-03 — Explore lists 5 maps (user choice).** With 6 rows, the "range widened" line and a play result,
  the centered column was taller than the screen: the mode tabs went under the title and the result line under the
  floor. `ExploreView.MaxRows` = 5 is passed to `ExploreAsync`; `Explorer.DefaultCount` stays 6 for the Solo
  "To improve" tab (D-049), which has room. Rejected: merging the mode tabs with the upload date slider and the counts
  with the range line (kept 6 maps, more layout changes).
- **D-074 — 2026-12-20 — "Reset skips" only brings back the ranked system + style shown (user request; option
  "save system+style", over matching by the map's ratings and per-style skips).** Each new skip records where it was made
  (state.json `SkippedIn`: map → "Pool/Style" scopes, style = Training's shown focus path, so "ScoreSaber/SS Speed",
  "AccSaber/True Acc", "AnyRanked/Midspeed"); a skip still applies everywhere (D-066 unchanged). Reset skips clears the
  shown scope; a map also skipped in another scope just loses this one and stays skipped. Skips from before D-074 have no
  scope: any reset brings them back. Confirmation and status lines name the scope ("... you skipped in Midspeed (Any
  ranked)?"). No state version bump (new property, empty by default).
- **D-075 — 2026-12-20 — Leaderboard on the right screen and song previews (user request).** The style mix + platforms
  panel on the right is replaced (user: "replace the style/statistic UI") by the game's own
  `PlatformLeaderboardViewController`, as in Solo: BeatLeader and ScoreSaber attach to it through LeaderboardCore, so
  whichever is installed appears (vanilla leaderboard otherwise). It shows the **selected map**: clicking a row's map area
  (cover + title) in Training or Explore selects it, highlights the row and plays its song preview; when a list is built,
  the selection stays if the map is still listed, else the list's first map is selected without a preview. Preview:
  installed maps like Solo's level list (level preview + per-level loudness), others BeatSaver's preview mp3 (API
  `previewURL`, fallback `cfcdn.beatsaver.com/{hash}.mp3`). Leaving the plugin or opening Solo returns to the menu
  music. `PlatformsView` / `PlatformsViewController` removed; the data behind them (`ProgressionService.GetPlatformStatsAsync`,
  `Format.StyleMixLines` / `AccSaberTrackLines`, `TrainingSnapshot.ScoreSaberStyleMix`) is now unused and kept pending
  the user's call. Claude choices: click = select + preview (hover still opens the card); auto-select the first row
  without a preview (an empty leaderboard otherwise); maps not installed get a leaderboard key built from the hash.
- **D-076 — 2026-12-20 — Full combo accuracy after a map (player request).** The result line of a clear (Training,
  calibration, Explore) shows "94.21% (FC 95.80%)"; nothing extra on a full combo. FC accuracy = the good cuts' scores
  over their maximum, weighted by the full combo multiplier: misses, bad cuts, bombs and walls are left out, as if the
  missed notes had been cut like the rest (same definition as the FCPercentage mod, whose results text our flow doesn't
  show). Claude choices, to review: this definition, the placement, and none on fails / quits / soft fails. Stored in the
  play log (`FullComboAccuracy`, null in older records), display only: never a score, evidence or a reached target. Solo
  plays outside "To Solo" are not tracked.
- **D-077 — 2026-12-29 — Song length in the hover card (player request).** The map hover card's stats line ends with the
  song length from the model (`MapEntry.Duration`, every map has one), written "3m 42s" (the font renders ':' as a dot).
  User chose the hover card over the row title (rows are clipped to one line).
- **D-078 — 2026-12-29 — The game's results screen after plugin-started levels (player request: the level-cleared tune).**
  The tune is played by the game's `ResultsViewController` (only on a clear with a new local high score, with fireworks),
  which our flow skipped. User asked for the results screen "and everything that comes with it": after a clear or a fail
  (not a quit, as Solo) our flow coordinator presents the game's `ResultsViewController` like `SoloFreePlayFlowCoordinator`
  on 1.44.1: new high score = local `highScore < modifiedScore` before the stats update, cleared / failed menu lights
  (presets read from Solo's flow coordinator), no side screens / title / back arrow while it shows; Continue restores
  them (leaderboard refreshed), Restart starts the same map again with the same target and caller callback. The result
  line is set underneath and appears on Continue. Claude choices: results subscribed only while our flow is open (as
  Solo does, the view is shared); a Restart that can't start logs and continues.

## Domain knowledge from the user (authoritative)
- **AccSaber** is purely accuracy, on easier maps — roughly 0–5★ BL equivalent. "True/Standard/Tech acc" are
  complexity bands of acc maps; "tech acc" ≈ the hardest acc maps, NOT BL-style tech. Beyond that, maps become
  slow-midspeed.
- **AccSaber banned modifiers** (user, 2026-11-22): No Obstacles, No Bombs, Slower Song, Small Notes. Pro Mode and
  speed-up modifiers are allowed (D-061).
- **BL pass rating** correlates directly with map speed; a good indicator the player can play faster maps.
- **BL acc rating** derives from the AI predicted accuracy (≈ what a top player reaches) and includes a speed
  factor. It says little on its own. Style specialists can beat predicted acc by up to ~1 point.
- **BL tech rating** = wrist work: rotation and angle strain. Details: `../portaBLerebalancer2`
  (contains RatingAPI and Analyzer projects).

- **Extreme players** (user, 2026-11-10): play 13★ and above, often with speed modifiers that raise effective stars
  further; usually most top plays are under 95% acc. Three example players provided (anchor list, `data/anchors.json`).
- **Low-star acc players** (user): some players are only good at < 5★ maps; worth less pp, but some players don't
  want to become midspeed specialists — the plugin must respect that (don't force a move to midspeed).
  Three example players provided (anchor list, `data/anchors.json`).
- **Players below ~rank 20k are mostly mixed** (user, 2026-11-10) unless they were already focusing on something →
  low-level leanings are soft suggestions by nature; more low-level training data is low priority.
- **AccSaber pool = Accuracy destination only** (user, 2026-11-10; data: all BL∩AccSaber maps are pass ≤ 2.9).
- **Speed modifiers** (user): usable with any style; generally not recommended on low-star maps.

## Open (to discuss with the user)

| ID | Question | Current recommendation (not decided) |
|----|----------|--------------------------------------|
| Q-004 | MVP data scope | BeatLeader first; AccSaber/SS as reference panels |
| Q-005 | Auth: anonymous public reads vs signing in | Anonymous for MVP |
| Q-007 | Persistence: JSON files in UserData | JSON; no native SQLite available |
| Q-011 | Published model: aggregate-only — should it avoid per-player records entirely (e.g. no anonymised kNN reference population)? | Aggregate-only; revisit if kNN needs it |

Superseded: Q-003 → D-043; Q-012 → D-023; Q-006, Q-009 → D-014; Q-010 → D-007; Q-001 → D-003; Q-002 → D-002; Q-008 → D-006 (direct start, not playlists/level select).
