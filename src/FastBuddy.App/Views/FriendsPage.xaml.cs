using FastBuddy.App.ViewModels;

namespace FastBuddy.App.Views;

public partial class FriendsPage : ContentPage
{
	private readonly FriendsViewModel _vm;

	public FriendsPage(FriendsViewModel vm)
	{
		InitializeComponent();
		// Kódy jsou z velkých písmen – klávesnice je rovnou nabídne.
		CodeEntry.Keyboard = Keyboard.Create(KeyboardFlags.CapitalizeCharacter);
		BindingContext = _vm = vm;
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();
		await _vm.OnAppearingAsync();
	}

	protected override void OnDisappearing()
	{
		base.OnDisappearing();
		_vm.OnDisappearing();
	}
}
