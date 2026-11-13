using FastBuddy.Core.Sync;
using SQLite;

namespace FastBuddy.Data;

/// <summary>
/// Sdílené připojení k SQLite. Inicializace (vytvoření tabulek + migrace) proběhne
/// líně při prvním použití a jen jednou.
/// </summary>
public sealed class AppDatabase : IAsyncDisposable, IKeyValueStore
{
    public const int SchemaVersion = 1;

    private readonly SQLiteAsyncConnection _db;
    private readonly Lazy<Task> _init;

    public AppDatabase(string databasePath)
    {
        _db = new SQLiteAsyncConnection(databasePath,
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.SharedCache | SQLiteOpenFlags.FullMutex);
        _init = new Lazy<Task>(InitializeAsync);
    }

    internal async Task<SQLiteAsyncConnection> GetAsync()
    {
        await _init.Value.ConfigureAwait(false);
        return _db;
    }

    private async Task InitializeAsync()
    {
        await _db.EnableWriteAheadLoggingAsync().ConfigureAwait(false);
        await _db.CreateTablesAsync(CreateFlags.None, typeof(FastRow), typeof(MetaRow)).ConfigureAwait(false);

        var version = await _db.ExecuteScalarAsync<int>("PRAGMA user_version").ConfigureAwait(false);
        // Budoucí migrace: if (version < 2) { ... }
        if (version != SchemaVersion)
            await _db.ExecuteAsync($"PRAGMA user_version = {SchemaVersion}").ConfigureAwait(false);
    }

    public async Task<string?> GetMetaAsync(string key)
    {
        var db = await GetAsync().ConfigureAwait(false);
        var row = await db.FindAsync<MetaRow>(key).ConfigureAwait(false);
        return row?.Value;
    }

    public async Task SetMetaAsync(string key, string? value)
    {
        var db = await GetAsync().ConfigureAwait(false);
        await db.InsertOrReplaceAsync(new MetaRow { Key = key, Value = value }).ConfigureAwait(false);
    }

    Task<string?> IKeyValueStore.GetAsync(string key) => GetMetaAsync(key);
    Task IKeyValueStore.SetAsync(string key, string? value) => SetMetaAsync(key, value);

    public ValueTask DisposeAsync() => new(_db.CloseAsync());
}
