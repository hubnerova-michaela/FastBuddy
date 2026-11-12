using FastBuddy.App.ViewModels;

namespace FastBuddy.App.Views;

public partial class StagesPage : ContentPage
{
	private readonly StagesViewModel _vm;

	public StagesPage(StagesViewModel vm)
	{
		InitializeComponent();
		BindingContext = _vm = vm;
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();
		await _vm.OnAppearingAsync();
		// Odrolovat na aktuální fázi (první dvě jsou vidět i bez rolování).
		if (_vm.CurrentIndex > 1)
			StageList.ScrollTo(_vm.CurrentIndex, position: ScrollToPosition.Start, animate: false);
	}

	protected override void OnDisappearing()
	{
		base.OnDisappearing();
		_vm.OnDisappearing();
	}
}
