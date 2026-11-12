using FastBuddy.Core.Resources;

namespace FastBuddy.Core.Models;

/// <summary>
/// Orientační fáze půstu. Časy jsou průměrné a liší se podle člověka,
/// posledního jídla, pohybu a toho, jak je tělo na půst zvyklé.
/// Texty jsou v Resources/CoreStrings*.resx pod klíči Stage_{Key}_Name/Description/Tip
/// a čtou se podle aktuálního jazyka (CultureInfo.CurrentUICulture).
/// </summary>
public sealed record FastStage(int Index, string Key, string Emoji, double StartHours, double? EndHours)
{
    public string Name => Text("Name");
    public string Description => Text("Description");
    public string Tip => Text("Tip");

    public TimeSpan Start => TimeSpan.FromHours(StartHours);
    public TimeSpan? End => EndHours is { } h ? TimeSpan.FromHours(h) : null;

    public string RangeText => EndHours is { } end ? $"{StartHours:0}–{end:0} h" : $"{StartHours:0}+ h";

    /// <summary>Postup uvnitř fáze 0..1 (poslední, otevřená fáze vrací 1).</summary>
    public double ProgressAt(TimeSpan elapsed)
    {
        if (End is not { } end) return elapsed >= Start ? 1 : 0;
        var p = (elapsed - Start) / (end - Start);
        return Math.Clamp(p, 0, 1);
    }

    private string Text(string part) =>
        CoreStrings.ResourceManager.GetString($"Stage_{Key}_{part}", CoreStrings.Culture)
        ?? throw new InvalidOperationException($"Missing resource Stage_{Key}_{part}");
}

public static class FastStages
{
    public static IReadOnlyList<FastStage> All { get; } =
    [
        new(0, "Digestion", "🍽️", 0, 4),
        new(1, "SugarDrop", "📉", 4, 8),
        new(2, "Transition", "🔄", 8, 12),
        new(3, "FatBurning", "🔥", 12, 18),
        new(4, "Ketosis", "⚡", 18, 24),
        new(5, "Autophagy", "🧹", 24, 48),
        new(6, "DeepKetosis", "💪", 48, 72),
        new(7, "Extended", "🩺", 72, null),
    ];

    /// <summary>Fáze, ve které je půst po uplynulé době.</summary>
    public static FastStage Current(TimeSpan elapsed)
    {
        for (var i = All.Count - 1; i >= 0; i--)
            if (elapsed >= All[i].Start)
                return All[i];
        return All[0];
    }

    public static FastStage? Next(FastStage stage) =>
        stage.Index + 1 < All.Count ? All[stage.Index + 1] : null;

    /// <summary>Kolik zbývá do další fáze (null v poslední fázi).</summary>
    public static TimeSpan? UntilNext(TimeSpan elapsed) =>
        Next(Current(elapsed)) is { } next ? next.Start - elapsed : null;

    public static string SafetyNote => CoreStrings.Stages_SafetyNote;
}
