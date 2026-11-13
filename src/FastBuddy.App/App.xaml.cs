using FastBuddy.App.Services;
using FastBuddy.App.Services.Account;
using FastBuddy.Core.Services;
using FastBuddy.Core.Sync;

namespace FastBuddy.App;

public partial class App : Application
{
	private readonly IFastNotifications _notifications;
	private readonly IAccountService _account;

	public App(ILocalizationService localization, IThemeService theme, IFastNotifications notifications,
		IAccountService account, FastService fasts, ISyncService sync)
	{
		_notifications = notifications;
		_account = account;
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

	protected override Window CreateWindow(IActivationState? activationState) => new(new AppShell());

	// Při startu a návratu do popředí naplánujeme notifikace znovu (posune se třeba okno připomínek).
	protected override void OnStart()
	{
		_ = _account.InitializeAsync(); // obnoví přihlášení na pozadí
		_ = _notifications.RescheduleAsync();
	}
	protected override void OnResume() => _ = _notifications.RescheduleAsync();
}
