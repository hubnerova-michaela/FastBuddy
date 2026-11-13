using Microsoft.Extensions.Logging;
using System.Text.Json;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;

namespace FastBuddy.App.Services.Account;

/// <summary>
/// Uloží přihlášení (access + refresh token) do zabezpečeného úložiště telefonu
/// (iOS Keychain / Android Keystore), aby se uživatel nemusel přihlašovat při každém spuštění.
/// </summary>
public sealed class SecureSessionStore(ILogger<SecureSessionStore> log) : IGotrueSessionPersistence<Session>
{
	private const string Key = "supabase_session";

	// Synchronní varianty volá knihovna; běží přes Task.Run, aby neblokovaly hlavní vlákno (deadlock).
	public void SaveSession(Session session) => Task.Run(() => SaveSessionAsync(session)).GetAwaiter().GetResult();
	public void DestroySession() => Task.Run(() => DestroySessionAsync()).GetAwaiter().GetResult();
	public Session? LoadSession() => Task.Run(() => LoadSessionAsync()).GetAwaiter().GetResult();

	public async Task SaveSessionAsync(Session session, CancellationToken ct = default)
	{
		try { await SecureStorage.Default.SetAsync(Key, JsonSerializer.Serialize(session)); }
		catch (Exception ex) { log.LogWarning(ex, "Saving session failed"); }
	}

	public Task DestroySessionAsync(CancellationToken ct = default)
	{
		SecureStorage.Default.Remove(Key);
		return Task.CompletedTask;
	}

	public async Task<Session?> LoadSessionAsync(CancellationToken ct = default)
	{
		try
		{
			var json = await SecureStorage.Default.GetAsync(Key);
			return json is null ? null : JsonSerializer.Deserialize<Session>(json);
		}
		catch (Exception ex)
		{
			log.LogWarning(ex, "Loading session failed");
			return null;
		}
	}
}
