using FastBuddy.App.Services;

namespace FastBuddy.App;

public partial class App : Application
{
	private readonly IFastNotifications _notifications;

	public App(ILocalizationService localization, IThemeService theme, IFastNotifications notifications)
	{
		_notifications = notifications;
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
	protected override void OnStart() => _ = _notifications.RescheduleAsync();
	protected override void OnResume() => _ = _notifications.RescheduleAsync();
}
