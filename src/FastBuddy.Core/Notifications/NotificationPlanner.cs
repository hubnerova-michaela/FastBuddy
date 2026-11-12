using System.Globalization;
using FastBuddy.Core.Models;
using FastBuddy.Core.Resources;

namespace FastBuddy.Core.Notifications;

/// <summary>Co uživatel chce oznamovat.</summary>
public sealed record NotificationPreferences(
    bool GoalReached = true,
    bool StageChanges = true,
    bool StartReminder = false,
    TimeSpan? ReminderTime = null)
{
    public static readonly TimeSpan DefaultReminderTime = new(18, 0, 0);
    public TimeSpan EffectiveReminderTime => ReminderTime ?? DefaultReminderTime;
}

public enum NotificationKind
{
    GoalReached,
    StageStarted,
    StartReminder,
}

/// <summary>Jedna naplánovaná lokální notifikace. Id je stabilní, aby šla zrušit a nahradit.</summary>
public sealed record PlannedNotification(int Id, NotificationKind Kind, DateTimeOffset At, string Title, string Body);

/// <summary>
/// Spočítá, které notifikace mají být naplánované, z běžícího půstu a nastavení.
/// Čistá funkce – při každé změně (start/úprava/konec půstu, změna nastavení nebo jazyka)
/// se všechny naše notifikace zruší a naplánují znovu podle výsledku.
/// </summary>
public static class NotificationPlanner
{
    public const int GoalId = 1000;
    public const int StageIdBase = 1100; // + index fáze
    public const int ReminderIdBase = 1200; // + den 0..ReminderDays-1
    public const int ReminderDays = 7;

    /// <summary>Všechna Id, která planner může použít (pro zrušení starého plánu).</summary>
    public static IEnumerable<int> AllIds =>
        new[] { GoalId }
            .Concat(FastStages.All.Select(s => StageIdBase + s.Index))
            .Concat(Enumerable.Range(ReminderIdBase, ReminderDays));

    /// <summary>Fáze, která začíná do 10 minut od cíle, se neoznamuje zvlášť (stačí notifikace o cíli).</summary>
    private static readonly TimeSpan MergeWindow = TimeSpan.FromMinutes(10);

    public static IReadOnlyList<PlannedNotification> Plan(
        Fast? active, NotificationPreferences prefs, DateTimeOffset now, TimeZoneInfo zone)
    {
        var result = new List<PlannedNotification>();

        if (active is { IsActive: true })
        {
            var goalAt = active.StartedAt + active.Target;
            var goalPlanned = prefs.GoalReached && goalAt > now;
            if (goalPlanned)
            {
                result.Add(new(GoalId, NotificationKind.GoalReached, goalAt,
                    CoreStrings.Notif_GoalTitle,
                    Format(CoreStrings.Notif_GoalBody, Hours(active.Target))));
            }

            if (prefs.StageChanges)
            {
                foreach (var stage in FastStages.All.Where(s => s.Index > 0))
                {
                    var at = active.StartedAt + stage.Start;
                    if (at <= now) continue;
                    if (goalPlanned && (at - goalAt).Duration() < MergeWindow) continue;
                    result.Add(new(StageIdBase + stage.Index, NotificationKind.StageStarted, at,
                        Format(CoreStrings.Notif_StageTitle, stage.Emoji, stage.Name),
                        stage.Description));
                }
            }
        }
        else if (prefs.StartReminder)
        {
            // Připomínka jen když žádný půst neběží; plánujeme pár dní dopředu,
            // aby fungovala, i když uživatel aplikaci několik dní neotevře.
            var localNow = TimeZoneInfo.ConvertTime(now, zone);
            var first = localNow.Date + prefs.EffectiveReminderTime;
            if (first <= localNow.DateTime) first = first.AddDays(1);
            for (var day = 0; day < ReminderDays; day++)
            {
                var local = first.AddDays(day);
                var at = new DateTimeOffset(local, zone.GetUtcOffset(local));
                result.Add(new(ReminderIdBase + day, NotificationKind.StartReminder, at,
                    CoreStrings.Notif_ReminderTitle, CoreStrings.Notif_ReminderBody));
            }
        }

        return result.OrderBy(n => n.At).ToList();
    }

    /// <summary>„16 h“ nebo „16 h 30 min“ (zkratky jsou stejné v češtině i angličtině).</summary>
    private static string Hours(TimeSpan t)
    {
        var h = (int)t.TotalHours;
        return t.Minutes == 0 ? $"{h} h" : $"{h} h {t.Minutes} min";
    }

    private static string Format(string pattern, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, pattern, args);
}
