namespace FastBuddy.Core.Models;

/// <summary>
/// Stav synchronizace záznamu se serverem (offline-first).
/// Každá lokální změna nastaví <see cref="Pending"/>; sync engine po úspěšném
/// odeslání nastaví <see cref="Synced"/>.
/// </summary>
public enum SyncState
{
    Pending = 0,
    Synced = 1,
}
