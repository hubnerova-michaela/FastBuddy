namespace FastBuddy.Core.Models;

public sealed record FastStats(
    int TotalFasts,
    int CompletedFasts,
    int CurrentStreakDays,
    int LongestStreakDays,
    TimeSpan AverageDuration,
    TimeSpan LongestFast,
    TimeSpan TotalFastingTime)
{
    public static readonly FastStats Empty = new(0, 0, 0, 0, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero);

    public double SuccessRate => TotalFasts == 0 ? 0 : (double)CompletedFasts / TotalFasts;
}
