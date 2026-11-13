namespace FastBuddy.Core.Friends;

/// <summary>Veřejný stav přítele (tabulka statuses) – nikdy ne poznámky ani historie.</summary>
public sealed record FriendStatus(
    bool IsFasting,
    DateTimeOffset? FastStartedAt,
    int? TargetMinutes,
    int CurrentStreakDays,
    DateTimeOffset UpdatedAt)
{
    /// <summary>Jak dlouho už přítel drží půst (null = teď nedrží).</summary>
    public TimeSpan? Elapsed(DateTimeOffset now) =>
        IsFasting && FastStartedAt is { } start ? (now - start < TimeSpan.Zero ? TimeSpan.Zero : now - start) : null;

    public bool GoalReached(DateTimeOffset now) =>
        Elapsed(now) is { } e && TargetMinutes is > 0 and var t && e.TotalMinutes >= t;

    /// <summary>Podíl splnění 0..1 (pro ukazatel), 0 když nedrží půst.</summary>
    public double Progress(DateTimeOffset now) =>
        Elapsed(now) is { } e && TargetMinutes is > 0 and var t ? Math.Min(1, e.TotalMinutes / t) : 0;
}

/// <summary>Přítel: id účtu, jméno, které si sám nastavil, a jeho stav (null = ještě se nesynchronizoval).</summary>
public sealed record Friend(string UserId, string DisplayName, FriendStatus? Status);

/// <summary>Přijaté povzbuzení (emoji; text k němu doplní UI v jazyce příjemce).</summary>
public sealed record Cheer(Guid Id, string FromUserId, string FromName, string Emoji, DateTimeOffset SentAt);

/// <summary>Nabídka povzbuzení. Posílá se jen emoji, aby si ho každý přečetl ve svém jazyce.</summary>
public static class CheerKinds
{
    public static readonly IReadOnlyList<string> Emojis = ["💪", "🔥", "👏", "❤️", "🎉"];
}

public enum FriendsError { InvalidCode, OwnCode, NotSignedIn, Network, Unknown }

/// <summary>Chyba přátel; text pro uživatele dodá UI podle <see cref="Error"/>.</summary>
public sealed class FriendsException(FriendsError error, Exception? inner = null)
    : Exception(error.ToString(), inner)
{
    public FriendsError Error { get; } = error;
}

/// <summary>Kódy pozvánek: 6 znaků bez snadno zaměnitelných (0/O, 1/I).</summary>
public static class InviteCode
{
    public const int Length = 6;
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    // Česká klávesnice má v horní řadě místo číslic písmena s diakritikou (+ěščřžýáíé).
    private const string CzechNumberRow = "ĚŠČŘŽÝÁÍÉ";
    private const string CzechNumberRowDigits = "234567890";

    /// <summary>
    /// Velká písmena, bez mezer a pomlček („ab3 k-7x“ → „AB3K7X“); číslice napsané
    /// na české klávesnici bez Shiftu („ř“ místo „5“) se převedou zpět na číslice.
    /// </summary>
    public static string Normalize(string? input) =>
        new((input ?? "")
            .Where(c => !char.IsWhiteSpace(c) && c != '-')
            .Select(char.ToUpperInvariant)
            .Select(c => CzechNumberRow.IndexOf(c) is >= 0 and var i ? CzechNumberRowDigits[i] : c)
            .ToArray());

    public static bool IsValid(string? input)
    {
        var code = Normalize(input);
        return code.Length == Length && code.All(Alphabet.Contains);
    }
}

/// <summary>Přátelé přes Supabase: pozvánky kódem, seznam, živý stav.</summary>
public interface IFriendsService
{
    /// <summary>Změnil se seznam přátel nebo stav některého z nich (může přijít z vlákna na pozadí).</summary>
    event EventHandler? Changed;

    Task<IReadOnlyList<Friend>> GetFriendsAsync(CancellationToken ct = default);

    /// <summary>Vytvoří nový kód (starý tím zneplatní). Platí 7 dní, použít jde jednou.</summary>
    Task<string> CreateInviteCodeAsync(CancellationToken ct = default);

    /// <summary>Přijme kód přítele; vrací nového přítele.</summary>
    Task<Friend> AcceptInviteCodeAsync(string code, CancellationToken ct = default);

    Task RemoveFriendAsync(string friendId, CancellationToken ct = default);

    Task<string> GetMyNameAsync(CancellationToken ct = default);
    Task SetMyNameAsync(string name, CancellationToken ct = default);

    /// <summary>Přišlo nové povzbuzení (živě přes Realtime; může přijít z vlákna na pozadí).</summary>
    event EventHandler<Cheer>? CheerReceived;

    Task SendCheerAsync(string friendId, string emoji, CancellationToken ct = default);

    /// <summary>Nepřečtená povzbuzení, nejnovější první.</summary>
    Task<IReadOnlyList<Cheer>> GetUnseenCheersAsync(CancellationToken ct = default);

    Task MarkCheersSeenAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    /// <summary>Zapne odběr živých změn (Realtime); opakované volání nevadí.</summary>
    Task StartLiveAsync();
    Task StopLiveAsync();
}
