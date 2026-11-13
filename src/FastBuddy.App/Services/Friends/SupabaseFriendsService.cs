using FastBuddy.App.Helpers;
using FastBuddy.App.Services.Account;
using FastBuddy.App.Services.Sync;
using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Friends;
using Microsoft.Extensions.Logging;
using Supabase.Postgrest.Exceptions;
using Supabase.Realtime;
using Supabase.Realtime.PostgresChanges;
using static Supabase.Postgrest.Constants;

namespace FastBuddy.App.Services.Friends;

/// <summary>
/// Přátelé přes Supabase. Co kdo vidí, hlídá databáze (RLS): jen profily a stavy přátel,
/// párování jen přes funkce s kódem pozvánky.
/// </summary>
public sealed class SupabaseFriendsService : IFriendsService
{
	private readonly Supabase.Client _client;
	private readonly IAccountService _account;
	private readonly IClock _clock;
	private readonly ILogger<SupabaseFriendsService> _log;
	private readonly SemaphoreSlim _liveGate = new(1, 1);
	private RealtimeChannel? _statusChannel;
	private RealtimeChannel? _cheerChannel;

	public SupabaseFriendsService(Supabase.Client client, IAccountService account, IClock clock,
		ILogger<SupabaseFriendsService> log)
	{
		_client = client;
		_account = account;
		_clock = clock;
		_log = log;
		_account.SignedInChanged += async (_, _) =>
		{
			await StopLiveAsync();
			Changed?.Invoke(this, EventArgs.Empty);
			await StartLiveAsync(); // po přihlášení hned živě (po odhlášení nic neudělá)
		};
	}

	public event EventHandler? Changed;
	public event EventHandler<Cheer>? CheerReceived;

	public async Task<IReadOnlyList<Friend>> GetFriendsAsync(CancellationToken ct = default)
	{
		if (!_account.IsSignedIn) return [];
		return await Run(async () =>
		{
			var links = (await _client.From<FriendshipRemoteRow>().Get(ct)).Models; // RLS: jen moje řádky
			var ids = links.Select(l => l.FriendId.ToString()).Distinct().ToList();
			if (ids.Count == 0) return (IReadOnlyList<Friend>)[];

			var idList = ids.Cast<object>().ToList();
			var profiles = (await _client.From<ProfileRemoteRow>().Filter("id", Operator.In, idList).Get(ct)).Models
				.ToDictionary(p => p.Id.ToString());
			var statuses = (await _client.From<StatusRemoteRow>().Filter("user_id", Operator.In, idList).Get(ct)).Models
				.ToDictionary(s => s.UserId.ToString());

			return ids
				.Select(id => new Friend(
					id,
					profiles.TryGetValue(id, out var p) ? p.DisplayName : "",
					statuses.TryGetValue(id, out var s) ? ToStatus(s) : null))
				.OrderByDescending(f => f.Status?.IsFasting ?? false)
				.ThenBy(f => f.DisplayName, StringComparer.CurrentCultureIgnoreCase)
				.ToList();
		});
	}

	public Task<string> CreateInviteCodeAsync(CancellationToken ct = default) =>
		Run(async () => await _client.Rpc<string>("create_invite_code", null) ?? throw new FriendsException(FriendsError.Unknown));

	public Task<Friend> AcceptInviteCodeAsync(string code, CancellationToken ct = default) => Run(async () =>
	{
		if (!InviteCode.IsValid(code)) throw new FriendsException(FriendsError.InvalidCode);
		var friendId = await _client.Rpc<Guid>("accept_invite_code",
			new Dictionary<string, object> { ["p_code"] = InviteCode.Normalize(code) });
		Changed?.Invoke(this, EventArgs.Empty);
		var friends = await GetFriendsAsync(ct);
		return friends.FirstOrDefault(f => f.UserId == friendId.ToString())
			?? new Friend(friendId.ToString(), "", null);
	});

	public Task RemoveFriendAsync(string friendId, CancellationToken ct = default) => Run(async () =>
	{
		await _client.Rpc("remove_friend", new Dictionary<string, object> { ["p_friend"] = friendId });
		Changed?.Invoke(this, EventArgs.Empty);
		return true;
	});

	public Task<string> GetMyNameAsync(CancellationToken ct = default) => Run(async () =>
	{
		var me = RequireUser();
		var row = (await _client.From<ProfileRemoteRow>().Filter("id", Operator.Equals, me).Get(ct)).Models.FirstOrDefault();
		return row?.DisplayName ?? "";
	});

	public Task SetMyNameAsync(string name, CancellationToken ct = default) => Run(async () =>
	{
		var row = new ProfileRemoteRow
		{
			Id = Guid.Parse(RequireUser()),
			DisplayName = name.Trim() is { Length: > 40 } n ? n[..40] : name.Trim(),
			UpdatedAt = _clock.UtcNow,
		};
		await _client.From<ProfileRemoteRow>().Update(row, cancellationToken: ct);
		return true;
	});

	// --- povzbuzení ---

	public Task SendCheerAsync(string friendId, string emoji, CancellationToken ct = default) => Run(async () =>
	{
		var row = new CheerRemoteRow
		{
			Id = Guid.NewGuid(),
			FromUser = Guid.Parse(RequireUser()),
			ToUser = Guid.Parse(friendId),
			Emoji = emoji,
		};
		await _client.From<CheerRemoteRow>().Insert(row,
			new Supabase.Postgrest.QueryOptions { Returning = Supabase.Postgrest.QueryOptions.ReturnType.Minimal }, ct);
		return true;
	});

	public Task<IReadOnlyList<Cheer>> GetUnseenCheersAsync(CancellationToken ct = default) => Run(async () =>
	{
		if (!_account.IsSignedIn) return (IReadOnlyList<Cheer>)[];
		var me = RequireUser();
		var rows = (await _client.From<CheerRemoteRow>()
			.Filter("to_user", Operator.Equals, me)
			.Filter<string?>("seen_at", Operator.Is, null)
			.Order("created_at", Ordering.Descending)
			.Limit(20)
			.Get(ct)).Models;
		if (rows.Count == 0) return (IReadOnlyList<Cheer>)[];
		var names = await NamesAsync(rows.Select(r => r.FromUser).Distinct(), ct);
		return rows.Select(r => ToCheer(r, names)).ToList();
	});

	public Task MarkCheersSeenAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) => Run(async () =>
	{
		if (ids.Count == 0) return true;
		await _client.From<CheerRemoteRow>()
			.Filter("id", Operator.In, ids.Select(i => (object)i.ToString()).ToList())
			.Set(c => c.SeenAt!, _clock.UtcNow)
			.Update(new Supabase.Postgrest.QueryOptions { Returning = Supabase.Postgrest.QueryOptions.ReturnType.Minimal }, ct);
		return true;
	});

	private async Task<Dictionary<Guid, string>> NamesAsync(IEnumerable<Guid> ids, CancellationToken ct)
	{
		var list = ids.Select(i => (object)i.ToString()).ToList();
		var profiles = (await _client.From<ProfileRemoteRow>().Filter("id", Operator.In, list).Get(ct)).Models;
		return profiles.ToDictionary(p => p.Id, p => p.DisplayName);
	}

	private static Cheer ToCheer(CheerRemoteRow r, IReadOnlyDictionary<Guid, string> names) =>
		new(r.Id, r.FromUser.ToString(), names.GetValueOrDefault(r.FromUser, ""), r.Emoji, r.CreatedAt);

	// --- živé změny (Realtime): když přítel začne/ukončí půst, přijde událost a seznam se obnoví ---

	public async Task StartLiveAsync()
	{
		if (!_account.IsSignedIn) return;
		await _liveGate.WaitAsync();
		try
		{
			if (_statusChannel is not null && _cheerChannel is not null) return;
			if (_client.Auth.CurrentSession?.AccessToken is { } token)
				_client.Realtime.SetAuth(token); // změny se doručují podle RLS přihlášeného uživatele
			await _client.Realtime.ConnectAsync();
			_statusChannel ??= await _client.From<StatusRemoteRow>()
				.On(PostgresChangesOptions.ListenType.All, OnStatusChange);
			_cheerChannel ??= await _client.From<CheerRemoteRow>()
				.On(PostgresChangesOptions.ListenType.Inserts, OnCheerInsert);
			DebugLog.Write("friends", "live on");
		}
		catch (Exception ex)
		{
			_log.LogInformation(ex, "Realtime unavailable");
			DebugLog.Write("friends", $"live failed: {ex.Message}");
		}
		finally { _liveGate.Release(); }
	}

	public async Task StopLiveAsync()
	{
		await _liveGate.WaitAsync();
		try
		{
			foreach (var channel in new[] { _statusChannel, _cheerChannel })
			{
				if (channel is null) continue;
				channel.Unsubscribe();
				_client.Realtime.Remove(channel);
			}
			_statusChannel = _cheerChannel = null;
		}
		catch (Exception ex) { _log.LogInformation(ex, "Realtime stop failed"); }
		finally { _liveGate.Release(); }
	}

	private void OnStatusChange(object sender, PostgresChangesResponse change)
	{
		var row = change.Model<StatusRemoteRow>();
		if (row is not null && row.UserId.ToString() == _account.UserId) return; // můj vlastní stav
		DebugLog.Write("friends", "status changed");
		Changed?.Invoke(this, EventArgs.Empty);
	}

	private async void OnCheerInsert(object sender, PostgresChangesResponse change)
	{
		try
		{
			var row = change.Model<CheerRemoteRow>();
			if (row is null || row.ToUser.ToString() != _account.UserId) return; // jen přijatá, ne odeslaná
			DebugLog.Write("friends", $"cheer received {row.Emoji}");
			var names = await NamesAsync([row.FromUser], CancellationToken.None);
			CheerReceived?.Invoke(this, ToCheer(row, names));
		}
		catch (Exception ex) { _log.LogWarning(ex, "Handling incoming cheer failed"); }
	}

	// --- pomocné ---

	private string RequireUser() => _account.UserId ?? throw new FriendsException(FriendsError.NotSignedIn);

	private static FriendStatus ToStatus(StatusRemoteRow s) =>
		new(s.IsFasting, s.FastStartedAt, s.TargetMinutes, s.CurrentStreak, s.UpdatedAt);

	private static bool Log(PostgrestException ex)
	{
		DebugLog.Write("friends", $"Postgrest {ex.StatusCode}: {ex.Message} | {ex.Content}");
		return true;
	}

	/// <summary>Převede chyby sítě/serveru na <see cref="FriendsException"/> s důvodem pro UI.</summary>
	private async Task<T> Run<T>(Func<Task<T>> action)
	{
		try { return await action(); }
		catch (FriendsException) { throw; }
		catch (PostgrestException ex) when (Log(ex)) { throw Map(ex); }
		catch (Exception ex) when (ex is HttpRequestException || ex.InnerException is HttpRequestException)
		{ throw new FriendsException(FriendsError.Network, ex); }
		catch (Exception ex)
		{
			_log.LogWarning(ex, "Friends request failed");
			DebugLog.Write("friends", $"{ex.GetType().Name}: {ex.Message}");
			throw new FriendsException(FriendsError.Unknown, ex);
		}
	}

	// Funkce v databázi hlásí důvod v textu chyby (raise exception 'invalid_code' / 'own_code').
	private static FriendsException Map(PostgrestException ex) =>
		ex.Content?.Contains("own_code") == true ? new FriendsException(FriendsError.OwnCode, ex)
		: ex.Content?.Contains("invalid_code") == true ? new FriendsException(FriendsError.InvalidCode, ex)
		: new FriendsException(FriendsError.Unknown, ex);
}
