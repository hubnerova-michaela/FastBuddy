using FastBuddy.Core.Models;

namespace FastBuddy.Core.Abstractions;

/// <summary>
/// Lokální úložiště půstů (jediný zdroj pravdy pro UI – offline-first).
/// Sync engine čte <see cref="GetPendingSyncAsync"/> a zapisuje přes <see cref="UpsertFromRemoteAsync"/>.
/// </summary>
public interface IFastRepository
{
    Task<Fast?> GetAsync(Guid id);
    Task<Fast?> GetActiveAsync(string ownerId);
    /// <summary>Ukončené, nesmazané půsty, od nejnovějšího.</summary>
    Task<IReadOnlyList<Fast>> GetHistoryAsync(string ownerId, int? limit = null);
    Task InsertAsync(Fast fast);
    Task UpdateAsync(Fast fast);
    /// <summary>Fyzické odstranění jednoho záznamu (SQL DELETE).</summary>
    Task PurgeAsync(Guid id);

    /// <summary>
    /// Fyzicky odstraní smazané záznamy vlastníka, o jejichž smazání už server ví
    /// (IsDeleted + Synced). Vrací počet odstraněných řádků.
    /// </summary>
    Task<int> PurgeSyncedTombstonesAsync(string ownerId);

    // --- pro synchronizaci ---
    Task<IReadOnlyList<Fast>> GetPendingSyncAsync();
    Task MarkSyncedAsync(Guid id, DateTimeOffset updatedAt);
    /// <summary>Zapíše vzdálenou verzi, pokud je novější (last-write-wins podle UpdatedAt).</summary>
    Task<bool> UpsertFromRemoteAsync(Fast remote);

    /// <summary>
    /// Převede záznamy jednoho vlastníka na jiného a označí je k nahrání
    /// (lokální uživatel → účet po přihlášení a zpět po odhlášení). Vrací počet záznamů.
    /// </summary>
    Task<int> AdoptAsync(string fromOwnerId, string toOwnerId);

    /// <summary>
    /// Smaže z telefonu všechny záznamy vlastníka (po odhlášení – data zůstávají v účtu na serveru).
    /// Vrací počet smazaných záznamů.
    /// </summary>
    Task<int> DeleteOwnedAsync(string ownerId);
}
