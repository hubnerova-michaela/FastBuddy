using System.Globalization;
using FastBuddy.Core.Localization;

namespace FastBuddy.Tests;

public class LanguageResolverTests
{
    [Theory]
    [InlineData(AppLanguage.System, "cs-CZ", "cs-CZ")]
    [InlineData(AppLanguage.System, "sk-SK", "cs-CZ")]
    [InlineData(AppLanguage.System, "en-GB", "en-GB")]
    [InlineData(AppLanguage.System, "en", "en-US")]
    [InlineData(AppLanguage.System, "de-DE", "en-US")]
    [InlineData(AppLanguage.Czech, "en-GB", "cs-CZ")]
    [InlineData(AppLanguage.English, "cs-CZ", "en-US")]
    [InlineData(AppLanguage.English, "en-AU", "en-AU")]
    public void Resolves_culture(AppLanguage preference, string device, string expected) =>
        Assert.Equal(expected, LanguageResolver.Resolve(preference, new CultureInfo(device)).Name);
}
