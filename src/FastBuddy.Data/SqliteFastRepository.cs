using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Models;

namespace FastBuddy.Data;

public sealed class SqliteFastRepository(AppDatabase database) : IFastRepository
{
    public async Task<Fast?> GetAsync(Guid id)
    {
        var db = await database.GetAsync();
        var row = await db.FindAsync<FastRow>(id);
        return row?.ToModel();
    }

    public async Task<Fast?> GetActiveAsync(string ownerId)
    {
        var db = await database.GetAsync();
        var row = await db.Table<FastRow>()
            .Where(r => r.OwnerId == ownerId && r.EndedAtUtc == null && !r.IsDeleted)
            .OrderByDescending(r => r.StartedAtUtc)
            .FirstOrDefaultAsync();
        return row?.ToModel();
    }

    public async Task<IReadOnlyList<Fast>> GetHistoryAsync(string ownerId, int? limit = null)
    {
        var db = await database.GetAsync();
        var query = db.Table<FastRow>()
            .Where(r => r.OwnerId == ownerId && r.EndedAtUtc != null && !r.IsDeleted)
            .OrderByDescending(r => r.StartedAtUtc);
        if (limit is { } l)
            query = query.Take(l);
        var rows = await query.ToListAsync();
        return rows.Select(r => r.ToModel()).ToList();
    }

    public async Task InsertAsync(Fast fast)
    {
        var db = await database.GetAsync();
        await db.InsertAsync(FastRow.From(fast));
    }

    public async Task UpdateAsync(Fast fast)
    {
        var db = await database.GetAsync();
        var n = await db.UpdateAsync(FastRow.From(fast));
        if (n == 0)
            throw new InvalidOperationException($"Půst {fast.Id} v databázi neexistuje.");
    }

    public async Task PurgeAsync(Guid id)
    {
        var db = await database.GetAsync();
        await db.ExecuteAsync("DELETE FROM fasts WHERE Id = ?", id);
    }

    public async Task<int> PurgeSyncedTombstonesAsync(string ownerId)
    {
        var db = await database.GetAsync();
        // Jen smazané a zároveň synchronizované – server o smazání už ví, řádek v telefonu je zbytečný.
        return await db.ExecuteAsync(
            "DELETE FROM fasts WHERE OwnerId = ? AND IsDeleted = 1 AND SyncState = ?",
            ownerId, (int)SyncState.Synced);
    }

    public async Task<IReadOnlyList<Fast>> GetPendingSyncAsync()
    {
        var db = await database.GetAsync();
        var pending = (int)SyncState.Pending;
        var rows = await db.Table<FastRow>().Where(r => r.SyncState == pending).ToListAsync();
        return rows.Select(r => r.ToModel()).ToList();
    }

    public async Task MarkSyncedAsync(Guid id, DateTimeOffset updatedAt)
    {
        var db = await database.GetAsync();
        // Na serveru je záznam teď vždy; Synced ale jen pokud se mezitím lokálně nezměnil.
        await db.ExecuteAsync(
            "UPDATE fasts SET IsOnServer = 1, SyncState = CASE WHEN UpdatedAtUtc = ? THEN ? ELSE SyncState END WHERE Id = ?",
            updatedAt.UtcTicks, (int)SyncState.Synced, id);
    }

    public async Task<int> AdoptAsync(string fromOwnerId, string toOwnerId)
    {
        if (fromOwnerId == toOwnerId) return 0;
        var db = await database.GetAsync();
        return await db.ExecuteAsync(
            "UPDATE fasts SET OwnerId = ?, SyncState = ? WHERE OwnerId = ?",
            toOwnerId, (int)SyncState.Pending, fromOwnerId);
    }

    public async Task<int> DeleteOwnedAsync(string ownerId)
    {
        var db = await database.GetAsync();
        return await db.ExecuteAsync("DELETE FROM fasts WHERE OwnerId = ?", ownerId);
    }

    public async Task<bool> UpsertFromRemoteAsync(Fast remote)
    {
        var db = await database.GetAsync();
        var applied = false;
        await db.RunInTransactionAsync(conn =>
        {
            var local = conn.Find<FastRow>(remote.Id);
            if (local is not null && local.UpdatedAtUtc >= remote.UpdatedAt.UtcTicks)
            {
                // Lokální verze je stejná nebo novější – jen si poznamenat, že záznam na serveru je.
                if (!local.IsOnServer)
                {
                    local.IsOnServer = true;
                    conn.Update(local);
                }
                return;
            }

            var row = FastRow.From(remote);
            row.SyncState = (int)SyncState.Synced;
            row.IsOnServer = true;
            conn.InsertOrReplace(row);
            applied = true;
        });
        return applied;
    }
}
