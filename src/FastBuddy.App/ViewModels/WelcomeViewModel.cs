using CommunityToolkit.Mvvm.Input;
using FastBuddy.App.Services;

namespace FastBuddy.App.ViewModels;

/// <summary>
/// Uvítání při úplně prvním spuštění: nabídne přihlášení (záloha, přátelé), ale nenutí ho.
/// Ukáže se jen jednou a jen tomu, kdo ještě není přihlášený.
/// </summary>
public sealed partial class WelcomeViewModel(IPreferences preferences)
{
	public const string DoneKey = "welcome_done";

	public static bool ShouldShow(IPreferences preferences, bool isSignedIn) =>
		!isSignedIn && !preferences.Get(DoneKey, false);

	[RelayCommand]
	private void SignIn() => Finish(signIn: true);

	[RelayCommand]
	private void Skip() => Finish(signIn: false);

	private void Finish(bool signIn)
	{
		preferences.Set(DoneKey, true);
		var shell = new AppShell();
		if (signIn)
		{
			// Na přihlášení přejdeme, až je Shell v okně (dřív navigace nefunguje).
			void OnLoaded(object? sender, EventArgs e)
			{
				shell.Loaded -= OnLoaded;
				_ = shell.GoToAsync(ShellNavigationService.SignInRoute);
			}
			shell.Loaded += OnLoaded;
		}
		Application.Current!.Windows[0].Page = shell;
	}
}
