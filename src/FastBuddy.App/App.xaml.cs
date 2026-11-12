using FastBuddy.App.Services;

namespace FastBuddy.App;

public partial class App : Application
{
	public App(ILocalizationService localization, IThemeService theme)
	{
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
}
