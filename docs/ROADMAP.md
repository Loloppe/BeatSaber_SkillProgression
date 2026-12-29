# Roadmap

| Phase | Status |
|-------|--------|
| 1 — Research & discovery | **Done 2026-11-10** (findings in TECH_FINDINGS.md, API_INTEGRATIONS.md) |
| 2 — Product definition | **Core concept decided** (D-003..D-012); milestones/screens/platform panel deferred until model evidence |
| 3 — Architecture | **In progress** — repo layout done (D-014); next: Core domain model + model.json contract |
| 4 — Technical foundation (project, Reactive PoC, navigation) | **Done** (shell, D-016, D-024) |
| 5 — Data integration (BL → AccSaber → SS) | **Done for MVP**: BL scores (cache + incremental), BL/SS/AccSaber platform stats; SS/AccSaber pools later (D-023) |
| 6 — Progression engine + milestones + history | **Engine done** (Core, 83 tests, anchors 11/11); achievements + history **done** (D-033..D-035, in-game review rounds 2026-11-10) |
| 7 — UX screens | **MVP screens done**: Training, Platforms, Explore (2 in-game review rounds) |
| 8 — Testing & refinement | Not started |

## Session log
- 2026-11-10: Phase 1 investigation. Existing repo = untouched legacy BSMT template (gameVersion 1.18.3).
  User decided target = 1.40.8. Open questions recorded in DECISIONS.md. Next: discuss Q-001.

- 2026-11-10 (cont.): User decisions D-002..D-006 (Reactive v2, hybrid model, population-driven archetypes,
  snapshot/fresh start, self-contained mode). Second research round: Reactive v2 vs BL v1 conflict, population
  data (portaBLe DB + attempts), Analyzer map features, direct level start on 1.40.8. Draft in PROGRESSION_DESIGN.md.
  Next: Q-010 (population data source), then Q-003 (Reactive v2 distribution).
- 2026-11-10 (cont.): D-007..D-012 decided (data sources, path selection, layered waypoints, fresh start,
  local play log, parallel model-led build order). Background: assessing BL `reactive2` port to 1.40.8.
  Remaining Phase 2 topics deferred until model track gives evidence: milestone catalogue, screen structure,
  platform panel contents. Next: pipeline language/tooling (Q-012).
- 2026-11-10 (cont.): D-013 (Python training / C# Core), D-014 (repo layout). git initialised, legacy template
  deleted, solution scaffolded (Core, Data, Tools, 2 test projects; builds). BL reactive2→1.40.8 patch saved in
  `tools/dev-env/`. Next steps: (1) Core domain model + model.json contract; (2) `extract` command over portaBLe
  Database.db; (3) set up separate 1.40.8 dev instance with BL-reactive2 + Reactive v2 (needs user go-ahead).

## Proposed MVP (OUTDATED — written before D-004/D-006; to be redefined in Phase 2)
1. BeatLeader-only data: auto-detect player id, PB score sync (full + incremental), BL ranked pool.
2. Three skill tracks (Pass, Acc, Tech) with tiered ladders from BL ratings; current tier + progress.
3. "Next objectives": 3–5 stretch/improvement recommendations per track, exported as a playlist.
4. A handful of milestone types; local snapshot history.
5. One Reactive screen (dashboard) + a recommendations list, reached via a main-menu button.
- 2026-11-10 (cont.): D-015 (population DB = Prod Autoreweighted), D-016 (dev env in existing 1.40.8 instance,
  installed + backed up). User FPFC smoke test OK (BeatLeader UI on Reactive v2); score submission untested.
  Attempts export measured: 2022-03 → 2026-10-07, readable from Python directly.
- 2026-11-10 (cont.): Model track explorations 01–05 (training/explore/, findings in PROGRESSION_DESIGN.md).
  Decisions D-017..D-023: two-stage features, expert-defined destinations (Accuracy, Midspeed, High Tech, Speed,
  Extreme, Unspecialised) on pass/tech ratings, 11 user anchor players all correct, waypoints ordered by path pp with
  push/polish components, map-pool focus after MVP.

## Status of the two tracks (D-012)
- **Track 1 (model):** destinations ✔ (rules v6), divergence ✔, waypoints v1 ✔, leaning ✔ (06), objectives +
  back-test ✔ (07). **Stage 2 (D-017) done 2026-11-10:** Core port (profile, rules, leaning, paths, waypoints,
  push/polish objectives, recommender, engine) with 44 tests; Data (BeatLeader client, model loader) with 9 tests;
  `training/build_model.py` → `data/model/model.json.gz` (3,894 maps, 1.8 MB gz); Tools `player` / `check-anchors`.
  **check-anchors: 11/11 user anchors correct end-to-end from the live BL API.** Fixed on the way: pp curves now
  include pp-neutral modifiers (BE/PM/GN/DA) and a finer accuracy grid above 94%.
  Next: user review of `player` reports; progress-to-next by profile similarity (D-009) instead of path-pp share;
  waypoint D not always monotonic (e.g. High Tech wp 8→9) — smooth waypoints; more low-level training history.
- **Track 2 (plugin shell):** dev instance ready (D-016). **Shell built 2026-11-10** (`src/SkillProgression.Plugin`):
  BSML menu button → self-contained FlowCoordinator (no side screens, back button hidden, own Exit), Reactive v2 view
  (state bindings), direct start of a hard-coded test map ("Your Best Friend" E+), BL recording hook via reflection,
  local stats update like SoloFreePlay, PlayRecord appended to `UserData/SkillProgression/playlog.jsonl`.
  Builds and deploys to the dev instance. **User test 2026-11-10 (FPFC): menu button, takeover, direct start,
  return after clear/quit/fail, Exit all OK; play log records correct.** BeatLeader upload confirmed in VR (2026-11-10).
  Follow-ups: gameplay setup panel added and confirmed working (D-024); back arrow replaces Exit; mark NF clears at 0 energy as soft fails in PlayRecord;
  pause count not recorded yet.
- 2026-11-10 (cont.): Review rounds 1–3 with the user (D-027 always a next step, D-028 style mix + rank-milestone
  waypoints), UX rules D-029/D-030. **First integrated plugin build:** Training screen (start-mode choice with
  confirmation, style mix, focus-style selector, waypoint/progress, short-term steps, Next up with Play/Get & Play and
  Skip, result line), Platforms panel (BL/SS/AccSaber live), BeatLeader score cache + incremental sync, local play log
  merged as evidence, BeatSaver download on demand. Model loaded from UserData/SkillProgression/model.json.gz (dev copy
  by the build). **Awaiting in-game test.** Model hosting for players still to decide.

## Status 2026-11-10 (end of MVP build)
Done: model pipeline (explorations 01–07, build_model.py), Core engine (style mix, destinations, leaning, milestones/
waypoints, push/polish objectives, short-term steps, Next up with skips and 3-miss rule, starter maps, Explore), Data
(BL client/cache, platform stats, state, play log), plugin (self-contained flow, gameplay setup panel, Training,
Platforms, Explore, direct start, BeatSaver download, BL recording hook).
Outstanding / known gaps:
- ~~Verify a BeatLeader upload from a plugin-started clear~~ — confirmed by the user in VR 2026-11-10.
- ~~Milestones & achievements and progression history~~ — done 2026-11-10 (D-033..D-035, reviewed in-game).
- ~~Progress-to-next by profile similarity (D-009)~~ — done 2026-11-10 (D-039).
- ~~Fresh-start calibration session (D-010)~~ — done 2026-11-10 (D-040), awaiting in-game test.
- **Release (D-043):** the user ships a GitHub release .zip (plugin + libs + bundled model) once Reactive v2 is public
  with a matching BeatLeader build — nothing to build for hosting. ~~No-fail soft-fail flag and pause count~~ — done (D-036).
- 2026-11-11: launch refuses maps with missing required mods (SongCore check); download waits for a running SongCore
  load; "Downloading" button reset on errors. Explore "Mods" filter (D-044) added then removed (D-045).
  Curated maps in Explore (D-045): pipeline, Core, unranked BL import, Explore pool entry — awaiting in-game test.
  One shipped DLL (D-046): Core/Data compiled into the plugin — verified in-game by the user 2026-11-11.
  Mapper names in map rows; Explore centred on Training's difficulty (D-047) — awaiting in-game test.
  Version 1.0.0: a Release build now writes the complete zip (bin/Release/net48/zip: Plugins/ dll+pdb + UserData
  model, via the CopyModelToArtifact target before BSMT's zip step); not published — still gated on public Reactive v2 + matching BeatLeader build (D-043).
  Clipped long titles; resync on plugin open; Solo tab for Explore lists (Improve / Never played) with Solo plays as
  scores, after-play downloads and recommended-difficulty preselect (D-049) — verified in-game by the user 2026-11-11.
  Calibration starts at the bottom of the style pool with growing steps, up to 7 maps (D-050); calibration-specific
  result line instead of "Try again or skip" — calibration verified in-game by the user 2026-11-11. Follow-ups from
  that test: accuracy step shown as "95.5% (+0.6%)" instead of "- -0.9%" vs predicted; "new maps at your level"
  objective when only path pp is behind (D-051, a fresh start left Next up with one map) — awaiting in-game test.
- ~~SS/AccSaber map pools (D-023)~~ — done 2026-11-10 (D-041). Postponed: unranked maps in Explore (D-032, D-043: catalogue-wide BL fetch too long). ~~adaptive step sizes~~ done 2026-11-10 (D-042).
- 2026-11-14: Player feedback (high-ranked AccSaber player): (1) AccSaber maps showed 0% current score → D-054, unranked
  BeatLeader PBs synced and counted (verified in-game by the user 2026-11-14). (2) Targets
  0.3–0.4% too high on every AccSaber suggestion: confirmed by data — past the last Accuracy waypoint the target is
  predicted + 0.4% (open-ended step over the top-15 residual +0.2%), while their residual on AccSaber maps is +0.01%
  (551 maps), +0.09% on BL-ranked AccSaber maps, -0.12% on all their low-pass BL-ranked maps. Not fixed by D-054 (top-15
  unchanged) — D-055: new-map targets from the player's usual accuracy (that player: -0.4%). (3) Maps with resets (Analyzer parity errors) under-hit on BeatLeader: no effect found
  in their PBs (corr 0.08) nor population AccVsPredicted (~0.05% spread) on low-pass ranked maps; need the map names.
  Parity counts exist only for BL-ranked maps (population DB `ParityErrors`). (4) JD / reaction-time info: D-056, NJS
  in the model and after the star rating in map rows (verified in-game 2026-11-14).
- 2026-11-14 (cont.): "To Solo" on Next up and Explore rows (D-057): opens Solo on the map's difficulty so JDFixer & co.
  apply; plays of that map from Solo are plugin plays; Solo's back arrow returns to the plugin. **Verified in-game by the user
  2026-11-14** (with the BeatLeader r2mc Heck 1.40 replay fix; test zip in data/release updated).
- 2026-11-14 (cont.): Target / now accuracy shown with 2 decimals (Format.cs; also the delta next to targets).
  Same AccSaber player: polish targets still near world-best → D-058 peer-based targets (per-map accuracy by player
  level in the model), method approved after prototypes on 24 players; scope B (all targets the player sees), pools C
  (all ranked), level per style × 3 difficulty bands (tested on 97 players), Python fit, neutral modifiers count (OD,
  PM, DA, GN, BE) and no rule mixing in lists. Built + model rebuilt; anchors 11/11, check-peers OK, 124 + 25 tests.
  **Awaiting in-game test** (plugin + model copied to the 1.40.8 instance).
- 2026-11-15: Player request: NPS in map rows → D-059, NPS between the star rating and NJS ("9.47★  8.2 NPS  18 NJS"),
  from BeatLeader's nps (pool / curated caches) and NoteCount / NoteSpan for BL-ranked maps. User asked about SPS
  instead: not available from any source → **backlog: SPS per map** via the Analyzer's swing detection run offline over
  every model map's .dat (BeatSaver zips; decide then whether SPS replaces NPS or sits next to it, and how resets count).
  Model rebuilt (33,448 maps, NPS on all but 4 curated-only ones; 9.5 MB gz); anchors 11/11, check-peers OK, 124 + 25
  tests. **Awaiting in-game test** (plugin + model copied to the 1.40.8 instance; test zip in data/release updated,
  previous one kept as .2026-11-14.zip).
- 2026-11-22: Map rows redesigned (D-060): cover + song / mapper + "Reach this acc | 98.70% (500pp) → 99.20% (530pp)",
  details (difficulty, all ratings, NPS, NJS, base JD, BPM, every platform's value) on a hover card; pp from live
  BeatLeader `/pp/curve`, ScoreSaber and AccSaber curves (formulas verified on live scores). Training Next up and
  Explore. Builds; 143 + 30 tests; live smoke test of the client OK; plugin copied to the 1.40.8 instance.
  **Awaiting in-game test** (hover in VR / FPFC, card placement and width, "→" glyph in the game font, cover loading).
  Test zip in data/release updated (plugin from commit 3975b41, Release build; model unchanged), previous one kept as
  .2026-11-15.zip.
- 2026-11-22 (cont.): AccSaber pool → three category tracks True Acc / Standard Acc / Tech Acc (D-061, revises D-048's
  style lock). User choices: separate tracks (own level, steps, calibration, peer targets, focus, achievements);
  AccSaber-native definition (complexity axis, AP with AccSaber's weights — weight curve verified exact on 2 players —
  waypoints at AccSaber category rank milestones, cross-sectional); scope Training + Explore + Achievements. New
  `training/fetch_accsaber.py` (categories, curves, AP at rank milestones, BL scores on the 47 BL-ranked AccSaber maps)
  and `training/accsaber_tracks.py`; peer cells per track; model rebuilt (8 paths: 6 / 9 / 10 track waypoints; 9.7 MB
  gz; previous model kept as data/model/model.2026-11-15.json.gz). Core AP of the True Acc #1 = 10,816.9 = live.
  Anchors 11/11, check-peers OK, 150 + 30 tests; plugin + model copied to the 1.40.8 instance.
  **Awaiting in-game test** (track buttons swap with the pool in Training / Explore / Achievements, header "AccSaber
  True Acc rank …", Next up / Explore on complexity, no burst of track achievements on first load). Release zip not
  rebuilt. Then (user): AccSaber bans NO / NB / SS / Small Notes, everything else counts (PM, speed modifiers — matches
  live scores); track AP follows that rule, model rebuilt (True Acc gains a 7th milestone), anchors 11/11, check-peers
  OK, 158 + 30 tests, plugin + model copied again. No Fail stays excluded (user). Tracks made accuracy-only (user):
  no "clear harder maps" objective, new maps only around the player's complexity, bar on AP + accuracy, rows "Reach
  this acc"; 159 + 30 tests, anchors 11/11, plugin copied. Then (user, option 2): track new maps
  ranked by the AP they'd add at their target, popularity only for ties (Next up, Explore Never played); 163 + 30
  tests, anchors 11/11, plugin copied. Earlier question: how ScoreSaber
  works (pool filter on BL progression, BL scores only, SS pp on rows) — possible SS-native tracks to discuss.
- 2026-11-22 (cont.): ScoreSaber pool → the five styles measured on ScoreSaber (D-062; user: five styles, SS scores +
  plugin plays, defaults a–f). SS API facts verified (player scores, 0.965 weights exact, pp from base accuracy, NF
  halves). New fetch_scoresaber.py / scoresaber_styles.py, ScoreSaber score sync in Data, SS paths in Core + plugin.
  Model rebuilt (13 paths, 9.9 MB gz); Core SS pp matches live; anchors 11/11, check-peers OK, 168 + 35 tests; plugin
  + model copied. Accuracy / Midspeed SS milestones were too generous → gated on accuracy (user), placements now sensible; 169 + 35
  tests, anchors 11/11, plugin copied again.
  **Awaiting in-game test** (SS sync on first load, SS header "ScoreSaber rank …", styles switch with the pool).
- 2026-11-22 (cont.): User review round → D-063: Skip calibration removed; start-mode texts name all platforms;
  improve rows aim at the full peer target (per-map +0.5% step removed) and peer curves stop at their top; "YOUR STYLE"
  follows the pool (BL mix / SS-pp mix / AccSaber AP per track); History "BL … milestones"; Achievements ranked-system
  dropdown; Achievements overlap fixed; small grey note under the step line ("Typical pass
  rating and average accuracy of your top 15 Midspeed plays"). 169 + 35 tests, anchors 11/11, check-peers OK, plugin copied.
  **Awaiting in-game test** (Achievements row layout with the dropdown, YOUR STYLE per pool, improve targets).
  Test zip in data/release updated (Release build of the current working tree: AccSaber tracks, ScoreSaber styles,
  D-063 review round; model of 2026-11-22 with 13 paths), previous one kept as .2026-11-22.zip.
- 2026-11-22 (cont.): Incremental model update (D-064): `training/update_model.py` adds newly ranked BL / SS / AccSaber
  and curated maps without retraining (ratings, KNN pp curves, peer curves from saved levels, popularity from
  training-set players' scores since ranking — user choice, no attempts data needed). Full build re-run to save the
  levels; first update: +74 maps (45 newly ranked), 10 dropped; anchors 11/11, check-peers OK; model copied to the
  game (release zip not updated).
- 2026-11-22 (cont.): Stale-PB bias in peer targets measured and tested (D-065): player level now from the last 12
  months of their PBs (fallback all), best of 4 variants on 432k held-out PBs (−5% error, a third less bias, no more
  impossible targets). 170 + 35 tests, anchors 11/11, check-peers OK, plugin copied (release zip not updated).
- 2026-11-22 (cont.): Bug fix (D-066): skipping every Next up map emptied the list (player report, Accuracy). Skipped
  maps now give their place to the next best ones and only come back, last, when nothing else is left. 172 + 35 tests,
  anchors 11/11. Plus a "Reset skips" button with confirmation (D-067). Plugin copied.
  **Awaiting in-game test** (skip several maps in a row: new ones appear; skip everything: skipped maps return at the
  end; Reset skips: confirmation, then skipped maps back in place; bottom row of 4 buttons fits).
  Test zip in data/release updated (Release build of the current working tree: D-064–D-067; model of 2026-11-22 11:53
  with the incremental update), previous one kept as .2026-11-22-1107.zip.
- 2026-11-22 (cont.): Bug fix (D-068): fresh start, Midspeed, any ranked pool, one calibration map missed under target
  → Next up empty (calibration ended at the pool's floor; starter maps only looked below it). Starter lists now fill
  with the closest maps up to one spread above when the easier side runs out. 173 + 35 tests, anchors 11/11, plugin
  copied (release zip not updated). **Awaiting in-game test** (same state: Next up shows maps around pass 3.0–4.3).
- 2026-11-22 (cont.): Calibration / starter targets too high (97.58% on an easy map; D-069): now the map's peer curve
  at the typical player's level, capped at the player's own. 174 + 35 tests, anchors 11/11, plugin copied.
  **Awaiting in-game test** (Next up targets around 92% on the easiest Midspeed maps; new calibration picks likewise).
  Test zip in data/release updated (Release build of the current working tree: D-068, D-069; model and bundled mods
  unchanged), previous one kept as .2026-11-22-2045.zip.
- 2026-11-28: Upload year + bsr on the map hover card and a global upload date filter (D-070): month slider under
  the style / pool row in Training and Explore, recommendations only. New `training/fetch_song_info.py` (all 14,361
  songs from BeatSaver); build_model / update_model write `BeatSaverKey` + `UploadTime`. 175 + 35 tests, plugin
  copied. Model updated the same day with update_model.py: every map (33,549) has a key and upload time; also +51
  maps (1 newly ranked), 14 dropped; anchors 11/11, check-peers OK; previous model kept as
  model.2026-11-28-2219.json.gz (release zip not updated). **Awaiting in-game test** (slider row fits on both screens without pushing the
  lists; dragging reloads once; filter persists after restart; hover shows "· 2021 · !bsr 12ac5").
- 2026-11-28 (cont.): "Unplayed only" toggle in Training (D-071): beside the upload date slider; Next up's accuracy
  rows become new maps in the same window with the same targets. 176 + 35 tests, anchors 11/11, plugin copied.
  **Awaiting in-game test** (toggle on: no "best" rows in Next up, accuracy rows say "Accuracy objective" with
  0.00% → target; toggle off restores replays; setting persists; slider + label + toggle fit on one row).
- 2026-11-28 (cont.): In-game review fixes: upload date slider was built 0 wide (Reactive builds in the base
  constructor; width now a constant, TECH_FINDINGS); Training's "No maps to recommend" line now clears when a filter /
  pool / style change brings maps back; rating back in the row title after the mapper (gold; user request), following the
  pool like the goal line: ScoreSaber stars, AccSaber "Complexity", else BeatLeader stars (live when loaded). Plugin
  copied. **Awaiting in-game test** (row title still fits on one line).
  Test zip in data/release updated (Release build of the current working tree: D-070, D-071 and these fixes; model of
  2026-11-28 22:19; bundled mods unchanged), previous one kept as .2026-11-22-2113.zip. Note: `DisableCopyToPlugins`
  doesn't stop BSMT copying a Release build into the game; `DisableCopyToGame=true` does.
- 2026-11-28 (cont.): Solo tab (D-049): a No Fail clear now counts (the map leaves "Never played" / "To improve")
  unless energy reached 0; GameplayTracker flags soft fails for every No Fail play. 176 + 35 tests, plugin copied.
  Test zip in data/release updated (plugin only; model and bundled mods unchanged), previous one kept as
  .2026-11-28-2249.zip. **Awaiting in-game test** (No Fail clear without reaching 0 energy leaves the tab; one that
  reaches 0 stays).
- 2026-11-28 (cont.): Bundled BeatLeader (user request): BFS/BSF also scale JD by the real NJS multiplier (x1.1 / x1.25)
  so reaction time stays the same (uncommitted in the BeatLeader worktree; tools/dev-env/README.md). Installed in the
  dev instance; test zip in data/release updated (BeatLeader.dll/.pdb + INSTALL.txt line only), previous one kept as
  .2026-11-28-2310.zip. **Awaiting in-game test** (BFS JD ~1.1x with and without JDFixer; NJS events; BFS replay with
  "load player JD" on and off).
- 2026-11-29: Unplayed only keeps a map first played through the plugin, first in its list with the same target, until
  the target is reached (D-071 addendum; reproduced on the dev instance's data with an AccSaber Standard Acc at-level
  row). No Fail left out of clears whose energy never reached 0, so they earn AccSaber AP and peer targets (D-072). The
  temporary pause diagnostics were removed: the one auto-paused start logged was the game's own HMD-unmounted pause
  (headset presence sensor during loading), not the plugin. Installed in the dev instance; in-game test OK (user).
  Test zip in data/release updated (Release build of the plugin only; model and bundled mods unchanged), previous one
  kept as .2026-11-28-2347.zip.
- 2026-12-03: Explore lists 5 maps instead of 6 (D-073): with the "range widened" line and a play result the column
  overflowed the screen (mode tabs under the title, result under the floor). Plugin copied. Test zip in data/release
  updated (Release build of the plugin only; model and bundled mods unchanged), previous one kept as
  .2026-12-03-1436.zip. **Awaiting in-game test** (Explore after a play with the "range widened" line shown).
- 2026-12-03: Fix (player report): after a No Fail soft fail, restarting the level made the next clear show "Failed -
  maybe try an easier list" (and be logged as a soft fail). On 1.40.8 a restart only calls `levelRestartedCallback`
  (TECH_FINDINGS), so the session kept the old soft fail; `GameplayTracker` now resets the per-attempt state
  (`PlaySession.NewAttempt`: soft fail, pauses) at each game scene of an active play (plugin starts and To Solo).
  Fix: the style panel on the right now follows the pool picked in Explore (`PlatformsViewController.ShowStyleMix(pool)`,
  Curated shows the BeatLeader mix); before, it only changed in Training. Plugin copied. In-game test OK (user).
  Test zip in data/release updated (Release build of the plugin only; model and bundled mods unchanged), previous one
  kept as .2026-12-03-1800.zip.
- 2026-12-20: Right screen = the selected map's leaderboard (D-075; BeatLeader / ScoreSaber via LeaderboardCore, like
  Solo), replacing the style mix + platforms panel; clicking a row in Training / Explore selects it (highlight) and plays
  its song preview (BeatSaver's preview when not installed). "Reset skips" now only brings back the skips of the ranked
  system + style shown (D-074; skips record their scope in state.json, older untagged skips come back with any reset).
  179 + 36 tests, anchors 11/11, plugin copied. **Awaiting in-game test** (leaderboard appears and follows clicks in
  Training and Explore, with BL and SS tabs; leaderboard of a map not downloaded; BeatLeader replay buttons from our flow
  (its navigator is built on Solo's flow coordinator); preview of installed and not-installed maps, stops on back / To
  Solo, plays again after a level; row highlight with hover; reset skips text names the scope and only resets it).
  Open: remove the now-unused platform stats / style mix data code?
- 2026-12-20: Full combo accuracy in the result line after a clear, "94.21% (FC 95.80%)" (D-076). **Awaiting in-game
  test** (clear with misses shows it, full combo doesn't, restart starts it afresh, line fits the screen).
  Test zips in data/release for 1.40.0-1.40.8 (main) and 1.46.0-1.47.0 (branch 1.46.0): Release builds with this
  feature plus the bundled BeatLeader / Reactive v2 (unchanged), previous ones kept with a date in the name.
- 2026-12-23: Branch `1.44.1` (from main): plugin builds for Beat Saber 1.44.1 (BSIPA 4.3.8, SiraUtil 3.3.1, BSML 1.14.1,
  SongCore 3.16.0). Changes vs 1.40.8: `StartStandardLevel` takes `ref key` + `GameplayAdditionalInformation` (no beatmap
  color scheme argument, as the game's own Solo start), account id from `OculusStudios.Platform.Core.IPlatform` (no
  `IPlatformUserModel`), To improve icon decoded with `ImageConversion.LoadImage` (BSML dropped `LoadSpriteRaw`).
  BeatmapKey / BeatmapCharacteristicSO / results / Affinity patch targets are unchanged from 1.40.8 (checked against the
  1.44.1 DLLs). Build: `-p:BeatSaberDir=<modpack>/.build/GameRefs-1.44.1` (1.44.1 Managed/Libs/Plugins + the 1.44.1
  Reactive v2 build + LeaderboardCore). BeatLeader 0.10.0+modpack.1, ModifiersCore and Reactive v2 ported to 1.44.1 on
  `1.44.1` branches of the BeatSaber-Latest-Modpack forks (uncommitted): BeatLeader = modpack minus the 1.46 port commit
  c391bd05 (back to the 1.42-era APIs, which 1.44.1 still has, and the Unity 6000.0 asset bundle); Reactive back to net48;
  ModifiersCore only the gameVersion. The modpack static checker finds no broken Harmony / Affinity / reflection target in
  the four plugins against 1.44.1. Test zip: data/release/SkillProgression-1.0.0-test-bs1.44.1.zip. Runs in-game (user).
  Fix (all versions): "Start fresh" (and changing the start mode) left the question on screen while syncing, because
  the sync status line is on the hidden Training screen; now shows the loading screen. The start-mode choice is logged.
  Confirmed in-game: Start fresh now shows "Syncing with BeatLeader".
  Fix (all versions): BeatLeader crashed (NullReferenceException in NetworkingUtils.BeatmapKeyToUrlParams) when the
  first map selected after opening the plugin wasn't installed: BeatLeader ignores keys of maps that aren't loaded, so
  the right-screen leaderboard now waits for an installed map (MapSelection.LeaderboardReady). **Awaiting in-game test.**
- 2026-12-29: Two player requests. Song length in the map hover card, "3m 42s" (D-077). The game's results screen after
  a clear or fail started from the plugin (D-078): level-cleared tune + fireworks on a new local high score, cleared /
  failed lights, Continue / Restart, as in Solo. Plugin references the game's `MenuLightPreset.dll` (check it exists on
  1.40.8 / 1.46 when porting to main and branch 1.46.0). Built against the 1.44.1 refs; 182 + 36 tests. Release build
  installed in the 1.44.1 BSManager instance (previous plugin backed up in data/release/backup-1.44.1-plugin-2026-12-29).
  In-game test on 1.44.1 OK (user, 2026-12-29), except a clear with a new high score (tune + fireworks), not tested
  yet. Ported to main (1.40.8) and 1.46.0; test zips for the three versions rebuilt (plugin only).
