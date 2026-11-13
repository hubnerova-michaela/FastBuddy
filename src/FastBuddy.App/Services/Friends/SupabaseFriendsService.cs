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
		};
	}

	public event EventHandler? Changed;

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

	// --- živé změny (Realtime): když přítel začne/ukončí půst, přijde událost a seznam se obnoví ---

	public async Task StartLiveAsync()
	{
		if (!_account.IsSignedIn) return;
		await _liveGate.WaitAsync();
		try
		{
			if (_statusChannel is not null) return;
			if (_client.Auth.CurrentSession?.AccessToken is { } token)
				_client.Realtime.SetAuth(token); // změny se doručují podle RLS přihlášeného uživatele
			await _client.Realtime.ConnectAsync();
			_statusChannel = await _client.From<StatusRemoteRow>()
				.On(PostgresChangesOptions.ListenType.All, OnStatusChange);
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
			if (_statusChannel is null) return;
			_statusChannel.Unsubscribe();
			_client.Realtime.Remove(_statusChannel);
			_statusChannel = null;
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
