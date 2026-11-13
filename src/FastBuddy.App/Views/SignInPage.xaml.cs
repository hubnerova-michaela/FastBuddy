using FastBuddy.App.ViewModels;

namespace FastBuddy.App.Views;

public partial class SignInPage : ContentPage
{
	public SignInPage(SignInViewModel vm)
	{
		InitializeComponent();
		BindingContext = vm;
	}
}
