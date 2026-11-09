using FastBuddy.App.ViewModels;

namespace FastBuddy.App.Views;

public partial class TimerPage : ContentPage
{
	private readonly TimerViewModel _vm;

	public TimerPage(TimerViewModel vm)
	{
		InitializeComponent();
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
