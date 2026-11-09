using System.Globalization;

namespace FastBuddy.App.Helpers;

public static class Format
{
	/// <summary>„16:05:09“ – hodiny mohou přesáhnout 24.</summary>
	public static string Clock(TimeSpan t)
	{
		if (t < TimeSpan.Zero) t = TimeSpan.Zero;
		return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
	}

	/// <summary>„16 h 5 min“</summary>
	public static string Duration(TimeSpan t)
	{
		if (t < TimeSpan.Zero) t = TimeSpan.Zero;
		var h = (int)t.TotalHours;
		return h == 0 ? $"{t.Minutes} min" : t.Minutes == 0 ? $"{h} h" : $"{h} h {t.Minutes} min";
	}

	public static string LocalDateTime(DateTimeOffset t) =>
		t.ToLocalTime().ToString("ddd d. M. H:mm", CultureInfo.CurrentCulture);

	public static string LocalTime(DateTimeOffset t) =>
		t.ToLocalTime().ToString("H:mm", CultureInfo.CurrentCulture);

	/// <summary>„6:40 – 11:40“ ve stejný den, jinak „22:00 – út 10. 11. 14:00“.</summary>
	public static string LocalRange(DateTimeOffset start, DateTimeOffset end) =>
		start.ToLocalTime().Date == end.ToLocalTime().Date
			? $"{LocalTime(start)} – {LocalTime(end)}"
			: $"{LocalTime(start)} – {LocalDateTime(end)}";

	public static string Days(int n) => n switch
	{
		1 => "1 den",
		>= 2 and <= 4 => $"{n} dny",
		_ => $"{n} dní",
	};

	public static string Fasts(int n) => n switch
	{
		1 => "1 půst",
		>= 2 and <= 4 => $"{n} půsty",
		_ => $"{n} půstů",
	};
}
