using FastBuddy.Core.Friends;

namespace FastBuddy.Tests;

public class FriendsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 13, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("ab3k7x", "AB3K7X")]
    [InlineData(" AB3 K7X ", "AB3K7X")]
    [InlineData("ab3-k7x", "AB3K7X")]
    [InlineData(null, "")]
    [InlineData("qýíkař", "Q79KA5")]   // číslice z české klávesnice bez Shiftu
    [InlineData("ĚŠČŘŽÝÁÍÉ", "234567890")]
    public void Normalize_cleans_input(string? input, string expected) =>
        Assert.Equal(expected, InviteCode.Normalize(input));

    [Theory]
    [InlineData("AB3K7X", true)]
    [InlineData("ab3 k7x", true)]
    [InlineData("AB3K7", false)]    // krátký
    [InlineData("AB3K7XY", false)]  // dlouhý
    [InlineData("AB0K7X", false)]   // 0 v abecedě není
    [InlineData("ABIK7X", false)]   // I v abecedě není
    public void IsValid_checks_length_and_alphabet(string input, bool expected) =>
        Assert.Equal(expected, InviteCode.IsValid(input));

    [Fact]
    public void Status_while_fasting_reports_elapsed_and_progress()
    {
        var s = new FriendStatus(true, Now.AddHours(-8), 16 * 60, 3, Now);
        Assert.Equal(TimeSpan.FromHours(8), s.Elapsed(Now));
        Assert.Equal(0.5, s.Progress(Now), 3);
        Assert.False(s.GoalReached(Now));
    }

    [Fact]
    public void Status_past_goal_is_capped_and_reached()
    {
        var s = new FriendStatus(true, Now.AddHours(-20), 16 * 60, 3, Now);
        Assert.Equal(1, s.Progress(Now));
        Assert.True(s.GoalReached(Now));
    }

    [Fact]
    public void Status_not_fasting_has_no_elapsed()
    {
        var s = new FriendStatus(false, null, null, 0, Now);
        Assert.Null(s.Elapsed(Now));
        Assert.Equal(0, s.Progress(Now));
        Assert.False(s.GoalReached(Now));
    }

    [Fact]
    public void Start_in_future_clock_skew_counts_as_zero()
    {
        var s = new FriendStatus(true, Now.AddMinutes(5), 16 * 60, 0, Now);
        Assert.Equal(TimeSpan.Zero, s.Elapsed(Now));
    }
}
