using FastBuddy.App.Helpers;
using FastBuddy.App.Resources.Localization;
using FastBuddy.Core.Friends;
using Microsoft.Extensions.Logging;
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models;
using Plugin.LocalNotification.Core.Models.AndroidOption;
using Plugin.LocalNotification.Core.Models.AppleOption;

namespace FastBuddy.App.Services.Friends;

/// <summary>
/// Když přijde povzbuzení (aplikace běží), ukáže ho hned jako notifikaci.
/// O povolení se tu nežádá – pokud notifikace povolené nejsou, povzbuzení počká na záložce Přátelé.
/// </summary>
public sealed class CheerAlerts
{
	private const int FirstId = 1300; // 1000–1299 používá plán půstu
	private const int IdCount = 50;
	private readonly ILogger<CheerAlerts> _log;
	private int _next;

	public CheerAlerts(IFriendsService friends, ILogger<CheerAlerts> log)
	{
		_log = log;
		friends.CheerReceived += (_, cheer) => _ = ShowAsync(cheer);
	}

	private async Task ShowAsync(Cheer cheer)
	{
		try
		{
			var name = string.IsNullOrWhiteSpace(cheer.FromName) ? AppResources.Friends_NoName : cheer.FromName;
			var request = new NotificationRequest
			{
				NotificationId = FirstId + Interlocked.Increment(ref _next) % IdCount,
				Title = string.Format(AppResources.Cheer_NotificationTitle, name),
				Description = CheerText.Full(cheer.Emoji),
				Apple = new AppleOptions { PresentAsBanner = true },
				Android = new AndroidOptions { IconSmallName = new AndroidIcon("tab_timer") },
			};
			await MainThread.InvokeOnMainThreadAsync(async () =>
			{
				var center = LocalNotificationCenter.Current;
				if (await center.AreNotificationsEnabled())
					await center.Show(request);
			});
		}
		catch (Exception ex) { _log.LogWarning(ex, "Showing cheer failed"); }
	}
}
