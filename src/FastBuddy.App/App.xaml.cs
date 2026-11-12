using FastBuddy.App.Services;

namespace FastBuddy.App;

public partial class App : Application
{
	public App(ILocalizationService localization)
	{
		InitializeComponent();
		// Po změně jazyka vytvoříme Shell znovu – všechny stránky se načtou s texty v novém jazyce.
		localization.LanguageChanged += (_, _) => MainThread.BeginInvokeOnMainThread(() =>
		{
			if (Windows.Count > 0)
				Windows[0].Page = new AppShell();
		});
	}

	protected override Window CreateWindow(IActivationState? activationState) => new(new AppShell());
}
