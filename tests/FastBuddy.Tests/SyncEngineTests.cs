using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Models;
using FastBuddy.Core.Services;
using FastBuddy.Core.Sync;

namespace FastBuddy.Tests;

/// <summary>Přihlášený uživatel (Supabase účet).</summary>
internal sealed class SignedInUser(string id) : ICurrentUser
{
    public string UserId => id;
    public bool IsAuthenticated => true;
}

/// <summary>
/// Falešný server: chová se jako tabulka fasts v Supabase (last-write-wins podle UpdatedAt,
/// server_updated_at roste s každým zápisem).
/// </summary>
internal sealed class FakeRemote : IRemoteFastStore
{
    private readonly Dictionary<Guid, RemoteFast> _rows = [];
    private DateTimeOffset _serverClock = new(2026, 11, 13, 0, 0, 0, TimeSpan.Zero);

    public PublicStatus? LastStatus { get; private set; }
    public int UpsertCalls { get; private set; }
    public IReadOnlyCollection<RemoteFast> Rows => _rows.Values;

    /// <summary>Simulace výpadku sítě – nahrávání selže.</summary>
    public bool Offline { get; set; }

    public Task UpsertAsync(IReadOnlyList<Fast> fasts, CancellationToken ct)
    {
        if (Offline) throw new HttpRequestException("offline");
        UpsertCalls++;
        foreach (var f in fasts) Put(f);
        return Task.CompletedTask;
    }

    /// <summary>Zápis „z jiného zařízení“ (přímo na server).</summary>
    public void Put(Fast f)
    {
        if (_rows.TryGetValue(f.Id, out var existing) && existing.Fast.UpdatedAt > f.UpdatedAt)
            return; // server ponechá novější verzi
        _serverClock = _serverClock.AddSeconds(1);
        _rows[f.Id] = new RemoteFast(Clone(f), _serverClock);
    }

    public Task<IReadOnlyList<RemoteFast>> PullAsync(DateTimeOffset? since, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RemoteFast>>(
            _rows.Values.Where(r => since is null || r.ServerUpdatedAt > since).OrderBy(r => r.ServerUpdatedAt).ToList());

    public Task UpsertStatusAsync(PublicStatus status, CancellationToken ct)
    {
        LastStatus = status;
        return Task.CompletedTask;
    }

    public static Fast Clone(Fast f, string? note = null, DateTimeOffset? updatedAt = null, string? owner = null) => new()
    {
        Id = f.Id, OwnerId = owner ?? f.OwnerId, PlanType = f.PlanType, TargetMinutes = f.TargetMinutes,
        StartedAt = f.StartedAt, EndedAt = f.EndedAt, Note = note ?? f.Note,
        CreatedAt = f.CreatedAt, UpdatedAt = updatedAt ?? f.UpdatedAt, IsDeleted = f.IsDeleted,
    };
}

public class SyncEngineTests
{
    private const string Me = "11111111-1111-1111-1111-111111111111";

    private static (SyncEngine engine, FastService svc, FakeRemote remote) Create(TestDb t, ICurrentUser? user = null)
    {
        user ??= new SignedInUser(Me);
        var svc = new FastService(t.Repo, t.Clock, user, t.Sync);
        var remote = new FakeRemote();
        return (new SyncEngine(t.Repo, remote, t.Database, user, t.Clock, svc), svc, remote);
    }

    [Fact]
    public async Task Does_nothing_when_signed_out()
    {
        await using var t = new TestDb();
        var (engine, _, remote) = Create(t, new FakeUser("local:abc"));

        var result = await engine.SyncAsync();

        Assert.True(result.Skipped);
        Assert.Equal(0, remote.UpsertCalls);
        Assert.Null(remote.LastStatus);
    }

    [Fact]
    public async Task Pushes_pending_and_marks_them_synced()
    {
        await using var t = new TestDb();
        var (engine, svc, remote) = Create(t);
        var fast = await svc.StartAsync(FastPlan.SixteenEight, note: "z telefonu");

        var result = await engine.SyncAsync();

        Assert.Equal(1, result.Pushed);
        var row = Assert.Single(remote.Rows);
        Assert.Equal("z telefonu", row.Fast.Note);
        Assert.Equal(SyncState.Synced, (await t.Repo.GetAsync(fast.Id))!.SyncState);
        Assert.Empty(await t.Repo.GetPendingSyncAsync());
    }

    [Fact]
    public async Task Pulls_fasts_from_another_device_and_advances_checkpoint()
    {
        await using var t = new TestDb();
        var (engine, svc, remote) = Create(t);
        var changed = 0;
        svc.Changed += (_, _) => changed++;
        var other = new Fast
        {
            Id = Guid.NewGuid(), OwnerId = Me, PlanType = FastPlanType.TwentyFour, TargetMinutes = 1440,
            StartedAt = t.Clock.UtcNow.AddDays(-2), EndedAt = t.Clock.UtcNow.AddDays(-1),
            CreatedAt = t.Clock.UtcNow.AddDays(-2), UpdatedAt = t.Clock.UtcNow.AddDays(-1),
        };
        remote.Put(other);

        var first = await engine.SyncAsync();
        var second = await engine.SyncAsync();

        Assert.Equal(1, first.Pulled);
        Assert.Equal(0, second.Pulled); // checkpoint: stejné řádky se znovu nestahují
        Assert.Single(await svc.GetHistoryAsync());
        Assert.Equal(1, changed); // UI se obnovilo, ale jen jednou
        Assert.NotNull(await t.Database.GetMetaAsync(SyncEngine.CheckpointKey(Me)));
    }

    [Fact]
    public async Task Newer_local_edit_wins_over_older_remote_version()
    {
        await using var t = new TestDb();
        var (engine, svc, remote) = Create(t);
        var fast = await svc.StartAsync(FastPlan.SixteenEight, note: "původní");
        await engine.SyncAsync();

        // Jiné zařízení zapíše starší verzi, místně mezitím vznikla novější úprava.
        remote.Put(FakeRemote.Clone(fast, note: "starší z jiného zařízení", updatedAt: fast.UpdatedAt.AddMinutes(1)));
        t.Clock.Advance(TimeSpan.FromMinutes(5));
        await svc.UpdateAsync(fast.Id, FastPlan.SixteenEight, fast.StartedAt, null, "novější místní");

        await engine.SyncAsync();

        Assert.Equal("novější místní", (await t.Repo.GetAsync(fast.Id))!.Note);
        Assert.Equal("novější místní", remote.Rows.Single().Fast.Note);
    }

    [Fact]
    public async Task Ignores_rows_of_other_owners()
    {
        await using var t = new TestDb();
        var (engine, svc, remote) = Create(t);
        remote.Put(new Fast
        {
            Id = Guid.NewGuid(), OwnerId = "someone-else", PlanType = FastPlanType.SixteenEight, TargetMinutes = 960,
            StartedAt = t.Clock.UtcNow.AddHours(-20), EndedAt = t.Clock.UtcNow.AddHours(-2),
            CreatedAt = t.Clock.UtcNow, UpdatedAt = t.Clock.UtcNow,
        });

        await engine.SyncAsync();

        Assert.Empty(await svc.GetHistoryAsync());
    }

    [Fact]
    public async Task Publishes_public_status_with_active_fast_and_streak()
    {
        await using var t = new TestDb();
        var (engine, svc, remote) = Create(t);
        var yesterday = await svc.StartAsync(FastPlan.SixteenEight, startedAt: t.Clock.UtcNow.AddHours(-30));
        await svc.EndAsync(yesterday.Id, t.Clock.UtcNow.AddHours(-13)); // 17 h, splněno
        var running = await svc.StartAsync(FastPlan.EighteenSix, note: "soukromá poznámka");

        await engine.SyncAsync();

        var status = remote.LastStatus!;
        Assert.True(status.IsFasting);
        Assert.Equal(running.StartedAt, status.FastStartedAt);
        Assert.Equal(18 * 60, status.TargetMinutes);
        Assert.Equal(1, status.CurrentStreak);
    }

    [Fact]
    public async Task Adopting_local_fasts_moves_them_to_the_account_for_upload()
    {
        await using var t = new TestDb();
        var local = new FastService(t.Repo, t.Clock, new FakeUser("local:abc"), t.Sync);
        var fast = await local.StartAsync(FastPlan.SixteenEight);
        await t.Repo.MarkSyncedAsync(fast.Id, fast.UpdatedAt); // jako by byl už dřív nahraný

        var adopted = await t.Repo.AdoptAsync("local:abc", Me);

        Assert.Equal(1, adopted);
        var moved = (await t.Repo.GetAsync(fast.Id))!;
        Assert.Equal(Me, moved.OwnerId);
        Assert.Equal(SyncState.Pending, moved.SyncState);
        Assert.Equal(0, await t.Repo.AdoptAsync(Me, Me));
    }

    [Fact]
    public async Task Deleting_owned_fasts_keeps_other_owners()
    {
        await using var t = new TestDb();
        var mine = await new FastService(t.Repo, t.Clock, new FakeUser(Me), t.Sync).StartAsync(FastPlan.SixteenEight);
        var other = await new FastService(t.Repo, t.Clock, new FakeUser("local:abc"), t.Sync).StartAsync(FastPlan.SixteenEight);

        Assert.Equal(1, await t.Repo.DeleteOwnedAsync(Me));

        Assert.Null(await t.Repo.GetAsync(mine.Id));
        Assert.NotNull(await t.Repo.GetAsync(other.Id));
    }

    [Fact]
    public async Task Deleted_fast_is_uploaded_then_removed_from_the_phone()
    {
        await using var t = new TestDb();
        var (engine, svc, remote) = Create(t);
        var fast = await svc.StartAsync(FastPlan.SixteenEight);
        await engine.SyncAsync();

        t.Clock.Advance(TimeSpan.FromMinutes(5));
        await svc.DeleteAsync(fast.Id);
        Assert.NotNull(await t.Repo.GetAsync(fast.Id)); // zatím jen označený

        await engine.SyncAsync();

        Assert.True(Assert.Single(remote.Rows).Fast.IsDeleted); // server o smazání ví
        Assert.Null(await t.Repo.GetAsync(fast.Id));            // a z telefonu zmizel

        await engine.SyncAsync(); // další kolo ho nevrátí
        Assert.Null(await t.Repo.GetAsync(fast.Id));
    }

    [Fact]
    public async Task Deleted_fast_stays_marked_while_offline()
    {
        await using var t = new TestDb();
        var (engine, svc, remote) = Create(t);
        var fast = await svc.StartAsync(FastPlan.SixteenEight);
        await engine.SyncAsync();
        t.Clock.Advance(TimeSpan.FromMinutes(5));
        await svc.DeleteAsync(fast.Id);

        remote.Offline = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => engine.SyncAsync());
        Assert.True((await t.Repo.GetAsync(fast.Id))!.IsDeleted);

        remote.Offline = false;
        await engine.SyncAsync();
        Assert.True(Assert.Single(remote.Rows).Fast.IsDeleted);
        Assert.Null(await t.Repo.GetAsync(fast.Id));
    }

    [Fact]
    public async Task Deletion_from_another_device_removes_the_fast_here()
    {
        await using var t = new TestDb();
        var (engine, svc, remote) = Create(t);
        var fast = await svc.StartAsync(FastPlan.SixteenEight);
        await engine.SyncAsync();

        var deleted = FakeRemote.Clone(fast, updatedAt: fast.UpdatedAt.AddMinutes(10));
        deleted.IsDeleted = true;
        remote.Put(deleted);
        await engine.SyncAsync();

        Assert.Null(await t.Repo.GetAsync(fast.Id));
    }

    [Fact]
    public async Task Full_download_after_sign_in_does_not_keep_deleted_fasts()
    {
        await using var t = new TestDb();
        var (engine, _, remote) = Create(t);
        var gone = new Fast
        {
            Id = Guid.NewGuid(), OwnerId = Me, PlanType = FastPlanType.SixteenEight, TargetMinutes = 960,
            StartedAt = t.Clock.UtcNow.AddDays(-2), EndedAt = t.Clock.UtcNow.AddDays(-1),
            CreatedAt = t.Clock.UtcNow.AddDays(-2), UpdatedAt = t.Clock.UtcNow.AddDays(-1), IsDeleted = true,
        };
        remote.Put(gone);

        await engine.SyncAsync(); // bez checkpointu = stáhne všechno

        Assert.Null(await t.Repo.GetAsync(gone.Id));
    }
}
