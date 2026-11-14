using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Models;
using FastBuddy.Core.Resources;
using FastBuddy.Core.Sync;

namespace FastBuddy.Core.Services;

public sealed class FastValidationException(string message) : Exception(message);

/// <summary>
/// Doménová logika nad půsty. Veškeré zápisy jdou sem (ne přímo do repozitáře),
/// aby se jednotně nastavila metadata pro synchronizaci a vyvolala událost Changed.
/// </summary>
public sealed class FastService(IFastRepository repo, IClock clock, ICurrentUser user, ISyncService sync)
{
    /// <summary>Vyvolá se po každé změně dat (UI se obnoví, sync se naplánuje).</summary>
    public event EventHandler? Changed;

    public Task<Fast?> GetActiveAsync() => repo.GetActiveAsync(user.UserId);
    public Task<Fast?> GetAsync(Guid id) => repo.GetAsync(id);
    public Task<IReadOnlyList<Fast>> GetHistoryAsync(int? limit = null) => repo.GetHistoryAsync(user.UserId, limit);

    public async Task<Fast> StartAsync(FastPlan plan, DateTimeOffset? startedAt = null, string? note = null)
    {
        if (await repo.GetActiveAsync(user.UserId) is not null)
            throw new FastValidationException(CoreStrings.Validation_AlreadyRunning);

        var now = clock.UtcNow;
        var start = (startedAt ?? now).ToUniversalTime();
        if (start > now.AddMinutes(1))
            throw new FastValidationException(CoreStrings.Validation_StartInFuture);

        var fast = new Fast
        {
            Id = Guid.NewGuid(),
            OwnerId = user.UserId,
            PlanType = plan.Type,
            TargetMinutes = plan.TargetMinutes,
            StartedAt = start,
            Note = Normalize(note),
            CreatedAt = now,
        };
        Touch(fast, now);
        await repo.InsertAsync(fast);
        OnChanged();
        return fast;
    }

    public async Task<Fast> EndAsync(Guid id, DateTimeOffset? endedAt = null)
    {
        var fast = await LoadOwnedAsync(id);
        if (!fast.IsActive)
            throw new FastValidationException(CoreStrings.Validation_AlreadyEnded);

        var now = clock.UtcNow;
        fast.EndedAt = (endedAt ?? now).ToUniversalTime();
        Validate(fast, now);
        Touch(fast, now);
        await repo.UpdateAsync(fast);
        OnChanged();
        return fast;
    }

    /// <summary>Úprava libovolného půstu (i běžícího) – plán, časy, poznámka.</summary>
    public async Task<Fast> UpdateAsync(Guid id, FastPlan plan, DateTimeOffset startedAt, DateTimeOffset? endedAt, string? note)
    {
        var fast = await LoadOwnedAsync(id);
        var now = clock.UtcNow;

        if (endedAt is null && !fast.IsActive)
        {
            // Znovuotevření ukončeného půstu je povolené jen pokud žádný jiný neběží.
            var active = await repo.GetActiveAsync(user.UserId);
            if (active is not null && active.Id != id)
                throw new FastValidationException(CoreStrings.Validation_CannotReopen);
        }

        fast.PlanType = plan.Type;
        fast.TargetMinutes = plan.TargetMinutes;
        fast.StartedAt = startedAt.ToUniversalTime();
        fast.EndedAt = endedAt?.ToUniversalTime();
        fast.Note = Normalize(note);
        Validate(fast, now);
        Touch(fast, now);
        await repo.UpdateAsync(fast);
        OnChanged();
        return fast;
    }

    /// <summary>
    /// Smaže půst. Bez účtu a pokud půst nikdy nebyl na serveru, zmizí z databáze hned.
    /// Jinak se nejdřív jen označí jako smazaný (aby se smazání dostalo na server)
    /// a z telefonu ho fyzicky odstraní až synchronizace, viz <see cref="SyncEngine"/>.
    /// </summary>
    public async Task DeleteAsync(Guid id)
    {
        var fast = await LoadOwnedAsync(id);
        if (!user.IsAuthenticated && !fast.IsOnServer)
        {
            await repo.PurgeAsync(fast.Id);
            OnChanged();
            return;
        }

        fast.IsDeleted = true;
        Touch(fast, clock.UtcNow);
        await repo.UpdateAsync(fast);
        OnChanged();
    }

    private async Task<Fast> LoadOwnedAsync(Guid id)
    {
        var fast = await repo.GetAsync(id);
        if (fast is null || fast.IsDeleted || fast.OwnerId != user.UserId)
            throw new FastValidationException(CoreStrings.Validation_NotFound);
        return fast;
    }

    private static void Validate(Fast fast, DateTimeOffset now)
    {
        if (fast.StartedAt > now.AddMinutes(1))
            throw new FastValidationException(CoreStrings.Validation_StartInFuture);
        if (fast.EndedAt is { } end)
        {
            if (end <= fast.StartedAt)
                throw new FastValidationException(CoreStrings.Validation_EndBeforeStart);
            if (end > now.AddMinutes(1))
                throw new FastValidationException(CoreStrings.Validation_EndInFuture);
        }
    }

    private static void Touch(Fast fast, DateTimeOffset now)
    {
        fast.UpdatedAt = now;
        fast.SyncState = SyncState.Pending;
    }

    private static string? Normalize(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    /// <summary>
    /// Data se změnila mimo tuto službu (stažení ze serveru) – obnoví UI,
    /// ale nevyvolá další synchronizaci.
    /// </summary>
    public void NotifyChangedExternally() => Changed?.Invoke(this, EventArgs.Empty);

    private void OnChanged()
    {
        Changed?.Invoke(this, EventArgs.Empty);
        sync.RequestSync();
    }
}
