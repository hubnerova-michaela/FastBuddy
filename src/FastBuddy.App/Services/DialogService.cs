using FastBuddy.App.Resources.Localization;

namespace FastBuddy.App.Services;

public interface IDialogService
{
	Task AlertAsync(string title, string message);

	/// <summary>Potvrzovací dialog; bez textů tlačítek použije „Ano“ / „Zrušit“ v aktuálním jazyce.</summary>
	Task<bool> ConfirmAsync(string title, string message, string? accept = null, string? cancel = null);
}

public sealed class DialogService : IDialogService
{
	private static Page Page => Shell.Current?.CurrentPage ?? Application.Current!.Windows[0].Page!;

	public Task AlertAsync(string title, string message) =>
		MainThread.InvokeOnMainThreadAsync(() => Page.DisplayAlertAsync(title, message, "OK"));

	public Task<bool> ConfirmAsync(string title, string message, string? accept = null, string? cancel = null) =>
		MainThread.InvokeOnMainThreadAsync(() => Page.DisplayAlertAsync(
			title, message, accept ?? AppResources.Common_Yes, cancel ?? AppResources.Common_Cancel));
}
