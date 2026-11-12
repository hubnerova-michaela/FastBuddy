using System.Globalization;

namespace FastBuddy.Core.Localization;

/// <summary>Jazyk zvolený uživatelem. <see cref="System"/> = podle jazyka telefonu.</summary>
public enum AppLanguage
{
    System = 0,
    Czech = 1,
    English = 2,
}

public static class LanguageResolver
{
    public static readonly CultureInfo Czech = CultureInfo.GetCultureInfo("cs-CZ");
    public static readonly CultureInfo DefaultEnglish = CultureInfo.GetCultureInfo("en-US");

    /// <summary>
    /// Kultura, ve které aplikace poběží. Podporujeme češtinu a angličtinu:
    /// telefon v češtině nebo slovenštině → čeština, cokoli jiného → angličtina.
    /// U angličtiny zachováme regionální variantu telefonu (en-GB, en-AU…), jinak en-US.
    /// </summary>
    public static CultureInfo Resolve(AppLanguage preference, CultureInfo device) => preference switch
    {
        AppLanguage.Czech => Czech,
        AppLanguage.English => EnglishFor(device),
        _ => device.TwoLetterISOLanguageName is "cs" or "sk" ? Czech : EnglishFor(device),
    };

    private static CultureInfo EnglishFor(CultureInfo device) =>
        device.TwoLetterISOLanguageName == "en" && !device.IsNeutralCulture ? device : DefaultEnglish;
}
