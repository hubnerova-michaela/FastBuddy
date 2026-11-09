using FastBuddy.Core.Models;
using FastBuddy.Core.Services;

namespace FastBuddy.Tests;

public class StatsCalculatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 9, 20, 0, 0, TimeSpan.Zero);

    private static Fast Make(int daysAgo, double hours, int target = 16 * 60, bool deleted = false)
    {
        var end = Now.Date.AddDays(-daysAgo).AddHours(12);
        return new Fast
        {
            Id = Guid.NewGuid(), OwnerId = "u", PlanType = FastPlanType.Custom, TargetMinutes = target,
            StartedAt = new DateTimeOffset(end.AddHours(-hours), TimeSpan.Zero),
            EndedAt = new DateTimeOffset(end, TimeSpan.Zero),
            IsDeleted = deleted,
        };
    }

    [Fact]
    public void Empty_history_gives_empty_stats() =>
        Assert.Equal(FastStats.Empty, StatsCalculator.Calculate([], Now, TimeZoneInfo.Utc));

    [Fact]
    public void Computes_streaks_average_and_success()
    {
        Fast[] fasts =
        [
            Make(0, 16), Make(1, 17), Make(2, 18),   // aktuální série 3 dny
            Make(4, 10),                             // nesplněný – přerušuje
            Make(6, 16), Make(7, 16), Make(8, 16), Make(9, 20), // nejdelší série 4
            Make(3, 30, deleted: true),              // smazaný se nepočítá
        ];

        var s = StatsCalculator.Calculate(fasts, Now, TimeZoneInfo.Utc);

        Assert.Equal(8, s.TotalFasts);
        Assert.Equal(7, s.CompletedFasts);
        Assert.Equal(3, s.CurrentStreakDays);
        Assert.Equal(4, s.LongestStreakDays);
        Assert.Equal(TimeSpan.FromHours(20), s.LongestFast);
        Assert.Equal(TimeSpan.FromHours((16 + 17 + 18 + 10 + 16 + 16 + 16 + 20) / 8.0), s.AverageDuration);
        Assert.Equal(7 / 8.0, s.SuccessRate);
    }

    [Fact]
    public void Streak_survives_until_today_ends()
    {
        // Včera a předevčírem splněno, dnes ještě nic → série 2, ne 0.
        var s = StatsCalculator.Calculate([Make(1, 16), Make(2, 16)], Now, TimeZoneInfo.Utc);
        Assert.Equal(2, s.CurrentStreakDays);
    }

    [Fact]
    public void Streak_broken_by_missed_day()
    {
        var s = StatsCalculator.Calculate([Make(2, 16), Make(3, 16)], Now, TimeZoneInfo.Utc);
        Assert.Equal(0, s.CurrentStreakDays);
        Assert.Equal(2, s.LongestStreakDays);
    }

    [Fact]
    public void Custom_plan_validation()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FastPlan.Custom(30));
        Assert.Equal("20 h", FastPlan.Custom(20 * 60).Name);
        Assert.Equal("12 h 30 min", FastPlan.Custom(12 * 60 + 30).Name);
    }
}
