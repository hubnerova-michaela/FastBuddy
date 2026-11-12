using System.Globalization;
using FastBuddy.Core.Localization;

namespace FastBuddy.App.Services;

public interface ILocalizationService
{
    /// <summary>Volba uživatele (výchozí: podle telefonu).</summary>
    AppLanguage Preference { get; }

    /// <summary>Jazyk telefonu zjištěný při startu.</summary>
    CultureInfo DeviceCulture { get; }

    /// <summary>Kultura, ve které aplikace právě běží.</summary>
    CultureInfo Culture { get; }

    /// <summary>Vyvolá se po změně jazyka (UI se znovu vytvoří, ViewModely přepočítají texty).</summary>
    event EventHandler? LanguageChanged;

    void SetLanguage(AppLanguage language);
}

/// <summary>
/// Nastavuje CultureInfo pro celou aplikaci. Texty se pak čtou z *.resx podle CurrentUICulture,
/// data a čísla se formátují podle CurrentCulture. Volba se ukládá do Preferences.
/// </summary>
public sealed class LocalizationService : ILocalizationService
{
    private const string PreferenceKey = "app_language";
    private readonly IPreferences _preferences;

    public LocalizationService(IPreferences preferences)
    {
        _preferences = preferences;
        DeviceCulture = DetectDeviceCulture();
        Preference = (AppLanguage)_preferences.Get(PreferenceKey, (int)AppLanguage.System);
        Culture = Apply(LanguageResolver.Resolve(Preference, DeviceCulture));
    }

    public AppLanguage Preference { get; private set; }
    public CultureInfo DeviceCulture { get; }
    public CultureInfo Culture { get; private set; }
    public event EventHandler? LanguageChanged;

    public void SetLanguage(AppLanguage language)
    {
        if (language == Preference) return;
        Preference = language;
        _preferences.Set(PreferenceKey, (int)language);
        Culture = Apply(LanguageResolver.Resolve(language, DeviceCulture));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    private static CultureInfo Apply(CultureInfo culture)
    {
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        return culture;
    }

    private static CultureInfo DetectDeviceCulture()
    {
#if IOS
        // Jazyk, který iOS pro aplikaci vybral z CFBundleLocalizations (respektuje i volbu
        // „Jazyk“ u aplikace v Nastavení iOS). Region bereme z regionu telefonu.
        var language = Foundation.NSBundle.MainBundle.PreferredLocalizations.FirstOrDefault();
        var region = Foundation.NSLocale.CurrentLocale.CountryCode;
        if (!string.IsNullOrEmpty(language))
        {
            try { return new CultureInfo(string.IsNullOrEmpty(region) ? language : $"{language}-{region}"); }
            catch (CultureNotFoundException) { return new CultureInfo(language); }
        }
#endif
        return CultureInfo.CurrentUICulture;
    }
}
