using FastBuddy.Core.Models;

namespace FastBuddy.Tests;

public class FastStagesTests
{
    [Theory]
    [InlineData(0, "Digestion")]
    [InlineData(3.99, "Digestion")]
    [InlineData(4, "SugarDrop")]
    [InlineData(12, "FatBurning")]
    [InlineData(16.5, "FatBurning")]
    [InlineData(23, "Ketosis")]
    [InlineData(30, "Autophagy")]
    [InlineData(100, "Extended")]
    public void Current_stage_by_elapsed_hours(double hours, string expectedKey) =>
        Assert.Equal(expectedKey, FastStages.Current(TimeSpan.FromHours(hours)).Key);

    [Fact]
    public void Stages_are_contiguous_and_ordered()
    {
        var all = FastStages.All;
        Assert.Equal(0, all[0].StartHours);
        for (var i = 0; i < all.Count; i++)
        {
            Assert.Equal(i, all[i].Index);
            if (i + 1 < all.Count) Assert.Equal(all[i].EndHours, all[i + 1].StartHours);
        }
        Assert.Null(all[^1].EndHours);
    }

    [Fact]
    public void Until_next_and_progress()
    {
        var elapsed = TimeSpan.FromHours(14);
        Assert.Equal(TimeSpan.FromHours(4), FastStages.UntilNext(elapsed));
        Assert.Equal(1.0 / 3, FastStages.Current(elapsed).ProgressAt(elapsed), 6);
        Assert.Null(FastStages.UntilNext(TimeSpan.FromHours(80)));
        Assert.Equal("72+ h", FastStages.All[^1].RangeText);
        Assert.Equal("12–18 h", FastStages.All[3].RangeText);
    }

    [Theory]
    [InlineData("cs-CZ", "Trávení")]
    [InlineData("en-US", "Digestion")]
    [InlineData("de-DE", "Digestion")] // nepodporovaný jazyk → angličtina
    public void Stage_texts_follow_ui_language(string culture, string expectedName)
    {
        using var _ = new CultureScope(culture);
        var stage = FastStages.All[0];
        Assert.Equal(expectedName, stage.Name);
        Assert.False(string.IsNullOrWhiteSpace(stage.Description));
        Assert.False(string.IsNullOrWhiteSpace(stage.Tip));
    }

    [Fact]
    public void Every_stage_has_all_texts_in_both_languages()
    {
        foreach (var culture in new[] { "cs-CZ", "en-US" })
        {
            using var _ = new CultureScope(culture);
            foreach (var s in FastStages.All)
            {
                Assert.False(string.IsNullOrWhiteSpace(s.Name));
                Assert.False(string.IsNullOrWhiteSpace(s.Description));
                Assert.False(string.IsNullOrWhiteSpace(s.Tip));
            }
            Assert.False(string.IsNullOrWhiteSpace(FastStages.SafetyNote));
        }
    }
}
