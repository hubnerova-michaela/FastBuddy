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

        Assert.Equal(SyncState.Pending, (await t.Repo.GetAsync(fast.Id))!.SyncState);
    }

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
