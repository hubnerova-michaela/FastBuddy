using FastBuddy.App.ViewModels;

namespace FastBuddy.App.Views;

public partial class SignInPage : ContentPage
{
	public SignInPage(SignInViewModel vm)
	{
		InitializeComponent();
		BindingContext = vm;

		// Po odeslání kódu přesunout klávesnici do pole pro kód. Jinak by zůstala
		// v právě skrytém poli s e-mailem a číslice by se psaly tam.
		vm.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(SignInViewModel.IsCodeStep) && vm.IsCodeStep)
				Dispatcher.Dispatch(() => CodeEntry.Focus());
		};
	}
}
