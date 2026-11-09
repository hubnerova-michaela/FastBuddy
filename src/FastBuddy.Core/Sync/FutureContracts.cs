namespace FastBuddy.Core.Sync;

// Kontrakty pro sociální funkce (Supabase). Zatím bez implementace – slouží
// jako hranice, na kterou se napojí ViewModely, až je přidáme.

/// <summary>Veřejný stav kamaráda (co uvidí ostatní) – odpovídá řádku v tabulce/presence.</summary>
public sealed record FriendStatus(
    string UserId,
    string DisplayName,
    bool IsFasting,
    DateTimeOffset? FastStartedAt,
    int? TargetMinutes,
    int CurrentStreakDays,
    DateTimeOffset UpdatedAt);

public sealed record Cheer(Guid Id, string FromUserId, string ToUserId, string Emoji, string? Message, DateTimeOffset SentAt);

public interface IFriendsService
{
    /// <summary>Vygeneruje krátký kód, který pošlu kamarádovi.</summary>
    Task<string> CreateInviteCodeAsync(CancellationToken ct = default);
    Task AcceptInviteCodeAsync(string code, CancellationToken ct = default);
    Task<IReadOnlyList<FriendStatus>> GetFriendsAsync(CancellationToken ct = default);
    /// <summary>Živé změny stavu přátel (Supabase Realtime).</summary>
    IObservable<FriendStatus> FriendStatusChanges { get; }
    Task SendCheerAsync(string toUserId, string emoji, string? message = null, CancellationToken ct = default);
    IObservable<Cheer> IncomingCheers { get; }
}
