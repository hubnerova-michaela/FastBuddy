using FastBuddy.App.Services;
using FastBuddy.App.Views;

namespace FastBuddy.App;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
		Routing.RegisterRoute(ShellNavigationService.EditRoute, typeof(EditFastPage));
		Routing.RegisterRoute(ShellNavigationService.StagesRoute, typeof(StagesPage));
		Routing.RegisterRoute(ShellNavigationService.SignInRoute, typeof(SignInPage));
	}
}
