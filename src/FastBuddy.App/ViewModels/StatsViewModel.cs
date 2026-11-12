using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FastBuddy.App.Helpers;
using FastBuddy.App.Services;
using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Services;

namespace FastBuddy.App.ViewModels;

/// <summary>Sloupec v grafu posledních 7 dní.</summary>
public sealed record DayBar(string DayLabel, double BarHeight, string HoursText, bool Completed);

public sealed partial class StatsViewModel : ObservableObject
{
	private const double ChartHeight = 120;

	private readonly FastService _fasts;
	private readonly IClock _clock;
	private bool _dirty = true;

	public StatsViewModel(FastService fasts, IClock clock, ILocalizationService localization)
	{
		_fasts = fasts;
		_clock = clock;
		_fasts.Changed += (_, _) => _dirty = true;
		localization.LanguageChanged += (_, _) => _dirty = true;
	}

	[ObservableProperty] public partial string CurrentStreak { get; set; } = "–";
	[ObservableProperty] public partial string LongestStreak { get; set; } = "–";
	[ObservableProperty] public partial string AverageDuration { get; set; } = "–";
	[ObservableProperty] public partial string LongestFast { get; set; } = "–";
	[ObservableProperty] public partial string SuccessRate { get; set; } = "–";
	[ObservableProperty] public partial string TotalTime { get; set; } = "–";
	[ObservableProperty] public partial string TotalFasts { get; set; } = "–";
	[ObservableProperty] public partial bool HasData { get; set; }

	public ObservableCollection<DayBar> LastWeek { get; } = [];

	public async Task OnAppearingAsync()
	{
		if (!_dirty) return;
		var now = _clock.UtcNow;
		var history = await _fasts.GetHistoryAsync();
		var s = StatsCalculator.Calculate(history, now, _clock.LocalZone);

		HasData = s.TotalFasts > 0;
		CurrentStreak = Format.Days(s.CurrentStreakDays);
		LongestStreak = Format.Days(s.LongestStreakDays);
		AverageDuration = Format.Duration(s.AverageDuration);
		LongestFast = Format.Duration(s.LongestFast);
		SuccessRate = $"{s.SuccessRate:P0}";
		TotalTime = $"{s.TotalFastingTime.TotalHours:0} h";
		TotalFasts = Format.Fasts(s.TotalFasts);

		// Posledních 7 dní: nejdelší půst ukončený v daný den (lokálně).
		var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, _clock.LocalZone).DateTime);
		var byDay = history
			.GroupBy(f => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(f.EndedAt!.Value, _clock.LocalZone).DateTime))
			.ToDictionary(g => g.Key, g => g.MaxBy(f => f.Elapsed(now))!);
		var maxHours = Math.Max(24, byDay.Values.Select(f => f.Elapsed(now).TotalHours).DefaultIfEmpty(0).Max());

		LastWeek.Clear();
		for (var i = 6; i >= 0; i--)
		{
			var day = today.AddDays(-i);
			byDay.TryGetValue(day, out var f);
			var hours = f?.Elapsed(now).TotalHours ?? 0;
			LastWeek.Add(new DayBar(
				day.ToString("ddd"),
				Math.Max(4, hours / maxHours * ChartHeight),
				hours > 0 ? $"{hours:0}" : "",
				f?.IsCompleted ?? false));
		}
		_dirty = false;
	}
}
