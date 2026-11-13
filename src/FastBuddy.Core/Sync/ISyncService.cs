namespace FastBuddy.Core.Sync;

public enum SyncStatus { Disabled, Idle, Syncing, Offline, Error }

/// <summary>
/// Synchronizace lokální DB se serverem. V aplikaci SupabaseSyncService (spouští
/// <see cref="SyncEngine"/>), v testech a bez serveru <see cref="NoOpSyncService"/>.
/// </summary>
public interface ISyncService
{
    SyncStatus Status { get; }
    event EventHandler<SyncStatus>? StatusChanged;

    /// <summary>Požádá o synchronizaci (debounce/odložení je věc implementace).</summary>
    void RequestSync();
    Task SyncNowAsync(CancellationToken ct = default);
}

public sealed class NoOpSyncService : ISyncService
{
    public SyncStatus Status => SyncStatus.Disabled;
    public event EventHandler<SyncStatus>? StatusChanged { add { } remove { } }
    public void RequestSync() { }
    public Task SyncNowAsync(CancellationToken ct = default) => Task.CompletedTask;
}
