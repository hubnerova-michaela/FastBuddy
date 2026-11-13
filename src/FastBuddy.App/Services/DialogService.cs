using FastBuddy.App.Resources.Localization;

namespace FastBuddy.App.Services;

public interface IDialogService
{
	Task AlertAsync(string title, string message);

	/// <summary>Potvrzovací dialog; bez textů tlačítek použije „Ano“ / „Zrušit“ v aktuálním jazyce.</summary>
	Task<bool> ConfirmAsync(string title, string message, string? accept = null, string? cancel = null);

	/// <summary>Dialog s textovým polem; null = zrušeno.</summary>
	Task<string?> PromptAsync(string title, string message, string? initialValue = null, int maxLength = -1);

	/// <summary>Nabídka akcí; vrací text zvolené akce, null = zrušeno.</summary>
	Task<string?> ActionSheetAsync(string title, string? destructive, params string[] actions);
}

public sealed class DialogService : IDialogService
{
	private static Page Page => Shell.Current?.CurrentPage ?? Application.Current!.Windows[0].Page!;

	public Task AlertAsync(string title, string message) =>
		MainThread.InvokeOnMainThreadAsync(() => Page.DisplayAlertAsync(title, message, "OK"));

	public Task<bool> ConfirmAsync(string title, string message, string? accept = null, string? cancel = null) =>
		MainThread.InvokeOnMainThreadAsync(() => Page.DisplayAlertAsync(
			title, message, accept ?? AppResources.Common_Yes, cancel ?? AppResources.Common_Cancel));

	public Task<string?> PromptAsync(string title, string message, string? initialValue = null, int maxLength = -1) =>
		MainThread.InvokeOnMainThreadAsync(() => Page.DisplayPromptAsync(title, message,
			AppResources.Common_Save, AppResources.Common_Cancel, maxLength: maxLength, initialValue: initialValue ?? ""));

	public async Task<string?> ActionSheetAsync(string title, string? destructive, params string[] actions)
	{
		var choice = await MainThread.InvokeOnMainThreadAsync(() =>
			Page.DisplayActionSheetAsync(title, AppResources.Common_Cancel, destructive, actions));
		return choice == AppResources.Common_Cancel ? null : choice;
	}
}
