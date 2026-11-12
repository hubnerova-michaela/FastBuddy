using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FastBuddy.App.Helpers;
using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Models;
using FastBuddy.Core.Services;

namespace FastBuddy.App.ViewModels;

public enum StageState { None, Done, Current, Upcoming }

/// <summary>Jedna fáze v přehledu; stav se aktualizuje za běhu.</summary>
public sealed partial class StageItem(FastStage stage) : ObservableObject
{
	public FastStage Stage { get; } = stage;
	public string Emoji => Stage.Emoji;
	public string Name => Stage.Name;
	public string RangeText => Stage.RangeText;
	public string Description => Stage.Description;
	public string Tip => Stage.Tip;

	[ObservableProperty, NotifyPropertyChangedFor(nameof(IsCurrent), nameof(IsDone), nameof(CardOpacity))]
	public partial StageState State { get; set; }

	[ObservableProperty] public partial string StatusText { get; set; } = "";
	[ObservableProperty] public partial double Progress { get; set; }

	public bool IsCurrent => State == StageState.Current;
	public bool IsDone => State == StageState.Done;
	public double CardOpacity => State == StageState.Upcoming ? 0.75 : 1;
}

public sealed partial class StagesViewModel : ObservableObject
{
	private readonly FastService _fasts;
	private readonly IClock _clock;
	private IDispatcherTimer? _timer;
	private Fast? _active;

	public StagesViewModel(FastService fasts, IClock clock)
	{
		_fasts = fasts;
		_clock = clock;
		Stages = new ObservableCollection<StageItem>(FastStages.All.Select(s => new StageItem(s)));
	}

	public ObservableCollection<StageItem> Stages { get; }
	public string SafetyNote => FastStages.SafetyNote;

	[ObservableProperty] public partial string HeaderText { get; set; } = "";
	[ObservableProperty] public partial string SubheaderText { get; set; } = "";

	/// <summary>Index aktuální fáze (−1, když žádný půst neběží) – stránka na ni odroluje.</summary>
	public int CurrentIndex { get; private set; } = -1;

	public async Task OnAppearingAsync()
	{
		_active = await _fasts.GetActiveAsync();
		Update();
		_timer ??= CreateTimer();
		_timer.Start();
	}

	public void OnDisappearing() => _timer?.Stop();

	private IDispatcherTimer CreateTimer()
	{
		var t = Application.Current!.Dispatcher.CreateTimer();
		t.Interval = TimeSpan.FromSeconds(30);
		t.Tick += (_, _) => Update();
		return t;
	}

	private void Update()
	{
		if (_active is null)
		{
			CurrentIndex = -1;
			HeaderText = "Fáze půstu";
			SubheaderText = "Zatím neběží žádný půst. Až začneš, uvidíš tady, ve které fázi právě jsi.";
			foreach (var item in Stages)
			{
				item.State = StageState.None;
				item.StatusText = "";
				item.Progress = 0;
			}
			return;
		}

		var elapsed = _active.Elapsed(_clock.UtcNow);
		var current = FastStages.Current(elapsed);
		CurrentIndex = current.Index;
		HeaderText = $"Postíš se {Format.Duration(elapsed)}";
		SubheaderText = $"Právě jsi ve fázi {current.Emoji} {current.Name}.";

		foreach (var item in Stages)
		{
			var s = item.Stage;
			if (s.Index < current.Index)
			{
				item.State = StageState.Done;
				item.StatusText = "Za tebou ✓";
				item.Progress = 1;
			}
			else if (s.Index == current.Index)
			{
				item.State = StageState.Current;
				item.Progress = s.ProgressAt(elapsed);
				item.StatusText = s.End is { } end
					? $"Právě teď · do další fáze {Format.Duration(end - elapsed)}"
					: "Právě teď";
			}
			else
			{
				item.State = StageState.Upcoming;
				item.Progress = 0;
				item.StatusText = $"Za {Format.Duration(s.Start - elapsed)}";
			}
		}
	}
}
