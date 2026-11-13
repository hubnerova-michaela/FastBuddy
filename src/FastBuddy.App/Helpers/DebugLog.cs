namespace FastBuddy.App.Helpers;

/// <summary>
/// Diagnostický log jen pro Debug build: zapisuje do souboru debug.log v datech aplikace
/// (v simulátoru čitelné přes simctl). V Release se nic nezapisuje.
/// </summary>
public static class DebugLog
{
	[System.Diagnostics.Conditional("DEBUG")]
	public static void Write(string area, string message)
	{
		try
		{
			var line = $"{DateTime.Now:HH:mm:ss} [{area}] {message}{Environment.NewLine}";
			File.AppendAllText(Path.Combine(FileSystem.AppDataDirectory, "debug.log"), line);
			Console.WriteLine(line);
		}
		catch
		{
			// logování nesmí nic shodit
		}
	}
}
