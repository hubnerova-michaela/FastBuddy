using FastBuddy.App.ViewModels;

namespace FastBuddy.App.Views;

public partial class WelcomePage : ContentPage
{
	public WelcomePage(WelcomeViewModel vm)
	{
		InitializeComponent();
		BindingContext = vm;
	}
}
