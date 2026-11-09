namespace FastBuddy.App.ViewModels;

internal static class DateTimeInput
{
	/// <summary>Složí lokální datum + čas z pickerů do DateTimeOffset.</summary>
	public static DateTimeOffset Combine(DateTime? date, TimeSpan? time)
	{
		var local = DateTime.SpecifyKind((date ?? DateTime.Today).Date + (time ?? TimeSpan.Zero), DateTimeKind.Local);
		return new DateTimeOffset(local);
	}

	public static (DateTime date, TimeSpan time) Split(DateTimeOffset t)
	{
		var local = t.ToLocalTime().DateTime;
		return (local.Date, new TimeSpan(local.Hour, local.Minute, 0));
	}
}
