namespace FastBuddy.App.Services;

public interface IDialogService
{
	Task AlertAsync(string title, string message);
	Task<bool> ConfirmAsync(string title, string message, string accept = "Ano", string cancel = "Zrušit");
}

public sealed class DialogService : IDialogService
{
	private static Page Page => Shell.Current?.CurrentPage ?? Application.Current!.Windows[0].Page!;

	public Task AlertAsync(string title, string message) =>
		MainThread.InvokeOnMainThreadAsync(() => Page.DisplayAlertAsync(title, message, "OK"));

	public Task<bool> ConfirmAsync(string title, string message, string accept = "Ano", string cancel = "Zrušit") =>
		MainThread.InvokeOnMainThreadAsync(() => Page.DisplayAlertAsync(title, message, accept, cancel));
}
