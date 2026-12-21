namespace SkillProgression.Core.Scoring
{
    /// <summary>
    /// Accuracy a play would have had as a full combo (D-076): the good cuts' scores over their maximum, each weighted by
    /// the multiplier it has in a full combo. Misses, bad cuts, bombs and walls are left out, as if the missed notes had been
    /// cut like the rest (same definition as the FCPercentage mod). Equals the real accuracy on a full combo.
    /// </summary>
    public sealed class FullComboAccuracy
    {
        private long _score;
        private long _max;

        /// <param name="maxMultiplier">Score multiplier at this note when no combo was ever lost (1, 2, 4 or 8).</param>
        public void AddGoodCut(int cutScore, int maxCutScore, int maxMultiplier)
        {
            _score += (long)cutScore * maxMultiplier;
            _max += (long)maxCutScore * maxMultiplier;
        }

        /// <summary>In [0, 1]; null without any good cut.</summary>
        public double? Value => _max > 0 ? (double)_score / _max : (double?)null;
    }
}
