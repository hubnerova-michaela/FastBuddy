using FastBuddy.App.Services;
using FastBuddy.App.Services.Account;
using FastBuddy.App.Services.Friends;
using FastBuddy.App.ViewModels;
using FastBuddy.App.Views;
using FastBuddy.Core.Friends;
using FastBuddy.Core.Services;
using FastBuddy.Core.Sync;

namespace FastBuddy.App;

public partial class App : Application
{
	private readonly IFastNotifications _notifications;
	private readonly IAccountService _account;
	private readonly ISyncService _sync;
	private readonly IFriendsService _friends;
	private readonly IServiceProvider _services;

	public App(ILocalizationService localization, IThemeService theme, IFastNotifications notifications,
		IAccountService account, FastService fasts, ISyncService sync, IFriendsService friends,
		CheerAlerts cheerAlerts, // vytvořením se napojí na příchozí povzbuzení
		IServiceProvider services)
	{
		_services = services;
		_friends = friends;
		_notifications = notifications;
		_account = account;
		_sync = sync;
		// Po přihlášení/odhlášení: obnovit obrazovky, synchronizovat a přeplánovat notifikace.
		account.SignedInChanged += (_, _) =>
		{
			fasts.NotifyChangedExternally();
			sync.RequestSync();
			_ = notifications.RescheduleAsync();
		};
		InitializeComponent();
		theme.Apply(); // uložený světlý/tmavý režim (výchozí: podle telefonu)
		// Po změně jazyka vytvoříme Shell znovu – všechny stránky se načtou s texty v novém jazyce.
		localization.LanguageChanged += (_, _) => MainThread.BeginInvokeOnMainThread(() =>
		{
			if (Windows.Count == 0) return;
			var shell = new AppShell();
			Windows[0].Page = shell;
			// Jazyk se mění v Nastavení – zůstaneme tam.
			_ = shell.GoToAsync("//settings", animate: false);
		});
	}

	// Při úplně prvním spuštění (a bez účtu) nejdřív uvítání, jinak rovnou aplikace.
	protected override Window CreateWindow(IActivationState? activationState) =>
		WelcomeViewModel.ShouldShow(_services.GetRequiredService<IPreferences>(), _account.IsSignedIn)
			? new(_services.GetRequiredService<WelcomePage>())
			: new(new AppShell());

	// Při startu a návratu do popředí synchronizujeme a znovu naplánujeme notifikace
	// (posune se třeba okno připomínek).
	protected override void OnStart()
	{
		_ = StartAsync();
		_ = _notifications.RescheduleAsync();
	}

	private async Task StartAsync()
	{
		await _account.InitializeAsync(); // obnoví přihlášení na pozadí
		_sync.RequestSync();
		await _friends.StartLiveAsync(); // živý stav přátel a povzbuzení
	}

	// V pozadí systém spojení stejně ukončí – zavřeme ho sami a po návratu otevřeme znovu.
	protected override void OnSleep() => _ = _friends.StopLiveAsync();

	protected override void OnResume()
	{
		_sync.RequestSync();
		_ = _friends.StartLiveAsync();
		_ = _notifications.RescheduleAsync();
	}
}
