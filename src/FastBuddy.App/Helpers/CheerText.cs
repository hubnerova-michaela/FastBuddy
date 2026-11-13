using FastBuddy.App.Resources.Localization;

namespace FastBuddy.App.Helpers;

/// <summary>Text k emoji povzbuzení v jazyce příjemce (posílá se jen emoji).</summary>
public static class CheerText
{
	public static string Phrase(string emoji) => emoji switch
	{
		"💪" => AppResources.Cheer_Strong,
		"🔥" => AppResources.Cheer_Fire,
		"👏" => AppResources.Cheer_Clap,
		"❤️" => AppResources.Cheer_Heart,
		"🎉" => AppResources.Cheer_Party,
		_ => "",
	};

	/// <summary>„💪 Vydrž!“ (neznámé emoji samotné).</summary>
	public static string Full(string emoji) => Phrase(emoji) is { Length: > 0 } p ? $"{emoji} {p}" : emoji;
}
