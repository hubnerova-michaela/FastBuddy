using FastBuddy.Core.Models;
using FastBuddy.Core.Services;

namespace FastBuddy.Tests;

public class FastServiceTests
{
    [Fact]
    public async Task Start_creates_active_fast_and_marks_pending()
    {
        await using var t = new TestDb();
        var svc = t.Service();
        var changed = 0;
        svc.Changed += (_, _) => changed++;

        var fast = await svc.StartAsync(FastPlan.SixteenEight, note: "  první  ");

        var active = await svc.GetActiveAsync();
        Assert.NotNull(active);
        Assert.Equal(fast.Id, active!.Id);
        Assert.Equal(16 * 60, active.TargetMinutes);
        Assert.Equal("první", active.Note);
        Assert.Equal(SyncState.Pending, active.SyncState);
        Assert.Equal(t.Clock.UtcNow, active.StartedAt);
        Assert.Equal(1, changed);
        Assert.Equal(1, t.Sync.Requests);
    }

    [Fact]
    public async Task Cannot_start_two_fasts()
    {
        await using var t = new TestDb();
        var svc = t.Service();
        await svc.StartAsync(FastPlan.SixteenEight);
        await Assert.ThrowsAsync<FastValidationException>(() => svc.StartAsync(FastPlan.TwentyFour));
    }

    [Fact]
    public async Task End_moves_fast_to_history_and_detects_completion()
    {
        await using var t = new TestDb();
        var svc = t.Service();
        var fast = await svc.StartAsync(FastPlan.SixteenEight);
        t.Clock.Advance(TimeSpan.FromHours(17));

        var ended = await svc.EndAsync(fast.Id);

        Assert.True(ended.IsCompleted);
        Assert.Null(await svc.GetActiveAsync());
        var history = await svc.GetHistoryAsync();
        Assert.Single(history);
        Assert.Equal(TimeSpan.FromHours(17), history[0].Elapsed(t.Clock.UtcNow));
    }

    [Fact]
    public async Task Update_changes_plan_times_and_note()
    {
        await using var t = new TestDb();
        var svc = t.Service();
        var fast = await svc.StartAsync(FastPlan.SixteenEight);
        t.Clock.Advance(TimeSpan.FromHours(10));
        await svc.EndAsync(fast.Id);

        var newStart = fast.StartedAt.AddHours(-10);
        await svc.UpdateAsync(fast.Id, FastPlan.Custom(20 * 60), newStart, fast.StartedAt.AddHours(10), "upraveno");

        var loaded = (await svc.GetAsync(fast.Id))!;
        Assert.Equal(FastPlanType.Custom, loaded.PlanType);
        Assert.Equal(20 * 60, loaded.TargetMinutes);
        Assert.Equal(newStart, loaded.StartedAt);
        Assert.Equal("upraveno", loaded.Note);
        Assert.True(loaded.IsCompleted); // 20 h >= 20 h
    }

    [Fact]
    public async Task Update_rejects_end_before_start_and_future_times()
    {
        await using var t = new TestDb();
        var svc = t.Service();
        var fast = await svc.StartAsync(FastPlan.SixteenEight);

        await Assert.ThrowsAsync<FastValidationException>(() =>
            svc.UpdateAsync(fast.Id, FastPlan.SixteenEight, fast.StartedAt, fast.StartedAt.AddHours(-1), null));
        await Assert.ThrowsAsync<FastValidationException>(() =>
            svc.UpdateAsync(fast.Id, FastPlan.SixteenEight, t.Clock.UtcNow.AddHours(2), null, null));
    }

    [Fact]
    public async Task Delete_without_account_removes_the_row_from_the_database()
    {
        await using var t = new TestDb();
        var svc = t.Service();
        var fast = await svc.StartAsync(FastPlan.SixteenEight);
        t.Clock.Advance(TimeSpan.FromHours(1));
        await svc.EndAsync(fast.Id);

        await svc.DeleteAsync(fast.Id);

        Assert.Empty(await svc.GetHistoryAsync());
        Assert.Null(await t.Repo.GetAsync(fast.Id));
        Assert.Empty(await t.Repo.GetPendingSyncAsync());
    }

    [Fact]
    public async Task Delete_of_a_fast_already_on_the_server_keeps_a_tombstone_until_uploaded()
    {
        // Např. po odhlášení ze strany serveru: půsty účtu přejdou na lokálního uživatele,
        // ale server je má – smazání se mu musí po dalším přihlášení oznámit.
        await using var t = new TestDb();
        var svc = t.Service();
        var fast = await svc.StartAsync(FastPlan.SixteenEight);
        await t.Repo.MarkSyncedAsync(fast.Id, fast.UpdatedAt);

        await svc.DeleteAsync(fast.Id);

        Assert.Null(await svc.GetActiveAsync());
        var pending = await t.Repo.GetPendingSyncAsync();
        Assert.Contains(pending, f => f.Id == fast.Id && f.IsDeleted);
    }

    [Fact]
    public async Task Delete_when_signed_in_keeps_a_tombstone_for_sync()
    {
        await using var t = new TestDb();
        var svc = new FastService(t.Repo, t.Clock, new SignedInUser("account-1"), t.Sync);
        var fast = await svc.StartAsync(FastPlan.SixteenEight);

        await svc.DeleteAsync(fast.Id);

        Assert.Null(await svc.GetActiveAsync());
        var pending = await t.Repo.GetPendingSyncAsync();
        Assert.Contains(pending, f => f.Id == fast.Id && f.IsDeleted);
    }

    [Fact]
    public async Task Users_do_not_see_each_others_fasts()
    {
        await using var t = new TestDb();
        await t.Service("a").StartAsync(FastPlan.SixteenEight);
        Assert.Null(await t.Service("b").GetActiveAsync());
        await Assert.ThrowsAsync<FastValidationException>(async () =>
        {
            var a = (await t.Service("a").GetActiveAsync())!;
            await t.Service("b").DeleteAsync(a.Id);
        });
    }
}
