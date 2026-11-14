using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FastBuddy.App.Resources.Localization;
using FastBuddy.App.Services;
using FastBuddy.App.Services.Account;
using FastBuddy.Core.Localization;
using FastBuddy.Core.Services;
using FastBuddy.Core.Notifications;

namespace FastBuddy.App.ViewModels;

public sealed partial class LanguageOption(AppLanguage language, string label) : ObservableObject
{
	public AppLanguage Language { get; } = language;
	public string Label { get; } = label;

	[ObservableProperty]
	public partial bool IsSelected { get; set; }
}

public sealed partial class ThemeOption(ThemeChoice theme, string label) : ObservableObject
{
	public ThemeChoice Theme { get; } = theme;
	public string Label { get; } = label;

	[ObservableProperty]
	public partial bool IsSelected { get; set; }
}

public sealed partial class SettingsViewModel : ObservableObject
{
	// Názvy jazyků se záměrně nepřekládají – každý jazyk je uvedený svým vlastním jménem.
	private const string CzechName = "Čeština";
	private const string EnglishName = "English";

	private readonly ILocalizationService _localization;
	private readonly IThemeService _theme;
	private readonly IFastNotifications _notifications;
	private readonly IAccountService _account;
	private readonly INavigationService _nav;
	private readonly IDialogService _dialogs;
	private readonly FastService _fasts;
	private readonly SignOutBackup _backup;
	private readonly IPreferences _preferences;
	private bool _loadingNotifications;

	public SettingsViewModel(ILocalizationService localization, IThemeService theme, IFastNotifications notifications,
		IAccountService account, INavigationService nav, IDialogService dialogs, FastService fasts,
		SignOutBackup backup, IPreferences preferences)
	{
		_fasts = fasts;
		_backup = backup;
		_preferences = preferences;
		_localization = localization;
		_theme = theme;
		_notifications = notifications;
		_account = account;
		_nav = nav;
		_dialogs = dialogs;
		_account.SignedInChanged += (_, _) => MainThread.BeginInvokeOnMainThread(RefreshAccount);
		RefreshAccount();
		LoadNotificationPreferences();
		Languages = new ObservableCollection<LanguageOption>(CreateOptions());
		Themes = new ObservableCollection<ThemeOption>(CreateThemeOptions());
	}

	public ObservableCollection<LanguageOption> Languages { get; }
	public ObservableCollection<ThemeOption> Themes { get; }

	public string VersionText => string.Format(AppResources.Settings_Version, AppInfo.Current.VersionString);

	/// <summary>Volá stránka při zobrazení – po změně jazyka je potřeba nový popisek „Podle telefonu (…)“.</summary>
	public void Refresh()
	{
		Languages.Clear();
		foreach (var option in CreateOptions()) Languages.Add(option);
		Themes.Clear();
		foreach (var option in CreateThemeOptions()) Themes.Add(option);
		LoadNotificationPreferences();
		RefreshAccount();
		OnPropertyChanged(nameof(VersionText));
	}

	[RelayCommand]
	private void SelectLanguage(LanguageOption option)
	{
		foreach (var o in Languages) o.IsSelected = o == option;
		_localization.SetLanguage(option.Language); // vyvolá znovuvytvoření UI v novém jazyce
	}

	// ---------- účet ----------
	[ObservableProperty, NotifyPropertyChangedFor(nameof(IsSignedOut))]
	public partial bool IsSignedIn { get; set; }

	public bool IsSignedOut => !IsSignedIn;

	[ObservableProperty] public partial string AccountText { get; set; } = "";

	private void RefreshAccount()
	{
		IsSignedIn = _account.IsSignedIn;
		AccountText = IsSignedIn ? string.Format(AppResources.Account_SignedInAs, _account.Email) : AppResources.Account_SignedOutHint;
	}

	[RelayCommand]
	private Task SignInAsync() => _nav.GoToSignInAsync();

	/// <summary>
	/// Odhlášení: běžící půst se (po potvrzení) ukončí, vše se zazálohuje na server
	/// a teprve pak se data účtu z telefonu smažou. Bez internetu nabídne zkusit znovu.
	/// </summary>
	[RelayCommand]
	private async Task SignOutAsync()
	{
		var active = await _fasts.GetActiveAsync();
		var confirmed = active is not null
			? await _dialogs.ConfirmAsync(AppResources.SignOut_EndFastTitle, AppResources.SignOut_EndFastMessage,
				AppResources.SignOut_EndFastAccept)
			: await _dialogs.ConfirmAsync(AppResources.Account_SignOut, AppResources.Account_SignOutConfirm,
				AppResources.Account_SignOut);
		if (!confirmed) return;

		if (active is not null)
			await _fasts.EndAsync(active.Id);

		while (!await _backup.TryAsync())
		{
			var choice = await _dialogs.ActionSheetAsync(AppResources.SignOut_BackupFailed,
				AppResources.SignOut_Anyway, AppResources.SignOut_Retry);
			if (choice == AppResources.SignOut_Retry) continue;
			if (choice == AppResources.SignOut_Anyway) break;
			return; // zrušeno – zůstává přihlášený(á), nic se nesmaže
		}

		await _account.SignOutAsync();
		// Po odhlášení se při dalším spuštění znovu nabídne přihlášení (uvítací obrazovka).
		_preferences.Remove(WelcomeViewModel.DoneKey);
	}

	// ---------- upozornění ----------
	[ObservableProperty] public partial bool NotifyGoal { get; set; }
	[ObservableProperty] public partial bool NotifyStages { get; set; }
	[ObservableProperty] public partial bool RemindStart { get; set; }
	[ObservableProperty] public partial TimeSpan? ReminderTime { get; set; }

	partial void OnNotifyGoalChanged(bool value) => SaveNotificationPreferences();
	partial void OnNotifyStagesChanged(bool value) => SaveNotificationPreferences();
	partial void OnRemindStartChanged(bool value) => SaveNotificationPreferences();
	partial void OnReminderTimeChanged(TimeSpan? value) => SaveNotificationPreferences();

	private void LoadNotificationPreferences()
	{
		_loadingNotifications = true;
		var p = _notifications.Preferences;
		NotifyGoal = p.GoalReached;
		NotifyStages = p.StageChanges;
		RemindStart = p.StartReminder;
		ReminderTime = p.EffectiveReminderTime;
		_loadingNotifications = false;
	}

	private void SaveNotificationPreferences()
	{
		if (_loadingNotifications) return;
		_notifications.UpdatePreferences(new NotificationPreferences(NotifyGoal, NotifyStages, RemindStart, ReminderTime));
	}

	[RelayCommand]
	private void SelectTheme(ThemeOption option)
	{
		foreach (var o in Themes) o.IsSelected = o == option;
		_theme.SetTheme(option.Theme); // barvy se přepnou hned (AppThemeBinding)
	}

	private IEnumerable<ThemeOption> CreateThemeOptions()
	{
		var options = new[]
		{
			new ThemeOption(ThemeChoice.System, AppResources.Theme_System),
			new ThemeOption(ThemeChoice.Light, AppResources.Theme_Light),
			new ThemeOption(ThemeChoice.Dark, AppResources.Theme_Dark),
		};
		foreach (var o in options) o.IsSelected = o.Theme == _theme.Choice;
		return options;
	}

	private IEnumerable<LanguageOption> CreateOptions()
	{
		var deviceLanguage = LanguageResolver.Resolve(AppLanguage.System, _localization.DeviceCulture)
			.TwoLetterISOLanguageName == "cs" ? CzechName : EnglishName;
		var options = new[]
		{
			new LanguageOption(AppLanguage.System, string.Format(AppResources.Settings_LanguageSystem, deviceLanguage)),
			new LanguageOption(AppLanguage.Czech, CzechName),
			new LanguageOption(AppLanguage.English, EnglishName),
		};
		foreach (var o in options) o.IsSelected = o.Language == _localization.Preference;
		return options;
	}
}
