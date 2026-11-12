using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FastBuddy.App.Resources.Localization;
using FastBuddy.App.Services;
using FastBuddy.Core.Localization;

namespace FastBuddy.App.ViewModels;

public sealed partial class LanguageOption(AppLanguage language, string label) : ObservableObject
{
	public AppLanguage Language { get; } = language;
	public string Label { get; } = label;

	[ObservableProperty]
	public partial bool IsSelected { get; set; }
}

public sealed partial class SettingsViewModel : ObservableObject
{
	// Názvy jazyků se záměrně nepřekládají – každý jazyk je uvedený svým vlastním jménem.
	private const string CzechName = "Čeština";
	private const string EnglishName = "English";

	private readonly ILocalizationService _localization;

	public SettingsViewModel(ILocalizationService localization)
	{
		_localization = localization;
		Languages = new ObservableCollection<LanguageOption>(CreateOptions());
	}

	public ObservableCollection<LanguageOption> Languages { get; }

	public string VersionText => string.Format(AppResources.Settings_Version, AppInfo.Current.VersionString);

	/// <summary>Volá stránka při zobrazení – po změně jazyka je potřeba nový popisek „Podle telefonu (…)“.</summary>
	public void Refresh()
	{
		Languages.Clear();
		foreach (var option in CreateOptions()) Languages.Add(option);
		OnPropertyChanged(nameof(VersionText));
	}

	[RelayCommand]
	private void SelectLanguage(LanguageOption option)
	{
		foreach (var o in Languages) o.IsSelected = o == option;
		_localization.SetLanguage(option.Language); // vyvolá znovuvytvoření UI v novém jazyce
	}

	private IEnumerable<LanguageOption> CreateOptions()
	{
		var deviceLanguage = LanguageResolver.Resolve(AppLanguage.System, _localization.DeviceCulture)
			.TwoLetterISOLanguageName == "cs" ? CzechName : EnglishName;
		var options = new[]
		{
			new LanguageOption(AppLanguage.System, string.Format(AppResources.Settings_LanguageSystem, deviceLanguage)),
			new LanguageOption(AppLanguage.Czech, CzechName),
			new LanguageOption(AppLanguage.English, EnglishName),
		};
		foreach (var o in options) o.IsSelected = o.Language == _localization.Preference;
		return options;
	}
}
