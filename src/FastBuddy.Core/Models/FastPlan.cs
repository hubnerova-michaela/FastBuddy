using FastBuddy.Core.Resources;

namespace FastBuddy.Core.Models;

/// <summary>Typ půstového plánu.</summary>
public enum FastPlanType
{
    SixteenEight = 0,
    EighteenSix = 1,
    TwentyFour = 2,
    Custom = 3,
}

/// <summary>Definice plánu – cílová délka půstu.</summary>
public sealed record FastPlan(FastPlanType Type, string Name, int TargetMinutes)
{
    public static readonly FastPlan SixteenEight = new(FastPlanType.SixteenEight, "16:8", 16 * 60);
    public static readonly FastPlan EighteenSix = new(FastPlanType.EighteenSix, "18:6", 18 * 60);
    public static readonly FastPlan TwentyFour = new(FastPlanType.TwentyFour, "24 h", 24 * 60);

    public static IReadOnlyList<FastPlan> Presets { get; } = [SixteenEight, EighteenSix, TwentyFour];

    public const int MinCustomMinutes = 60;
    public const int MaxCustomMinutes = 7 * 24 * 60;

    public static FastPlan Custom(int targetMinutes)
    {
        if (targetMinutes is < MinCustomMinutes or > MaxCustomMinutes)
            throw new ArgumentOutOfRangeException(nameof(targetMinutes), CoreStrings.Plan_CustomOutOfRange);
        return new(FastPlanType.Custom, FormatHours(targetMinutes), targetMinutes);
    }

    public static FastPlan From(FastPlanType type, int targetMinutes) => type switch
    {
        FastPlanType.SixteenEight => SixteenEight,
        FastPlanType.EighteenSix => EighteenSix,
        FastPlanType.TwentyFour => TwentyFour,
        _ => Custom(targetMinutes),
    };

    public TimeSpan Target => TimeSpan.FromMinutes(TargetMinutes);

    private static string FormatHours(int minutes) =>
        minutes % 60 == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {minutes % 60} min";
}
