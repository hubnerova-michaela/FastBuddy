using FastBuddy.App.ViewModels;

namespace FastBuddy.App.Views;

public partial class EditFastPage : ContentPage
{
	public EditFastPage(EditFastViewModel vm)
	{
		InitializeComponent();
		BindingContext = vm;
	}
}
