using System.Globalization;
using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Models;
using FastBuddy.Core.Services;

namespace FastBuddy.Core.Sync;

/// <summary>Půst ze serveru + čas, kdy ho server naposledy zapsal (checkpoint pro stahování).</summary>
public sealed record RemoteFast(Fast Fast, DateTimeOffset ServerUpdatedAt);

/// <summary>Co o mně vidí přátelé (tabulka statuses). Nikdy ne poznámky ani historii.</summary>
public sealed record PublicStatus(bool IsFasting, DateTimeOffset? FastStartedAt, int? TargetMinutes, int CurrentStreak);

/// <summary>Vzdálené úložiště (Supabase). Implementace v aplikaci, v testech fake.</summary>
public interface IRemoteFastStore
{
    /// <summary>Nahraje lokální verze (server sám ponechá novější podle UpdatedAt).</summary>
    Task UpsertAsync(IReadOnlyList<Fast> fasts, CancellationToken ct);

    /// <summary>Půsty přihlášeného uživatele zapsané na server po <paramref name="since"/> (null = všechny).</summary>
    Task<IReadOnlyList<RemoteFast>> PullAsync(DateTimeOffset? since, CancellationToken ct);

    Task UpsertStatusAsync(PublicStatus status, CancellationToken ct);
}

/// <summary>Jednoduché úložiště klíč–hodnota (checkpointy synchronizace).</summary>
public interface IKeyValueStore
{
    Task<string?> GetAsync(string key);
    Task SetAsync(string key, string? value);
}

public sealed record SyncResult(bool Skipped, int Pushed, int Pulled);

/// <summary>
/// Jedno kolo offline-first synchronizace:
/// 1) nahraje lokální změny (Pending) a označí je jako Synced,
/// 2) stáhne změny ze serveru od posledního checkpointu (last-write-wins podle UpdatedAt),
/// 3) fyzicky odstraní smazané půsty, o jejichž smazání už server ví,
/// 4) zveřejní můj stav pro přátele.
/// Lokální SQLite zůstává zdrojem pravdy pro UI; síť je jen doplněk.
/// </summary>
public sealed class SyncEngine(
    IFastRepository repo,
    IRemoteFastStore remote,
    IKeyValueStore store,
    ICurrentUser user,
    IClock clock,
    FastService fasts)
{
    public static string CheckpointKey(string userId) => $"sync_checkpoint:{userId}";

    public async Task<SyncResult> SyncAsync(CancellationToken ct = default)
    {
        if (!user.IsAuthenticated)
            return new SyncResult(true, 0, 0);

        var me = user.UserId;

        // 1) Push
        var pending = (await repo.GetPendingSyncAsync()).Where(f => f.OwnerId == me).ToList();
        if (pending.Count > 0)
        {
            await remote.UpsertAsync(pending, ct);
            foreach (var f in pending)
                await repo.MarkSyncedAsync(f.Id, f.UpdatedAt); // jen pokud se mezitím lokálně nezměnil
        }

        // 2) Pull
        var key = CheckpointKey(me);
        var checkpointText = await store.GetAsync(key);
        DateTimeOffset? checkpoint = checkpointText is null
            ? null
            : DateTimeOffset.Parse(checkpointText, CultureInfo.InvariantCulture);
        var pulled = await remote.PullAsync(checkpoint, ct);
        var applied = 0;
        foreach (var r in pulled)
        {
            if (r.Fast.OwnerId != me) continue;
            if (await repo.UpsertFromRemoteAsync(r.Fast)) applied++;
        }
        if (pulled.Count > 0)
        {
            var newest = pulled.Max(r => r.ServerUpdatedAt);
            await store.SetAsync(key, newest.ToString("O", CultureInfo.InvariantCulture));
        }
        if (applied > 0)
            fasts.NotifyChangedExternally(); // UI se obnoví, další synchronizace se nevyvolá

        // 3) Úklid: smazané půsty, o kterých už server ví, odstranit z telefonu.
        //    Až po stažení a posunu checkpointu, aby se je další stažení nepokusilo vrátit.
        await repo.PurgeSyncedTombstonesAsync(me);

        // 4) Veřejný stav pro přátele
        await remote.UpsertStatusAsync(await BuildStatusAsync(me), ct);

        return new SyncResult(false, pending.Count, applied);
    }

    private async Task<PublicStatus> BuildStatusAsync(string me)
    {
        var active = await repo.GetActiveAsync(me);
        var stats = StatsCalculator.Calculate(await repo.GetHistoryAsync(me), clock.UtcNow, clock.LocalZone);
        return new PublicStatus(active is not null, active?.StartedAt, active?.TargetMinutes, stats.CurrentStreakDays);
    }
}
