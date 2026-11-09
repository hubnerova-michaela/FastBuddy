using CommunityToolkit.Mvvm.ComponentModel;
using FastBuddy.Core.Models;

namespace FastBuddy.App.ViewModels;

/// <summary>Volba plánu v UI (předvolby + „Vlastní“).</summary>
public sealed partial class PlanOption(FastPlanType type, string name, string description) : ObservableObject
{
	public FastPlanType Type { get; } = type;
	public string Name { get; } = name;
	public string Description { get; } = description;

	[ObservableProperty]
	public partial bool IsSelected { get; set; }

	public static List<PlanOption> CreateAll() =>
	[
		new(FastPlanType.SixteenEight, "16:8", "16 h půst"),
		new(FastPlanType.EighteenSix, "18:6", "18 h půst"),
		new(FastPlanType.TwentyFour, "24 h", "celý den"),
		new(FastPlanType.Custom, "Vlastní", "nastav délku"),
	];

	public FastPlan ToPlan(double customHours) =>
		Type == FastPlanType.Custom ? FastPlan.Custom((int)Math.Round(customHours * 60)) : FastPlan.From(Type, 0);
}
