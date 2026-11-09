using FastBuddy.Core.Models;

namespace FastBuddy.Core.Services;

/// <summary>
/// Výpočet statistik z historie.
/// Série = počet po sobě jdoucích kalendářních dnů (v lokálním čase), ve kterých
/// skončil alespoň jeden splněný půst. Dnešek sérii nepřeruší, dokud neskončí –
/// pokud dnes ještě splněný půst není, počítá se od včerejška.
/// </summary>
public static class StatsCalculator
{
    public static FastStats Calculate(IEnumerable<Fast> fasts, DateTimeOffset now, TimeZoneInfo zone)
    {
        var finished = fasts.Where(f => !f.IsDeleted && f.EndedAt is not null).ToList();
        if (finished.Count == 0)
            return FastStats.Empty;

        var durations = finished.Select(f => f.Elapsed(now)).ToList();
        var completed = finished.Where(f => f.IsCompleted).ToList();

        var days = completed
            .Select(f => LocalDate(f.EndedAt!.Value, zone))
            .Distinct()
            .OrderBy(d => d)
            .ToList();

        return new FastStats(
            TotalFasts: finished.Count,
            CompletedFasts: completed.Count,
            CurrentStreakDays: CurrentStreak(days, LocalDate(now, zone)),
            LongestStreakDays: LongestStreak(days),
            AverageDuration: TimeSpan.FromTicks((long)durations.Average(d => d.Ticks)),
            LongestFast: durations.Max(),
            TotalFastingTime: TimeSpan.FromTicks(durations.Sum(d => d.Ticks)));
    }

    private static DateOnly LocalDate(DateTimeOffset t, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(t, zone).DateTime);

    private static int CurrentStreak(List<DateOnly> sortedDays, DateOnly today)
    {
        var set = sortedDays.ToHashSet();
        var day = set.Contains(today) ? today : today.AddDays(-1);
        var streak = 0;
        while (set.Contains(day))
        {
            streak++;
            day = day.AddDays(-1);
        }
        return streak;
    }

    private static int LongestStreak(List<DateOnly> sortedDays)
    {
        int best = 0, run = 0;
        DateOnly? prev = null;
        foreach (var d in sortedDays)
        {
            run = prev is { } p && d.DayNumber - p.DayNumber == 1 ? run + 1 : 1;
            best = Math.Max(best, run);
            prev = d;
        }
        return best;
    }
}
