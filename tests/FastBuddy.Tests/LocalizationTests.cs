using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using FastBuddy.Core.Models;
using FastBuddy.Core.Services;

namespace FastBuddy.Tests;

/// <summary>Dočasně přepne jazyk aktuálního vlákna (UI i formátování).</summary>
internal sealed class CultureScope : IDisposable
{
    private readonly CultureInfo _culture, _uiCulture;

    public CultureScope(string name)
    {
        _culture = CultureInfo.CurrentCulture;
        _uiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(name);
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
    }
}

public partial class LocalizationTests
{
    [Theory]
    [InlineData("cs-CZ", "Už jeden půst běží. Nejdřív ho ukonči.")]
    [InlineData("en-US", "A fast is already running. End it first.")]
    public async Task Validation_messages_are_localized(string culture, string expected)
    {
        await using var t = new TestDb();
        var svc = t.Service();
        await svc.StartAsync(FastPlan.SixteenEight);

        using var _ = new CultureScope(culture);
        var ex = await Assert.ThrowsAsync<FastValidationException>(() => svc.StartAsync(FastPlan.SixteenEight));
        Assert.Equal(expected, ex.Message);
    }

    /// <summary>
    /// Každý *.resx (angličtina) musí mít *.cs.resx se stejnými klíči, neprázdnými hodnotami
    /// a stejnými zástupnými znaky {0}, {1}… – jinak by v jednom jazyce chyběl text nebo spadl string.Format.
    /// </summary>
    [Fact]
    public void Resx_files_have_matching_czech_translations()
    {
        var neutral = Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src"), "*.resx", SearchOption.AllDirectories)
            .Where(f => !f.Contains("/obj/") && !f.EndsWith(".cs.resx"))
            .ToList();
        Assert.NotEmpty(neutral);

        var problems = new List<string>();
        foreach (var en in neutral)
        {
            var cs = en[..^".resx".Length] + ".cs.resx";
            if (!File.Exists(cs)) { problems.Add($"{Path.GetFileName(en)}: missing .cs.resx"); continue; }

            var enMap = Load(en);
            var csMap = Load(cs);
            foreach (var key in enMap.Keys.Except(csMap.Keys)) problems.Add($"{Path.GetFileName(cs)}: missing '{key}'");
            foreach (var key in csMap.Keys.Except(enMap.Keys)) problems.Add($"{Path.GetFileName(en)}: missing '{key}'");
            foreach (var key in enMap.Keys.Intersect(csMap.Keys))
            {
                if (string.IsNullOrWhiteSpace(enMap[key]) || string.IsNullOrWhiteSpace(csMap[key]))
                    problems.Add($"{key}: empty value");
                if (!Placeholders(enMap[key]).SetEquals(Placeholders(csMap[key])))
                    problems.Add($"{key}: placeholders differ ('{enMap[key]}' vs '{csMap[key]}')");
            }
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    private static Dictionary<string, string> Load(string path) =>
        XDocument.Load(path).Root!.Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? "");

    private static HashSet<string> Placeholders(string s) =>
        PlaceholderRegex().Matches(s).Select(m => m.Groups[1].Value).ToHashSet();

    [GeneratedRegex(@"\{(\d+)[^}]*\}")]
    private static partial Regex PlaceholderRegex();

    private static string RepoRoot([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", ".."));
}
