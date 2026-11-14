using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Sync;

namespace FastBuddy.App.Services.Account;

/// <summary>Záloha před odhlášením: nahraje vše neodeslané a ověří, že nic nezůstalo jen v telefonu.</summary>
public sealed class SignOutBackup(ISyncService sync, IFastRepository repo, IAccountService account)
{
	/// <returns>true = všechno je bezpečně v účtu na serveru.</returns>
	public async Task<bool> TryAsync()
	{
		await sync.SyncNowAsync();
		if (sync.Status is SyncStatus.Offline or SyncStatus.Error) return false;
		var me = account.UserId;
		return me is null || !(await repo.GetPendingSyncAsync()).Any(f => f.OwnerId == me);
	}
}
