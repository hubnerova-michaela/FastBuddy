using CommunityToolkit.Mvvm.ComponentModel;
using FastBuddy.App.Resources.Localization;
using FastBuddy.Core.Models;

namespace FastBuddy.App.ViewModels;

/// <summary>Volba plánu v UI (předvolby + „Vlastní“). Texty se čtou v aktuálním jazyce.</summary>
public sealed partial class PlanOption(FastPlanType type) : ObservableObject
{
	public FastPlanType Type { get; } = type;

	public string Name => Type switch
	{
		FastPlanType.Custom => AppResources.Plan_Custom_Name,
		_ => FastPlan.From(Type, 0).Name,
	};

	public string Description => Type switch
	{
		FastPlanType.SixteenEight => AppResources.Plan_16_8_Desc,
		FastPlanType.EighteenSix => AppResources.Plan_18_6_Desc,
		FastPlanType.TwentyFour => AppResources.Plan_24_Desc,
		_ => AppResources.Plan_Custom_Desc,
	};

	[ObservableProperty]
	public partial bool IsSelected { get; set; }

	public static List<PlanOption> CreateAll() =>
		[new(FastPlanType.SixteenEight), new(FastPlanType.EighteenSix), new(FastPlanType.TwentyFour), new(FastPlanType.Custom)];

	public FastPlan ToPlan(double customHours) =>
		Type == FastPlanType.Custom ? FastPlan.Custom((int)Math.Round(customHours * 60)) : FastPlan.From(Type, 0);
}
