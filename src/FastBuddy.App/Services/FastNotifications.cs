using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Notifications;
using FastBuddy.Core.Services;
using Microsoft.Extensions.Logging;
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models;
using Plugin.LocalNotification.Core.Models.AndroidOption;
using Plugin.LocalNotification.Core.Models.AppleOption;

namespace FastBuddy.App.Services;

public interface IFastNotifications
{
	NotificationPreferences Preferences { get; }
	void UpdatePreferences(NotificationPreferences preferences);

	/// <summary>Zruší všechny naše naplánované notifikace a naplánuje je znovu podle aktuálního stavu.</summary>
	Task RescheduleAsync();
}

/// <summary>
/// Doručování lokálních notifikací (Plugin.LocalNotification). Co a kdy oznámit počítá
/// <see cref="NotificationPlanner"/> v Core; tady se jen plán převede na systémové notifikace.
/// Přeplánuje se při změně půstu, jazyka, nastavení a při startu/návratu aplikace.
/// </summary>
public sealed class FastNotifications : IFastNotifications
{
	private const string GoalKey = "notif_goal";
	private const string StageKey = "notif_stage";
	private const string ReminderKey = "notif_reminder";
	private const string ReminderTimeKey = "notif_reminder_time";

	private readonly FastService _fasts;
	private readonly IClock _clock;
	private readonly IPreferences _store;
	private readonly ILogger<FastNotifications> _log;
	private readonly SemaphoreSlim _gate = new(1, 1);

	public FastNotifications(FastService fasts, IClock clock, IPreferences store,
		ILocalizationService localization, ILogger<FastNotifications> log)
	{
		_fasts = fasts;
		_clock = clock;
		_store = store;
		_log = log;
		Preferences = new NotificationPreferences(
			GoalReached: store.Get(GoalKey, true),
			StageChanges: store.Get(StageKey, true),
			StartReminder: store.Get(ReminderKey, false),
			ReminderTime: TimeSpan.FromTicks(store.Get(ReminderTimeKey, NotificationPreferences.DefaultReminderTime.Ticks)));

		_fasts.Changed += (_, _) => _ = RescheduleAsync();
		localization.LanguageChanged += (_, _) => _ = RescheduleAsync(); // texty v novém jazyce
	}

	public NotificationPreferences Preferences { get; private set; }

	public void UpdatePreferences(NotificationPreferences preferences)
	{
		Preferences = preferences;
		_store.Set(GoalKey, preferences.GoalReached);
		_store.Set(StageKey, preferences.StageChanges);
		_store.Set(ReminderKey, preferences.StartReminder);
		_store.Set(ReminderTimeKey, preferences.EffectiveReminderTime.Ticks);
		_ = RescheduleAsync();
	}

	public async Task RescheduleAsync()
	{
		await _gate.WaitAsync();
		try
		{
			var plan = NotificationPlanner.Plan(await _fasts.GetActiveAsync(), Preferences, _clock.UtcNow, _clock.LocalZone);
			await MainThread.InvokeOnMainThreadAsync(async () =>
			{
				var center = LocalNotificationCenter.Current;
				center.Cancel(NotificationPlanner.AllIds.ToArray());
				if (plan.Count == 0) return;

				// O povolení žádáme až ve chvíli, kdy je opravdu co oznamovat.
				if (!await center.AreNotificationsEnabled() && !await center.RequestNotificationPermission())
				{
					_log.LogInformation("Notifications are not allowed; {Count} planned notifications skipped", plan.Count);
					return;
				}

				foreach (var n in plan)
					await center.Show(ToRequest(n));
			});
		}
		catch (Exception ex)
		{
			// Notifikace nesmí shodit aplikaci – v nejhorším se jen nedoručí.
			_log.LogError(ex, "Rescheduling notifications failed");
		}
		finally
		{
			_gate.Release();
		}
	}

	private static NotificationRequest ToRequest(PlannedNotification n) => new()
	{
		NotificationId = n.Id,
		Title = n.Title,
		Description = n.Body,
		Schedule = new NotificationRequestSchedule
		{
			NotifyTime = n.At.LocalDateTime,
			Android = new AndroidScheduleOptions
			{
				// Přesně, pokud systém dovolí (SCHEDULE_EXACT_ALARM), jinak nepřesně – Android pak
				// doručí s oknem až ~1 h. Plugin by notifikaci zpožděnou o víc než AllowedDelay
				// (výchozí 1 min) tiše zahodil, proto toleranci zvyšujeme.
				ScheduleMode = AndroidScheduleMode.Default,
				AllowedDelay = TimeSpan.FromHours(2),
			},
		},
		Apple = new AppleOptions { PresentAsBanner = true },
		Android = new AndroidOptions { IconSmallName = new AndroidIcon("tab_timer") },
	};
}
