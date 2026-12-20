using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using SkillProgression.Core.Maps;
using SkillProgression.Core.Model;
using SkillProgression.Core.Progression;

namespace SkillProgression.Data.State
{
    public enum StartMode
    {
        /// <summary>Not chosen yet: the first-run question is shown (D-029).</summary>
        Unset,
        /// <summary>Use BeatLeader personal bests as evidence (D-005 snapshot).</summary>
        ImportBeatLeader,
        /// <summary>Ignore everything before <see cref="UserState.FreshStartUtc"/> (D-005/D-010).</summary>
        Fresh,
    }

    /// <summary>Fresh-start calibration of one path (D-040): the maps picked so far, or skipped.</summary>
    public sealed class CalibrationState
    {
        public List<CalibrationPickState> Picks { get; set; } = new List<CalibrationPickState>();
        public bool Skipped { get; set; }
    }

    public sealed class CalibrationPickState
    {
        /// <summary>"HASH/Characteristic/Difficulty".</summary>
        public string Map { get; set; } = "";
        public double Axis { get; set; }
        public double TargetAccuracy { get; set; }
        public DateTime PickedUtc { get; set; }
    }

    /// <summary>
    /// Explore settings the Solo menu's tab is rebuilt from after every play (D-049): Improve a score ("To improve") or
    /// Never played, whichever Explore showed when "Open in Solo" was pressed.
    /// </summary>
    public sealed class ToImproveSettings
    {
        public ExploreMode Mode { get; set; } = ExploreMode.Improve;
        public string Path { get; set; } = "";
        public MapPool Pool { get; set; } = MapPool.AnyRanked;
        /// <summary>Explore slider position (difficulty offset).</summary>
        public int Offset { get; set; }
    }

    /// <summary>The player's choices, persisted between sessions. Versioned for migrations.</summary>
    public sealed class UserState
    {
        public int Version { get; set; } = CurrentVersion;
        public const int CurrentVersion = 3;
        public string PlayerId { get; set; } = "";
        public StartMode StartMode { get; set; } = StartMode.Unset;
        public DateTime? FreshStartUtc { get; set; }
        /// <summary>Paths the player follows (D-008), and the one they focus on now (D-029: switchable any time).</summary>
        public List<string> Paths { get; set; } = new List<string>();
        public string FocusPath { get; set; } = "";
        /// <summary>
        /// AccSaber track focused while the pool is AccSaber (D-061), kept apart from <see cref="FocusPath"/> so switching
        /// pools back restores the style; empty = the track with the most AP.
        /// </summary>
        public string AccSaberFocus { get; set; } = "";
        /// <summary>Pool recommendations come from (D-041); "Any ranked" by default (user, 2026-11-10).</summary>
        public MapPool MapPool { get; set; } = MapPool.AnyRanked;
        /// <summary>Upload date filter (D-070): maps first uploaded before this (1st of a month, UTC) aren't recommended; null = any date.</summary>
        public DateTime? UploadedSinceUtc { get; set; }
        /// <summary>Training's "Unplayed only" (D-071): Next up lists maps never cleared.</summary>
        public bool UnplayedOnly { get; set; }
        /// <summary>Skipped recommendations as "HASH/Characteristic/Difficulty" (D-029).</summary>
        public List<string> Skipped { get; set; } = new List<string>();
        /// <summary>
        /// Where each skip was made (D-074): map ("HASH/Characteristic/Difficulty") → scopes "Pool/Style" (see
        /// <see cref="SkipScope"/>). Skips made before D-074 have no entry. A skip still applies everywhere; the scope only
        /// decides which "Reset skips" brings it back.
        /// </summary>
        public Dictionary<string, List<string>> SkippedIn { get; set; } = new Dictionary<string, List<string>>();
        /// <summary>Fresh-start calibration per path (D-040); cleared when the start mode changes.</summary>
        public Dictionary<string, CalibrationState> Calibrations { get; set; } = new Dictionary<string, CalibrationState>();
        /// <summary>Solo "To improve" tab source (D-049); null until set from Explore.</summary>
        public ToImproveSettings? ToImprove { get; set; }

        public CalibrationState Calibration(string path)
        {
            if (!Calibrations.TryGetValue(path, out var c)) Calibrations[path] = c = new CalibrationState();
            return c;
        }

        public List<CalibrationPick> CalibrationPicks(string path) =>
            Calibrations.TryGetValue(path, out var c)
                ? c.Picks.Select(p => (p, key: Parse(p.Map))).Where(x => x.key.HasValue)
                    .Select(x => new CalibrationPick { Map = x.key!.Value, Axis = x.p.Axis, TargetAccuracy = x.p.TargetAccuracy, PickedUtc = x.p.PickedUtc })
                    .ToList()
                : new List<CalibrationPick>();

        public void AddCalibrationPick(string path, CalibrationPick pick) => Calibration(path).Picks.Add(new CalibrationPickState
        {
            Map = pick.Map.ToString(), Axis = pick.Axis, TargetAccuracy = pick.TargetAccuracy, PickedUtc = pick.PickedUtc,
        });

        public ISet<MapKey> SkippedKeys() => new HashSet<MapKey>(Skipped.Select(Parse).Where(k => k.HasValue).Select(k => k!.Value));

        /// <summary>The ranked system + style a skip belongs to (D-074), e.g. "BeatLeader/Midspeed", "ScoreSaber/SS Speed".</summary>
        public static string SkipScope(MapPool pool, string style) => $"{pool}/{style}";

        public void Skip(MapKey map, string? scope = null)
        {
            var s = map.ToString();
            if (!Skipped.Contains(s)) Skipped.Add(s);
            if (scope == null) return;
            if (!SkippedIn.TryGetValue(s, out var scopes)) SkippedIn[s] = scopes = new List<string>();
            if (!scopes.Contains(scope)) scopes.Add(scope);
        }

        /// <summary>Skips "Reset skips" would bring back in this scope: those made there, and untagged ones from before D-074.</summary>
        public int SkippedCount(string scope) => Skipped.Count(s => InScope(s, scope));

        /// <summary>
        /// Brings back the skips made in this scope (D-074) and the untagged older ones. A map also skipped in another
        /// scope only loses this scope and stays skipped.
        /// </summary>
        public void ResetSkips(string scope)
        {
            foreach (var s in Skipped.Where(s => InScope(s, scope)).ToList())
            {
                if (SkippedIn.TryGetValue(s, out var scopes))
                {
                    scopes.Remove(scope);
                    if (scopes.Count > 0) continue;
                    SkippedIn.Remove(s);
                }
                Skipped.Remove(s);
            }
        }

        private bool InScope(string skipped, string scope) => !SkippedIn.TryGetValue(skipped, out var scopes) || scopes.Contains(scope);

        private static MapKey? Parse(string s)
        {
            var parts = s.Split('/');
            return parts.Length == 3 && parts[0].Length > 0 && parts[2].Length > 0 ? new MapKey(parts[0], parts[1], parts[2]) : (MapKey?)null;
        }
    }

    /// <summary>JSON file store with atomic replace, so a crash mid-save never corrupts the player's choices.</summary>
    public sealed class UserStateStore
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Converters = { new StringEnumConverter() },
            Formatting = Formatting.Indented,
            DateTimeZoneHandling = DateTimeZoneHandling.Utc,
        };

        public string FilePath { get; }

        public UserStateStore(string filePath) => FilePath = filePath;

        public UserState Load()
        {
            if (!File.Exists(FilePath)) return new UserState();
            try
            {
                var state = JsonConvert.DeserializeObject<UserState>(File.ReadAllText(FilePath, Encoding.UTF8), Settings) ?? new UserState();
                if (state.Version < 2)
                {
                    // v2: the pool default became "Any ranked"; v1 files only ever held the old BeatLeader default.
                    state.MapPool = MapPool.AnyRanked;
                    state.Version = 2;
                }
                if (state.Version < 3)
                {
                    // v3: calibration starts at the bottom of the pool (D-050); picks from the old 85% start would keep it there.
                    foreach (var c in state.Calibrations.Values) c.Picks.Clear();
                    state.Version = 3;
                }
                return state;
            }
            catch (JsonException)
            {
                // Keep the unreadable file for inspection, start clean rather than crash the menu.
                File.Copy(FilePath, FilePath + ".corrupt", overwrite: true);
                return new UserState();
            }
        }

        public void Save(UserState state)
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonConvert.SerializeObject(state, Settings), new UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
            else File.Move(tmp, FilePath);
        }
    }
}
