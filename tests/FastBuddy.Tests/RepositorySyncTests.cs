using FastBuddy.Core.Models;
using FastBuddy.Data;

namespace FastBuddy.Tests;

public class RepositorySyncTests
{
    [Fact]
    public async Task Remote_upsert_uses_last_write_wins()
    {
        await using var t = new TestDb();
        var fast = await t.Service().StartAsync(FastPlan.SixteenEight, note: "lokální");

        var older = Clone(fast, "starší", fast.UpdatedAt.AddMinutes(-5));
        Assert.False(await t.Repo.UpsertFromRemoteAsync(older));

        var newer = Clone(fast, "novější", fast.UpdatedAt.AddMinutes(5));
        Assert.True(await t.Repo.UpsertFromRemoteAsync(newer));

        var loaded = (await t.Repo.GetAsync(fast.Id))!;
        Assert.Equal("novější", loaded.Note);
        Assert.Equal(SyncState.Synced, loaded.SyncState);
    }

    [Fact]
    public async Task MarkSynced_ignores_stale_version()
    {
        await using var t = new TestDb();
        var svc = t.Service();
        var fast = await svc.StartAsync(FastPlan.SixteenEight);
        var sentVersion = fast.UpdatedAt;

        t.Clock.Advance(TimeSpan.FromMinutes(1));
        await svc.UpdateAsync(fast.Id, FastPlan.EighteenSix, fast.StartedAt, null, "změna během uploadu");
        await t.Repo.MarkSyncedAsync(fast.Id, sentVersion);

        var loaded = (await t.Repo.GetAsync(fast.Id))!;
        Assert.Equal(SyncState.Pending, loaded.SyncState);
        Assert.True(loaded.IsOnServer); // nahraný byl, jen ve starší verzi
    }

    [Fact]
    public async Task Upgrading_from_schema_1_marks_synced_and_account_fasts_as_on_server()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fastbuddy-migration-{Guid.NewGuid():N}.db3");
        try
        {
            // Databáze ve tvaru verze 1 (bez sloupce IsOnServer).
            using (var old = new SQLite.SQLiteConnection(path))
            {
                old.Execute("""
                    CREATE TABLE fasts (Id varchar(36) primary key not null, OwnerId varchar not null,
                      PlanType integer, TargetMinutes integer, StartedAtUtc bigint, EndedAtUtc bigint, Note varchar(2000),
                      CreatedAtUtc bigint, UpdatedAtUtc bigint, IsDeleted integer, SyncState integer)
                    """);
                void Insert(Guid id, string owner, int syncState) => old.Execute(
                    "INSERT INTO fasts VALUES (?, ?, 0, 960, 1, NULL, NULL, 1, 1, 0, ?)", id.ToString(), owner, syncState);
                Insert(LocalNew, "local:abc", 0);
                Insert(LocalSynced, "local:abc", 1);
                Insert(AccountPending, "account-1", 0);
                old.Execute("PRAGMA user_version = 1");
            }

            var db = new AppDatabase(path);
            var repo = new SqliteFastRepository(db);
            Assert.False((await repo.GetAsync(LocalNew))!.IsOnServer);
            Assert.True((await repo.GetAsync(LocalSynced))!.IsOnServer);
            Assert.True((await repo.GetAsync(AccountPending))!.IsOnServer);
            await db.DisposeAsync();
        }
        finally
        {
            foreach (var f in new[] { path, path + "-wal", path + "-shm" })
                if (File.Exists(f)) File.Delete(f);
        }
    }

    private static readonly Guid LocalNew = Guid.NewGuid(), LocalSynced = Guid.NewGuid(), AccountPending = Guid.NewGuid();

    [Fact]
    public async Task Local_user_id_is_stable()
    {
        await using var t = new TestDb();
        var a = await LocalUser.LoadOrCreateAsync(t.Database);
        var b = await LocalUser.LoadOrCreateAsync(t.Database);
        Assert.Equal(a.UserId, b.UserId);
        Assert.StartsWith("local:", a.UserId);
    }

    private static Fast Clone(Fast f, string note, DateTimeOffset updatedAt) => new()
    {
        Id = f.Id, OwnerId = f.OwnerId, PlanType = f.PlanType, TargetMinutes = f.TargetMinutes,
        StartedAt = f.StartedAt, EndedAt = f.EndedAt, Note = note,
        CreatedAt = f.CreatedAt, UpdatedAt = updatedAt,
    };
}
