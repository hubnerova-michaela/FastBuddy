using FastBuddy.Core.Models;
using SQLite;

namespace FastBuddy.Data;

/// <summary>
/// Databázová podoba půstu. Časy ukládáme jako UTC ticks (long), aby nevznikaly
/// problémy s DateTimeKind; mapování do doménového <see cref="Fast"/> je explicitní.
/// Sloupce odpovídají budoucí tabulce v Supabase (snake_case se namapuje v DTO).
/// </summary>
[Table("fasts")]
internal sealed class FastRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed, NotNull] public string OwnerId { get; set; } = "";
    public int PlanType { get; set; }
    public int TargetMinutes { get; set; }
    [Indexed] public long StartedAtUtc { get; set; }
    public long? EndedAtUtc { get; set; }
    [MaxLength(2000)] public string? Note { get; set; }
    public long CreatedAtUtc { get; set; }
    [Indexed] public long UpdatedAtUtc { get; set; }
    public bool IsDeleted { get; set; }
    [Indexed] public int SyncState { get; set; }
    public bool IsOnServer { get; set; }

    public static FastRow From(Fast f) => new()
    {
        Id = f.Id,
        OwnerId = f.OwnerId,
        PlanType = (int)f.PlanType,
        TargetMinutes = f.TargetMinutes,
        StartedAtUtc = f.StartedAt.UtcTicks,
        EndedAtUtc = f.EndedAt?.UtcTicks,
        Note = f.Note,
        CreatedAtUtc = f.CreatedAt.UtcTicks,
        UpdatedAtUtc = f.UpdatedAt.UtcTicks,
        IsDeleted = f.IsDeleted,
        SyncState = (int)f.SyncState,
        IsOnServer = f.IsOnServer,
    };

    public Fast ToModel() => new()
    {
        Id = Id,
        OwnerId = OwnerId,
        PlanType = (FastPlanType)PlanType,
        TargetMinutes = TargetMinutes,
        StartedAt = Utc(StartedAtUtc),
        EndedAt = EndedAtUtc is { } e ? Utc(e) : null,
        Note = Note,
        CreatedAt = Utc(CreatedAtUtc),
        UpdatedAt = Utc(UpdatedAtUtc),
        IsDeleted = IsDeleted,
        SyncState = (SyncState)SyncState,
        IsOnServer = IsOnServer,
    };

    private static DateTimeOffset Utc(long ticks) => new(ticks, TimeSpan.Zero);
}

/// <summary>Klíč–hodnota pro lokální metadata (id zařízení, sync checkpointy…).</summary>
[Table("meta")]
internal sealed class MetaRow
{
    [PrimaryKey] public string Key { get; set; } = "";
    public string? Value { get; set; }
}
