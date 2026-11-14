namespace FastBuddy.App.Services;

public interface INavigationService
{
	Task GoToEditAsync(Guid fastId);
	Task GoToStagesAsync();
	Task GoToSignInAsync();
	Task GoBackAsync();
}

public sealed class ShellNavigationService : INavigationService
{
	public const string EditRoute = "edit";
	public const string StagesRoute = "stages";
	public const string SignInRoute = "signin";
	/// <summary>Stejná stránka jako přihlášení, jen s textem pro založení účtu.</summary>
	public const string RegisterRoute = "signin?mode=register";

	public Task GoToSignInAsync() => Shell.Current.GoToAsync(SignInRoute);

	public Task GoToStagesAsync() => Shell.Current.GoToAsync(StagesRoute);

	public Task GoToEditAsync(Guid fastId) =>
		Shell.Current.GoToAsync(EditRoute, new Dictionary<string, object> { ["id"] = fastId });

	public Task GoBackAsync() => Shell.Current.GoToAsync("..");
}
