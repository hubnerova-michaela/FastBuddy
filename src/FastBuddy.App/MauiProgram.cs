using FastBuddy.App.Services;
using FastBuddy.App.Services.Account;
using FastBuddy.App.Services.Friends;
using FastBuddy.App.Services.Sync;
using FastBuddy.App.ViewModels;
using FastBuddy.App.Views;
using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Friends;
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
		s.AddSingleton(sp =>
		{
			var db = sp.GetRequiredService<AppDatabase>();
			return Task.Run(() => LocalUser.LoadOrCreateAsync(db)).GetAwaiter().GetResult();
		});

		// --- účet (Supabase Auth) ---
		s.AddSingleton<SecureSessionStore>();
		s.AddSingleton(sp => new Supabase.Client(SupabaseConfig.Url, SupabaseConfig.PublishableKey, new Supabase.SupabaseOptions
		{
			AutoRefreshToken = true,
			AutoConnectRealtime = false,
			SessionHandler = sp.GetRequiredService<SecureSessionStore>(),
		}));
		s.AddSingleton<IAccountService, AccountService>();
		// Doména pracuje s účtem, pokud je přihlášen, jinak s lokálním id zařízení.
		s.AddSingleton<ICurrentUser, AppUser>();
		s.AddSingleton<SignOutBackup>();

		// --- synchronizace se Supabase (offline-first: SQLite zůstává zdrojem pravdy) ---
		s.AddSingleton<IKeyValueStore>(sp => sp.GetRequiredService<AppDatabase>());
		s.AddSingleton<IRemoteFastStore, SupabaseFastStore>();
		s.AddSingleton<SyncEngine>();
		s.AddSingleton<ISyncService, SupabaseSyncService>();
		s.AddSingleton<IFriendsService, SupabaseFriendsService>();
		s.AddSingleton<CheerAlerts>();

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
		s.AddTransient<SignInViewModel>();
		s.AddSingleton<StagesViewModel>();
		s.AddSingleton<SettingsViewModel>();
		s.AddSingleton<FriendsViewModel>();
		s.AddTransient<WelcomeViewModel>();

		// Stránky jsou transient: po změně jazyka se Shell vytvoří znovu a stránky s novými texty.
		s.AddTransient<TimerPage>();
		s.AddTransient<HistoryPage>();
		s.AddTransient<StatsPage>();
		s.AddTransient<FriendsPage>();
		s.AddTransient<WelcomePage>();
		s.AddTransient<EditFastPage>();
		s.AddTransient<SignInPage>();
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
