namespace FastBuddy.App.Services;

/// <summary>Vzhled zvolený uživatelem. <see cref="System"/> = podle nastavení telefonu.</summary>
public enum ThemeChoice
{
	System = 0,
	Light = 1,
	Dark = 2,
}

public interface IThemeService
{
	ThemeChoice Choice { get; }
	void SetTheme(ThemeChoice choice);

	/// <summary>Nastaví uložený vzhled na aplikaci – volá se při startu.</summary>
	void Apply();
}

/// <summary>
/// Přepínání světlého/tmavého režimu přes Application.UserAppTheme. Všechny barvy jsou
/// v AppThemeBinding (Colors.xaml + Styles.xaml), takže se UI přebarví okamžitě, bez znovuvytvoření stránek.
/// </summary>
public sealed class ThemeService(IPreferences preferences) : IThemeService
{
	private const string PreferenceKey = "app_theme";

	public ThemeChoice Choice { get; private set; } = (ThemeChoice)preferences.Get(PreferenceKey, (int)ThemeChoice.System);

	public void SetTheme(ThemeChoice choice)
	{
		Choice = choice;
		preferences.Set(PreferenceKey, (int)choice);
		Apply();
	}

	public void Apply()
	{
		if (Application.Current is not { } app) return;
		app.UserAppTheme = Choice switch
		{
			ThemeChoice.Light => AppTheme.Light,
			ThemeChoice.Dark => AppTheme.Dark,
			_ => AppTheme.Unspecified,
		};
	}
}
