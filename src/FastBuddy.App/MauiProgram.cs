using FastBuddy.App.Services;
using FastBuddy.App.ViewModels;
using FastBuddy.App.Views;
using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Services;
using FastBuddy.Core.Sync;
using FastBuddy.Data;
using Microsoft.Extensions.Logging;
using Plugin.LocalNotification;

namespace FastBuddy.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseLocalNotification()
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
		s.AddSingleton(Preferences.Default);
		s.AddSingleton<ILocalizationService, LocalizationService>();
		s.AddSingleton<IThemeService, ThemeService>();
		s.AddSingleton<IFastNotifications, FastNotifications>();
		s.AddSingleton<IDialogService, DialogService>();
		s.AddSingleton<INavigationService, ShellNavigationService>();

		// --- ViewModely a stránky ---
		s.AddSingleton<TimerViewModel>();
		s.AddSingleton<HistoryViewModel>();
		s.AddSingleton<StatsViewModel>();
		s.AddTransient<EditFastViewModel>();
		s.AddSingleton<StagesViewModel>();
		s.AddSingleton<SettingsViewModel>();

		// Stránky jsou transient: po změně jazyka se Shell vytvoří znovu a stránky s novými texty.
		s.AddTransient<TimerPage>();
		s.AddTransient<HistoryPage>();
		s.AddTransient<StatsPage>();
		s.AddTransient<EditFastPage>();
		s.AddTransient<StagesPage>();
		s.AddTransient<SettingsPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		var app = builder.Build();
		// Nastaví jazyk (podle telefonu nebo volby uživatele) dřív, než se vytvoří první stránka.
		app.Services.GetRequiredService<ILocalizationService>();
		return app;
	}
}
