using System.Globalization;
using FastBuddy.App.Resources.Localization;

namespace FastBuddy.App.Helpers;

/// <summary>Formátování časů a počtů podle aktuálního jazyka (formáty a tvary slov jsou v AppResources).</summary>
public static class Format
{
	/// <summary>„16:05:09“ – hodiny mohou přesáhnout 24.</summary>
	public static string Clock(TimeSpan t)
	{
		if (t < TimeSpan.Zero) t = TimeSpan.Zero;
		return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
	}

	/// <summary>„16 h 5 min“ (zkratky h/min jsou stejné v češtině i angličtině)</summary>
	public static string Duration(TimeSpan t)
	{
		if (t < TimeSpan.Zero) t = TimeSpan.Zero;
		var h = (int)t.TotalHours;
		return h == 0 ? $"{t.Minutes} min" : t.Minutes == 0 ? $"{h} h" : $"{h} h {t.Minutes} min";
	}

	public static string LocalDateTime(DateTimeOffset t) =>
		t.ToLocalTime().ToString(AppResources.Format_DayDateTime, CultureInfo.CurrentCulture);

	public static string LocalTime(DateTimeOffset t) =>
		t.ToLocalTime().ToString(AppResources.Format_Time, CultureInfo.CurrentCulture);

	public static string LongDate(DateTimeOffset t) =>
		t.ToLocalTime().ToString(AppResources.Format_LongDate, CultureInfo.CurrentCulture);

	/// <summary>„6:40 – 11:40“ ve stejný den, jinak „22:00 – út 10. 11. 14:00“.</summary>
	public static string LocalRange(DateTimeOffset start, DateTimeOffset end) =>
		start.ToLocalTime().Date == end.ToLocalTime().Date
			? $"{LocalTime(start)} – {LocalTime(end)}"
			: $"{LocalTime(start)} – {LocalDateTime(end)}";

	public static string Days(int n) =>
		Plural(n, AppResources.Plural_Days_One, AppResources.Plural_Days_Few, AppResources.Plural_Days_Many);

	public static string Fasts(int n) =>
		Plural(n, AppResources.Plural_Fasts_One, AppResources.Plural_Fasts_Few, AppResources.Plural_Fasts_Many);

	/// <summary>
	/// Tvar podle počtu. Pravidlo češtiny (1 / 2–4 / 5+) funguje i pro angličtinu,
	/// protože tam mají tvary „few“ a „many“ stejný text.
	/// </summary>
	private static string Plural(int n, string one, string few, string many)
	{
		var pattern = n == 1 ? one : n is >= 2 and <= 4 ? few : many;
		return string.Format(CultureInfo.CurrentCulture, pattern, n);
	}
}
