using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FastBuddy.App.Helpers;
using FastBuddy.App.Resources.Localization;
using FastBuddy.App.Services;
using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Models;
using FastBuddy.Core.Services;

namespace FastBuddy.App.ViewModels;

public sealed partial class TimerViewModel : ObservableObject
{
	private readonly FastService _fasts;
	private readonly IClock _clock;
	private readonly IDialogService _dialogs;
	private readonly INavigationService _nav;
	private IDispatcherTimer? _timer;
	private bool _isVisible;

	public TimerViewModel(FastService fasts, IClock clock, IDialogService dialogs, INavigationService nav, ILocalizationService localization)
	{
		_fasts = fasts;
		_clock = clock;
		_dialogs = dialogs;
		_nav = nav;
		Plans = new ObservableCollection<PlanOption>(PlanOption.CreateAll());
		SelectPlan(Plans[0]);
		_fasts.Changed += async (_, _) => { if (_isVisible) await MainThread.InvokeOnMainThreadAsync(LoadAsync); };
		localization.LanguageChanged += async (_, _) =>
		{
			OnPropertyChanged(nameof(SelectedTargetText));
			await LoadAsync();
		};
	}

	// ---------- stav: běžící půst ----------
	[ObservableProperty, NotifyPropertyChangedFor(nameof(HasActiveFast), nameof(IsIdle))]
	public partial Fast? ActiveFast { get; set; }

	public bool HasActiveFast => ActiveFast is not null;
	public bool IsIdle => ActiveFast is null;

	[ObservableProperty] public partial string ElapsedText { get; set; } = "00:00:00";
	[ObservableProperty] public partial string RemainingText { get; set; } = "";
	[ObservableProperty] public partial string HeadlineText { get; set; } = "";
	[ObservableProperty] public partial double Progress { get; set; }
	[ObservableProperty] public partial bool IsGoalReached { get; set; }
	[ObservableProperty] public partial string StartedText { get; set; } = "";
	[ObservableProperty] public partial string GoalText { get; set; } = "";
	[ObservableProperty] public partial string ActivePlanName { get; set; } = "";
	[ObservableProperty] public partial string StreakText { get; set; } = "";

	// ---------- aktuální fáze půstu ----------
	[ObservableProperty] public partial string StageEmoji { get; set; } = "";
	[ObservableProperty] public partial string StageName { get; set; } = "";
	[ObservableProperty] public partial string StageHint { get; set; } = "";
	[ObservableProperty] public partial double StageProgress { get; set; }

	// ---------- stav: nastavení nového půstu ----------
	public ObservableCollection<PlanOption> Plans { get; }

	[ObservableProperty, NotifyPropertyChangedFor(nameof(IsCustomSelected), nameof(SelectedTargetText))]
	public partial PlanOption? SelectedPlan { get; set; }

	public bool IsCustomSelected => SelectedPlan?.Type == FastPlanType.Custom;

	[ObservableProperty, NotifyPropertyChangedFor(nameof(CustomHoursText), nameof(SelectedTargetText))]
	public partial double CustomHours { get; set; } = 20;

	public string CustomHoursText => $"{CustomHours:0} h";
	public string SelectedTargetText => SelectedPlan is null ? "" : string.Format(AppResources.Timer_GoalText, Format.Duration(SelectedPlan.ToPlan(CustomHours).Target));

	[ObservableProperty] public partial bool StartedEarlier { get; set; }
	[ObservableProperty] public partial DateTime? StartDate { get; set; } = DateTime.Today;
	[ObservableProperty] public partial TimeSpan? StartTime { get; set; } = DateTime.Now.TimeOfDay;
	[ObservableProperty] public partial string? NewNote { get; set; }

	public DateTime MaxDate => DateTime.Today;

	// ---------- životní cyklus ----------
	public async Task OnAppearingAsync()
	{
		_isVisible = true;
		await LoadAsync();
		_timer ??= CreateTimer();
		_timer.Start();
	}

	public void OnDisappearing()
	{
		_isVisible = false;
		_timer?.Stop();
	}

	private IDispatcherTimer CreateTimer()
	{
		var t = Application.Current!.Dispatcher.CreateTimer();
		t.Interval = TimeSpan.FromSeconds(1);
		t.Tick += (_, _) => Tick();
		return t;
	}

	private async Task LoadAsync()
	{
		ActiveFast = await _fasts.GetActiveAsync();
		var history = await _fasts.GetHistoryAsync();
		var stats = StatsCalculator.Calculate(history, _clock.UtcNow, _clock.LocalZone);
		StreakText = stats.CurrentStreakDays > 0 ? string.Format(AppResources.Timer_Streak, Format.Days(stats.CurrentStreakDays)) : "";
		if (ActiveFast is null)
		{
			StartedEarlier = false;
			StartDate = DateTime.Today;
			StartTime = new TimeSpan(DateTime.Now.Hour, DateTime.Now.Minute, 0);
		}
		Tick();
	}

	private void Tick()
	{
		if (ActiveFast is not { } f) return;
		var now = _clock.UtcNow;
		var elapsed = f.Elapsed(now);
		var remaining = f.Remaining(now);

		ElapsedText = Format.Clock(elapsed);
		Progress = f.Progress(now);
		IsGoalReached = elapsed >= f.Target;
		RemainingText = IsGoalReached
			? string.Format(AppResources.Timer_GoalReached, Format.Duration(elapsed - f.Target))
			: string.Format(AppResources.Timer_Remaining, Format.Clock(remaining));
		HeadlineText = IsGoalReached ? AppResources.Timer_HeadlineDone : AppResources.Timer_HeadlineFasting;
		ActivePlanName = f.Plan.Name;
		StartedText = Format.LocalDateTime(f.StartedAt);
		GoalText = Format.LocalDateTime(f.StartedAt + f.Target);

		var stage = FastStages.Current(elapsed);
		StageEmoji = stage.Emoji;
		StageName = stage.Name;
		StageProgress = stage.ProgressAt(elapsed);
		StageHint = FastStages.Next(stage) is { } next
			? string.Format(AppResources.Timer_NextStage, next.Name, Format.Duration(next.Start - elapsed))
			: AppResources.Timer_LastStage;
	}

	// ---------- příkazy ----------
	[RelayCommand]
	private void SelectPlan(PlanOption option)
	{
		foreach (var p in Plans) p.IsSelected = p == option;
		SelectedPlan = option;
	}

	[RelayCommand]
	private async Task StartAsync()
	{
		if (SelectedPlan is null) return;
		try
		{
			DateTimeOffset? start = StartedEarlier ? DateTimeInput.Combine(StartDate, StartTime) : null;
			await _fasts.StartAsync(SelectedPlan.ToPlan(CustomHours), start, NewNote);
			NewNote = null;
			await LoadAsync();
		}
		catch (FastValidationException ex)
		{
			await _dialogs.AlertAsync(AppResources.Timer_CannotStartTitle, ex.Message);
		}
	}

	[RelayCommand]
	private async Task EndAsync()
	{
		if (ActiveFast is not { } f) return;
		var now = _clock.UtcNow;
		var message = f.Elapsed(now) >= f.Target
			? string.Format(AppResources.Timer_EndCongrats, Format.Duration(f.Elapsed(now)))
			: string.Format(AppResources.Timer_EndEarly, Format.Duration(f.Remaining(now)));
		if (!await _dialogs.ConfirmAsync(AppResources.Timer_EndFast, message, AppResources.Timer_EndConfirm, AppResources.Timer_KeepGoing))
			return;
		try
		{
			await _fasts.EndAsync(f.Id);
			await LoadAsync();
		}
		catch (FastValidationException ex)
		{
			await _dialogs.AlertAsync(AppResources.Common_Error, ex.Message);
		}
	}

	[RelayCommand]
	private Task EditAsync() => ActiveFast is { } f ? _nav.GoToEditAsync(f.Id) : Task.CompletedTask;

	[RelayCommand]
	private Task OpenStagesAsync() => _nav.GoToStagesAsync();
}
