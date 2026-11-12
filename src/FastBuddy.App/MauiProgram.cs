using System.Globalization;
using FastBuddy.App.Services;
using FastBuddy.App.ViewModels;
using FastBuddy.App.Views;
using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Services;
using FastBuddy.Core.Sync;
using FastBuddy.Data;
using Microsoft.Extensions.Logging;

namespace FastBuddy.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var cz = new CultureInfo("cs-CZ");
		CultureInfo.DefaultThreadCurrentCulture = cz;
		CultureInfo.DefaultThreadCurrentUICulture = cz;

		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		var s = builder.Services;

		// --- data (lokální SQLite = zdroj pravdy) ---
		s.AddSingleton(_ => new AppDatabase(Path.Combine(FileSystem.AppDataDirectory, "fastbuddy.db3")));
		s.AddSingleton<IFastRepository, SqliteFastRepository>();
		s.AddSingleton<IClock, SystemClock>();
		// Jednorázové malé čtení z DB při prvním použití. Task.Run = bez SynchronizationContextu UI vlákna,
		// jinak by blokující čekání na hlavním vlákně způsobilo deadlock.
		s.AddSingleton<ICurrentUser>(sp =>
		{
			var db = sp.GetRequiredService<AppDatabase>();
			return Task.Run(() => LocalUser.LoadOrCreateAsync(db)).GetAwaiter().GetResult();
		});

		// --- synchronizace: zatím vypnutá; později SupabaseSyncService + SupabaseAuth + FriendsService ---
		s.AddSingleton<ISyncService, NoOpSyncService>();

		// --- doména ---
		s.AddSingleton<FastService>();

		// --- UI služby ---
		s.AddSingleton<IDialogService, DialogService>();
		s.AddSingleton<INavigationService, ShellNavigationService>();

		// --- ViewModely a stránky ---
		s.AddSingleton<TimerViewModel>();
		s.AddSingleton<HistoryViewModel>();
		s.AddSingleton<StatsViewModel>();
		s.AddTransient<EditFastViewModel>();
		s.AddSingleton<StagesViewModel>();

		s.AddSingleton<TimerPage>();
		s.AddSingleton<HistoryPage>();
		s.AddSingleton<StatsPage>();
		s.AddTransient<EditFastPage>();
		s.AddTransient<StagesPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
