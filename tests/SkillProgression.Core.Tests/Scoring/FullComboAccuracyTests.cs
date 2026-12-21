using SkillProgression.Core.Scoring;

namespace SkillProgression.Core.Tests.Scoring;

public class FullComboAccuracyTests
{
    [Fact]
    public void No_good_cut_has_no_value() => Assert.Null(new FullComboAccuracy().Value);

    [Fact]
    public void Full_combo_equals_the_real_accuracy()
    {
        var fc = new FullComboAccuracy();
        fc.AddGoodCut(100, 115, 1);
        fc.AddGoodCut(110, 115, 2);
        fc.AddGoodCut(20, 20, 2); // chain link
        Assert.Equal((100 + 220 + 40) / (115 + 230 + 40.0), fc.Value!.Value, 10);
    }

    [Fact]
    public void A_miss_changes_neither_the_other_notes_nor_their_weight()
    {
        // Notes at x8 with one miss between them: the real score drops, the full combo accuracy stays the cuts' average.
        var fc = new FullComboAccuracy();
        fc.AddGoodCut(115, 115, 8);
        fc.AddGoodCut(92, 115, 8);
        Assert.Equal(0.9, fc.Value!.Value, 10);
    }
}
