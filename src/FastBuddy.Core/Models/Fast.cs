namespace FastBuddy.Core.Models;

/// <summary>
/// Jeden půst. Id je GUID generovaný na klientovi, aby šel záznam vytvořit offline
/// a později bez konfliktu nahrát na server (Supabase).
/// Všechny časy jsou v UTC.
/// </summary>
public sealed class Fast
{
    public required Guid Id { get; init; }

    /// <summary>Vlastník – lokální id uživatele, po přihlášení id ze Supabase.</summary>
    public required string OwnerId { get; set; }

    public required FastPlanType PlanType { get; set; }
    public required int TargetMinutes { get; set; }

    public required DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }

    public string? Note { get; set; }

    // --- metadata pro synchronizaci ---
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    /// <summary>Měkké smazání (tombstone) – aby se smazání propsalo i na server.</summary>
    public bool IsDeleted { get; set; }
    public SyncState SyncState { get; set; } = SyncState.Pending;
    /// <summary>
    /// Záznam už aspoň jednou byl na serveru (nahraný nebo stažený). Dokud ne,
    /// jde ho bez účtu smazat z telefonu rovnou – server o něm neví.
    /// </summary>
    public bool IsOnServer { get; set; }

    // --- odvozené hodnoty ---
    public FastPlan Plan => FastPlan.From(PlanType, TargetMinutes);
    public TimeSpan Target => TimeSpan.FromMinutes(TargetMinutes);
    public bool IsActive => EndedAt is null && !IsDeleted;

    public TimeSpan Elapsed(DateTimeOffset now) => (EndedAt ?? now) - StartedAt;

    public TimeSpan Remaining(DateTimeOffset now)
    {
        var r = Target - Elapsed(now);
        return r < TimeSpan.Zero ? TimeSpan.Zero : r;
    }

    /// <summary>Podíl splnění 0..1 (může být i víc než 1, pokud se překročí cíl).</summary>
    public double Progress(DateTimeOffset now) =>
        TargetMinutes <= 0 ? 0 : Elapsed(now).TotalMinutes / TargetMinutes;

    /// <summary>Ukončený půst, který dosáhl cíle.</summary>
    public bool IsCompleted => EndedAt is { } end && end - StartedAt >= Target;
}
