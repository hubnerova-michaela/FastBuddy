using FastBuddy.Core.Abstractions;

namespace FastBuddy.Data;

/// <summary>
/// Lokální uživatel před přihlášením: stabilní náhodné id uložené v DB.
/// Po přidání Supabase se lokální záznamy při prvním přihlášení „adoptují“
/// (OwnerId → auth.uid()) a označí jako Pending k nahrání.
/// </summary>
public sealed class LocalUser : ICurrentUser
{
    private const string Key = "local_user_id";

    private LocalUser(string id) => UserId = id;

    public string UserId { get; }
    public bool IsAuthenticated => false;

    public static async Task<LocalUser> LoadOrCreateAsync(AppDatabase db)
    {
        var id = await db.GetMetaAsync(Key).ConfigureAwait(false);
        if (string.IsNullOrEmpty(id))
        {
            id = "local:" + Guid.NewGuid().ToString("N");
            await db.SetMetaAsync(Key, id).ConfigureAwait(false);
        }
        return new LocalUser(id);
    }
}
