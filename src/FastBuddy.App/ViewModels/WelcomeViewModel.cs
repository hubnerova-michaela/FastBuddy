using CommunityToolkit.Mvvm.Input;
using FastBuddy.App.Services;

namespace FastBuddy.App.ViewModels;

/// <summary>
/// Uvítání při úplně prvním spuštění: nabídne přihlášení (záloha, přátelé), ale nenutí ho.
/// Ukáže se při spuštění tomu, kdo není přihlášený a nezvolil „pokračovat bez účtu“
/// (tedy nováčkům a po odhlášení).
/// </summary>
public sealed partial class WelcomeViewModel(IPreferences preferences)
{
	public const string DoneKey = "welcome_done";

	public static bool ShouldShow(IPreferences preferences, bool isSignedIn) =>
		!isSignedIn && !preferences.Get(DoneKey, false);

	[RelayCommand]
	private void SignIn() => Finish(ShellNavigationService.SignInRoute);

	[RelayCommand]
	private void CreateAccount() => Finish(ShellNavigationService.RegisterRoute);

	/// <summary>Host: uvítání už se neukáže (dokud se někdo nepřihlásí a zase neodhlásí).</summary>
	[RelayCommand]
	private void Skip()
	{
		preferences.Set(DoneKey, true);
		Finish(route: null);
	}

	private static void Finish(string? route)
	{
		var shell = new AppShell();
		if (route is not null)
		{
			// Na přihlášení přejdeme, až je Shell v okně (dřív navigace nefunguje).
			void OnLoaded(object? sender, EventArgs e)
			{
				shell.Loaded -= OnLoaded;
				_ = shell.GoToAsync(route);
			}
			shell.Loaded += OnLoaded;
		}
		Application.Current!.Windows[0].Page = shell;
	}
}
