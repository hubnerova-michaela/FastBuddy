using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Services;
using FastBuddy.Core.Sync;
using FastBuddy.Data;

namespace FastBuddy.Tests;

internal sealed class FakeClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = now;
    public TimeZoneInfo LocalZone { get; set; } = TimeZoneInfo.Utc;
    public void Advance(TimeSpan by) => UtcNow += by;
}

internal sealed class FakeUser(string id = "user-1") : ICurrentUser
{
    public string UserId => id;
    public bool IsAuthenticated => false;
}

internal sealed class CountingSync : ISyncService
{
    public int Requests { get; private set; }
    public SyncStatus Status => SyncStatus.Idle;
    public event EventHandler<SyncStatus>? StatusChanged { add { } remove { } }
    public void RequestSync() => Requests++;
    public Task SyncNowAsync(CancellationToken ct = default) => Task.CompletedTask;
}

/// <summary>Čerstvá SQLite DB v dočasném souboru pro každý test.</summary>
internal sealed class TestDb : IAsyncDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"fastbuddy-test-{Guid.NewGuid():N}.db3");

    public TestDb()
    {
        Database = new AppDatabase(_path);
        Repo = new SqliteFastRepository(Database);
    }

    public AppDatabase Database { get; }
    public SqliteFastRepository Repo { get; }
    public FakeClock Clock { get; } = new(new DateTimeOffset(2026, 11, 9, 8, 0, 0, TimeSpan.Zero));
    public CountingSync Sync { get; } = new();

    public FastService Service(string user = "user-1") => new(Repo, Clock, new FakeUser(user), Sync);

    public async ValueTask DisposeAsync()
    {
        await Database.DisposeAsync();
        foreach (var f in new[] { _path, _path + "-wal", _path + "-shm" })
            if (File.Exists(f)) File.Delete(f);
    }
}
