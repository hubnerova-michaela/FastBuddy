namespace FastBuddy.App.Services;

public interface INavigationService
{
	Task GoToEditAsync(Guid fastId);
	Task GoBackAsync();
}

public sealed class ShellNavigationService : INavigationService
{
	public const string EditRoute = "edit";

	public Task GoToEditAsync(Guid fastId) =>
		Shell.Current.GoToAsync(EditRoute, new Dictionary<string, object> { ["id"] = fastId });

	public Task GoBackAsync() => Shell.Current.GoToAsync("..");
}
