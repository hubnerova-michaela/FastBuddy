using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FastBuddy.App.Helpers;
using FastBuddy.App.Services;
using FastBuddy.Core.Models;
using FastBuddy.Core.Services;

namespace FastBuddy.App.ViewModels;

public sealed partial class EditFastViewModel(FastService fasts, IDialogService dialogs, INavigationService nav)
	: ObservableObject, IQueryAttributable
{
	private Guid _id;

	public List<PlanOption> Plans { get; } = PlanOption.CreateAll();

	[ObservableProperty, NotifyPropertyChangedFor(nameof(IsCustomSelected))]
	public partial PlanOption? SelectedPlan { get; set; }

	public bool IsCustomSelected => SelectedPlan?.Type == FastPlanType.Custom;

	[ObservableProperty, NotifyPropertyChangedFor(nameof(CustomHoursText))]
	public partial double CustomHours { get; set; } = 20;

	public string CustomHoursText => $"{CustomHours:0} h";

	[ObservableProperty] public partial DateTime? StartDate { get; set; }
	[ObservableProperty] public partial TimeSpan? StartTime { get; set; }

	[ObservableProperty, NotifyPropertyChangedFor(nameof(IsFinished))]
	public partial bool IsRunning { get; set; }

	public bool IsFinished => !IsRunning;

	[ObservableProperty] public partial DateTime? EndDate { get; set; }
	[ObservableProperty] public partial TimeSpan? EndTime { get; set; }
	[ObservableProperty] public partial string? Note { get; set; }
	[ObservableProperty] public partial string Title { get; set; } = "Upravit půst";
	[ObservableProperty] public partial bool IsLoaded { get; set; }

	public DateTime MaxDate => DateTime.Today;

	public async void ApplyQueryAttributes(IDictionary<string, object> query)
	{
		if (query.TryGetValue("id", out var v) && v is Guid id)
			await LoadAsync(id);
	}

	private async Task LoadAsync(Guid id)
	{
		var f = await fasts.GetAsync(id);
		if (f is null)
		{
			await dialogs.AlertAsync("Chyba", "Půst nebyl nalezen.");
			await nav.GoBackAsync();
			return;
		}

		_id = id;
		SelectedPlan = Plans.First(p => p.Type == f.PlanType);
		if (f.PlanType == FastPlanType.Custom) CustomHours = Math.Round(f.TargetMinutes / 60.0);
		(StartDate, StartTime) = DateTimeInput.Split(f.StartedAt);
		IsRunning = f.EndedAt is null;
		var end = f.EndedAt ?? DateTimeOffset.Now;
		(EndDate, EndTime) = DateTimeInput.Split(end);
		Note = f.Note;
		Title = IsRunning ? "Upravit běžící půst" : "Upravit půst";
		IsLoaded = true;
	}

	[RelayCommand]
	private async Task SaveAsync()
	{
		if (SelectedPlan is null) return;
		try
		{
			var start = DateTimeInput.Combine(StartDate, StartTime);
			DateTimeOffset? end = IsRunning ? null : DateTimeInput.Combine(EndDate, EndTime);
			await fasts.UpdateAsync(_id, SelectedPlan.ToPlan(CustomHours), start, end, Note);
			await nav.GoBackAsync();
		}
		catch (Exception ex) when (ex is FastValidationException or ArgumentOutOfRangeException)
		{
			await dialogs.AlertAsync("Nelze uložit", ex.Message);
		}
	}

	[RelayCommand]
	private async Task DeleteAsync()
	{
		if (!await dialogs.ConfirmAsync("Smazat půst", "Opravdu smazat tento půst? Akci nelze vrátit.", "Smazat"))
			return;
		await fasts.DeleteAsync(_id);
		await nav.GoBackAsync();
	}

	[RelayCommand]
	private Task CancelAsync() => nav.GoBackAsync();
}
