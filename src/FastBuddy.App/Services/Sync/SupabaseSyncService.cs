using FastBuddy.App.Helpers;
using FastBuddy.Core.Sync;
using Microsoft.Extensions.Logging;

namespace FastBuddy.App.Services.Sync;

/// <summary>
/// Spouští synchronizaci se Supabase: po změně dat (s krátkým odložením, aby se víc změn
/// poslalo najednou), po přihlášení, při startu/návratu do aplikace a po obnovení internetu.
/// Bez internetu se nic neděje – data zůstávají v telefonu a odejdou později.
/// </summary>
public sealed class SupabaseSyncService : ISyncService
{
	private static readonly TimeSpan Debounce = TimeSpan.FromSeconds(1.5);

	// SyncEngine potřebuje FastService, který potřebuje ISyncService → engine bereme až při prvním použití.
	private readonly IServiceProvider _services;
	private readonly ILogger<SupabaseSyncService> _log;
	private readonly SemaphoreSlim _gate = new(1, 1);
	private readonly Lock _lock = new();
	private CancellationTokenSource? _pending;
	private SyncStatus _status = SyncStatus.Idle;

	public SupabaseSyncService(IServiceProvider services, ILogger<SupabaseSyncService> log)
	{
		_services = services;
		_log = log;
		Connectivity.Current.ConnectivityChanged += (_, e) =>
		{
			if (e.NetworkAccess == NetworkAccess.Internet) RequestSync();
		};
	}

	public SyncStatus Status => _status;
	public event EventHandler<SyncStatus>? StatusChanged;

	public void RequestSync()
	{
		CancellationTokenSource cts;
		lock (_lock)
		{
			_pending?.Cancel();
			_pending = cts = new CancellationTokenSource();
		}
		_ = RunLaterAsync(cts.Token);
	}

	private async Task RunLaterAsync(CancellationToken token)
	{
		try { await Task.Delay(Debounce, token); }
		catch (OperationCanceledException) { return; }
		await SyncNowAsync();
	}

	public async Task SyncNowAsync(CancellationToken ct = default)
	{
		if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
		{
			SetStatus(SyncStatus.Offline);
			return;
		}

		await _gate.WaitAsync(ct);
		try
		{
			SetStatus(SyncStatus.Syncing);
			var result = await _services.GetRequiredService<SyncEngine>().SyncAsync(ct);
			DebugLog.Write("sync", result.Skipped ? "skipped (signed out)" : $"pushed {result.Pushed}, pulled {result.Pulled}");
			SetStatus(result.Skipped ? SyncStatus.Disabled : SyncStatus.Idle);
		}
		catch (Exception ex) when (ex is HttpRequestException || ex.InnerException is HttpRequestException)
		{
			_log.LogInformation(ex, "Sync failed: offline");
			DebugLog.Write("sync", $"offline: {ex.Message}");
			SetStatus(SyncStatus.Offline);
		}
		catch (Exception ex)
		{
			_log.LogWarning(ex, "Sync failed");
			DebugLog.Write("sync", $"{ex.GetType().Name}: {ex.Message}");
			SetStatus(SyncStatus.Error); // Pending záznamy zůstanou a zkusí se příště
		}
		finally { _gate.Release(); }
	}

	private void SetStatus(SyncStatus status)
	{
		if (_status == status) return;
		_status = status;
		StatusChanged?.Invoke(this, status);
	}
}
