using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FastBuddy.App.Helpers;
using FastBuddy.App.Resources.Localization;
using FastBuddy.App.Services;
using FastBuddy.Core.Models;
using FastBuddy.Core.Services;

namespace FastBuddy.App.ViewModels;

public sealed record FastListItem(
	Guid Id,
	string DateText,
	string TimeRangeText,
	string PlanName,
	string DurationText,
	bool IsCompleted,
	string? Note)
{
	public bool HasNote => !string.IsNullOrEmpty(Note);
	public string StatusIcon => IsCompleted ? "✅" : "⏹️";

	public static FastListItem From(Fast f) => new(
		f.Id,
		Format.LongDate(f.StartedAt),
		Format.LocalRange(f.StartedAt, f.EndedAt!.Value),
		f.Plan.Name,
		Format.Duration(f.EndedAt!.Value - f.StartedAt),
		f.IsCompleted,
		f.Note);
}

public sealed partial class HistoryViewModel : ObservableObject
{
	private readonly FastService _fasts;
	private readonly IDialogService _dialogs;
	private readonly INavigationService _nav;
	private bool _dirty = true;

	public HistoryViewModel(FastService fasts, IDialogService dialogs, INavigationService nav, ILocalizationService localization)
	{
		_fasts = fasts;
		_dialogs = dialogs;
		_nav = nav;
		_fasts.Changed += (_, _) => _dirty = true;
		localization.LanguageChanged += (_, _) => _dirty = true;
	}

	public ObservableCollection<FastListItem> Items { get; } = [];

	[ObservableProperty] public partial bool IsRefreshing { get; set; }
	[ObservableProperty] public partial bool IsEmpty { get; set; }

	public async Task OnAppearingAsync()
	{
		if (_dirty) await LoadAsync();
	}

	[RelayCommand]
	private async Task LoadAsync()
	{
		try
		{
			var history = await _fasts.GetHistoryAsync();
			Items.Clear();
			foreach (var f in history) Items.Add(FastListItem.From(f));
			IsEmpty = Items.Count == 0;
			_dirty = false;
		}
		finally
		{
			IsRefreshing = false;
		}
	}

	[RelayCommand]
	private Task EditAsync(FastListItem item) => _nav.GoToEditAsync(item.Id);

	[RelayCommand]
	private async Task DeleteAsync(FastListItem item)
	{
		if (!await _dialogs.ConfirmAsync(AppResources.History_DeleteTitle, string.Format(AppResources.History_DeleteMessage, item.DateText), AppResources.Common_Delete))
			return;
		await _fasts.DeleteAsync(item.Id);
		Items.Remove(item);
		IsEmpty = Items.Count == 0;
		_dirty = false;
	}
}
