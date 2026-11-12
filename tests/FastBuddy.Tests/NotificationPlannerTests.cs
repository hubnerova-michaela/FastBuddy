using FastBuddy.Core.Models;
using FastBuddy.Core.Notifications;

namespace FastBuddy.Tests;

public class NotificationPlannerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    private static Fast Running(double hoursAgo, FastPlan plan) => new()
    {
        Id = Guid.NewGuid(), OwnerId = "u", PlanType = plan.Type, TargetMinutes = plan.TargetMinutes,
        StartedAt = Now.AddHours(-hoursAgo),
    };

    [Fact]
    public void Goal_and_upcoming_stages_are_planned()
    {
        var fast = Running(5, FastPlan.SixteenEight);
        var plan = NotificationPlanner.Plan(fast, new NotificationPreferences(), Now, Utc);

        var goal = Assert.Single(plan, n => n.Kind == NotificationKind.GoalReached);
        Assert.Equal(fast.StartedAt.AddHours(16), goal.At);
        Assert.Equal(NotificationPlanner.GoalId, goal.Id);

        // Po 5 h jsou před námi fáze od 8 h dál; minulé (4 h) se neplánují.
        var stageHours = plan.Where(n => n.Kind == NotificationKind.StageStarted)
            .Select(n => (n.At - fast.StartedAt).TotalHours).ToList();
        Assert.Equal([8, 12, 18, 24, 48, 72], stageHours);
        Assert.All(plan, n => Assert.True(n.At > Now));
        Assert.Equal(plan.OrderBy(n => n.At), plan); // seřazené
    }

    [Fact]
    public void Stage_starting_with_goal_is_merged_into_goal()
    {
        // 18:6 – cíl v 18 h, kdy začíná i Ketóza → jen jedna notifikace o cíli.
        var plan = NotificationPlanner.Plan(Running(1, FastPlan.EighteenSix), new NotificationPreferences(), Now, Utc);
        Assert.DoesNotContain(plan, n => n.Id == NotificationPlanner.StageIdBase + 4);
        Assert.Contains(plan, n => n.Kind == NotificationKind.GoalReached);
    }

    [Fact]
    public void Stage_is_kept_when_goal_notification_is_off()
    {
        var prefs = new NotificationPreferences(GoalReached: false);
        var plan = NotificationPlanner.Plan(Running(1, FastPlan.EighteenSix), prefs, Now, Utc);
        Assert.DoesNotContain(plan, n => n.Kind == NotificationKind.GoalReached);
        Assert.Contains(plan, n => n.Id == NotificationPlanner.StageIdBase + 4);
    }

    [Fact]
    public void Nothing_for_passed_goal_or_disabled_preferences()
    {
        var plan = NotificationPlanner.Plan(Running(17, FastPlan.SixteenEight),
            new NotificationPreferences(StageChanges: false), Now, Utc);
        Assert.Empty(plan);
    }

    [Fact]
    public void Reminder_is_planned_daily_only_without_active_fast()
    {
        var prefs = new NotificationPreferences(StartReminder: true, ReminderTime: new TimeSpan(18, 30, 0));

        var plan = NotificationPlanner.Plan(null, prefs, Now, Utc);
        Assert.Equal(NotificationPlanner.ReminderDays, plan.Count);
        Assert.All(plan, n => Assert.Equal(NotificationKind.StartReminder, n.Kind));
        Assert.Equal(new DateTimeOffset(2026, 11, 12, 18, 30, 0, TimeSpan.Zero), plan[0].At); // dnes, je teprve 10:00
        Assert.Equal(plan[0].At.AddDays(6), plan[^1].At);

        Assert.DoesNotContain(NotificationPlanner.Plan(Running(2, FastPlan.SixteenEight), prefs, Now, Utc),
            n => n.Kind == NotificationKind.StartReminder);
    }

    [Fact]
    public void Reminder_after_todays_time_starts_tomorrow_in_local_zone()
    {
        var prague = TimeZoneInfo.FindSystemTimeZoneById("Europe/Prague");
        var prefs = new NotificationPreferences(StartReminder: true, ReminderTime: new TimeSpan(8, 0, 0));
        var plan = NotificationPlanner.Plan(null, prefs, Now, prague); // 10:00 UTC = 11:00 v Praze

        var first = TimeZoneInfo.ConvertTime(plan[0].At, prague);
        Assert.Equal(new DateTime(2026, 11, 13, 8, 0, 0), first.DateTime);
    }

    [Fact]
    public void Ids_are_unique_and_within_known_range()
    {
        var all = NotificationPlanner.AllIds.ToHashSet();
        var plan = NotificationPlanner.Plan(Running(0.5, FastPlan.Custom(100 * 60)), new NotificationPreferences(), Now, Utc);
        Assert.Equal(plan.Count, plan.Select(n => n.Id).Distinct().Count());
        Assert.All(plan, n => Assert.Contains(n.Id, all));
    }

    [Theory]
    [InlineData("cs-CZ", "Cíl splněn 🎉", "Postíš se už 16 h.")]
    [InlineData("en-US", "Goal reached 🎉", "You've fasted for 16 h.")]
    public void Texts_are_localized(string culture, string title, string bodyStart)
    {
        using var _ = new CultureScope(culture);
        var goal = NotificationPlanner.Plan(Running(1, FastPlan.SixteenEight), new NotificationPreferences(), Now, Utc)
            .Single(n => n.Kind == NotificationKind.GoalReached);
        Assert.Equal(title, goal.Title);
        Assert.StartsWith(bodyStart, goal.Body);
    }
}
