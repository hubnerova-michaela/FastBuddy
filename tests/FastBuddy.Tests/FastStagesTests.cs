using FastBuddy.Core.Models;

namespace FastBuddy.Tests;

public class FastStagesTests
{
    [Theory]
    [InlineData(0, "Trávení")]
    [InlineData(3.99, "Trávení")]
    [InlineData(4, "Pokles cukru")]
    [InlineData(12, "Spalování tuků")]
    [InlineData(16.5, "Spalování tuků")]
    [InlineData(23, "Ketóza")]
    [InlineData(30, "Autofagie")]
    [InlineData(100, "Dlouhý půst")]
    public void Current_stage_by_elapsed_hours(double hours, string expected) =>
        Assert.Equal(expected, FastStages.Current(TimeSpan.FromHours(hours)).Name);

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
}
