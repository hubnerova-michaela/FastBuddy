using FastBuddy.App.Resources.Localization;
using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Sync;
using FastBuddy.Data;
using Microsoft.Extensions.Logging;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;
using Supabase.Gotrue.Interfaces;
using static Supabase.Gotrue.Constants;

namespace FastBuddy.App.Services.Account;

public interface IAccountService
{
	/// <summary>Id účtu v Supabase (auth.uid), null = nepřihlášen.</summary>
	string? UserId { get; }
	string? Email { get; }
	bool IsSignedIn => UserId is not null;

	/// <summary>Změna přihlášení (po převzetí lokálních půstů). Může přijít z vlákna na pozadí.</summary>
	event EventHandler? SignedInChanged;

	/// <summary>Obnoví přihlášení na pozadí (refresh tokenu); bez sítě nevadí.</summary>
	Task InitializeAsync();

	Task SendCodeAsync(string email);
	Task VerifyCodeAsync(string email, string code);

	/// <summary>
	/// Odhlásí a smaže z telefonu data účtu (zůstávají na serveru, po přihlášení se stáhnou).
	/// Zálohu před odhlášením řeší volající.
	/// </summary>
	Task SignOutAsync();
}

/// <summary>Chyba přihlášení s textem pro uživatele.</summary>
public sealed class SignInException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Přihlášení e-mailem s 6místným kódem (Supabase Auth, OTP).
/// Při přihlášení se lokální půsty převedou na účet (a pak se nahrají).
/// Při odhlášení se data účtu z telefonu smažou (telefon je pak čistý pro jiný účet).
/// Když server přihlášení zruší sám (vypršení), půsty se naopak převedou na lokálního
/// uživatele, aby se neztratily neodeslané změny.
/// </summary>
public sealed class AccountService : IAccountService
{
	private readonly Supabase.Client _client;
	private readonly IFastRepository _repo;
	private readonly LocalUser _local;
	private readonly IKeyValueStore _store;
	private readonly ILogger<AccountService> _log;
	private readonly SemaphoreSlim _gate = new(1, 1);
	private string? _userId;

	public AccountService(Supabase.Client client, IFastRepository repo, LocalUser local, IKeyValueStore store,
		ILogger<AccountService> log)
	{
		_client = client;
		_repo = repo;
		_local = local;
		_store = store;
		_log = log;

		// Uložené přihlášení načteme hned (bez sítě), aby UI od začátku ukazovalo data účtu.
		_client.Auth.LoadSession();
		_userId = _client.Auth.CurrentUser?.Id;
		_client.Auth.AddStateChangedListener(OnAuthStateChanged);
	}

	public string? UserId => _userId;
	public string? Email => _client.Auth.CurrentUser?.Email;
	public event EventHandler? SignedInChanged;

	public async Task InitializeAsync()
	{
		try { await _client.InitializeAsync(); }
		catch (Exception ex) { _log.LogInformation(ex, "Supabase init failed (offline?)"); }
	}

	public async Task SendCodeAsync(string email)
	{
		try
		{
			await _client.Auth.SignInWithOtp(new SignInWithPasswordlessEmailOptions(email.Trim()) { ShouldCreateUser = true });
		}
		catch (Exception ex) { throw Translate(ex); }
	}

	public async Task VerifyCodeAsync(string email, string code)
	{
		Session? session;
		try { session = await _client.Auth.VerifyOTP(email.Trim(), code.Trim(), EmailOtpType.Email); }
		catch (GotrueException first) when (first.StatusCode is 401 or 403 || first.ErrorCode == "otp_expired")
		{
			// Při úplně prvním přihlášení Supabase účet zakládá a kód je typu „signup“.
			try { session = await _client.Auth.VerifyOTP(email.Trim(), code.Trim(), EmailOtpType.Signup); }
			catch (Exception) { throw Translate(first); }
		}
		catch (Exception ex) { throw Translate(ex); }
		if (session?.User?.Id is null)
			throw new SignInException(AppResources.SignIn_ErrorCode);
		await ApplyUserAsync(session.User.Id); // nečekáme na událost – UI má výsledek hned
	}

	public async Task SignOutAsync()
	{
		// Nejdřív smazat data účtu z telefonu, teprve pak odhlásit u serveru – odhlášení vyvolá
		// událost SignedOut, která by jinak stihla půsty převést na lokálního uživatele.
		await ApplyUserAsync(null, forgetPrevious: true);
		try { await _client.Auth.SignOut(); }
		catch (Exception ex) { _log.LogInformation(ex, "Remote sign-out failed; signed out locally"); }
	}

	private async void OnAuthStateChanged(IGotrueClient<User, Session> sender, AuthState state)
	{
		try
		{
			if (state is AuthState.SignedIn or AuthState.SignedOut)
				await ApplyUserAsync(sender.CurrentUser?.Id);
		}
		catch (Exception ex) { _log.LogError(ex, "Handling auth state {State} failed", state); }
	}

	/// <summary>
	/// Přepne aktivního uživatele a převede k němu lokální půsty.
	/// <paramref name="forgetPrevious"/>: data předchozího účtu z telefonu smazat místo převodu.
	/// </summary>
	private async Task ApplyUserAsync(string? newUserId, bool forgetPrevious = false)
	{
		await _gate.WaitAsync();
		try
		{
			if (newUserId == _userId) return;
			var from = _userId ?? _local.UserId;
			var to = newUserId ?? _local.UserId;
			if (forgetPrevious && _userId is { } previous)
			{
				var removed = await _repo.DeleteOwnedAsync(previous);
				// Bez checkpointu se po dalším přihlášení stáhne celá historie znovu.
				await _store.SetAsync(SyncEngine.CheckpointKey(previous), null);
				_log.LogInformation("Signed out; {Count} fasts removed from this phone", removed);
			}
			else
			{
				var moved = await _repo.AdoptAsync(from, to);
				_log.LogInformation("Account changed; {Count} fasts moved", moved);
			}
			_userId = newUserId;
		}
		finally { _gate.Release(); }
		SignedInChanged?.Invoke(this, EventArgs.Empty);
	}

	private static SignInException Translate(Exception ex)
	{
		Helpers.DebugLog.Write("auth", ex is GotrueException g
			? $"Gotrue {g.StatusCode} reason={g.Reason} code={g.ErrorCode}: {g.Message} | {g.Content}"
			: $"{ex.GetType().Name}: {ex.Message}");
		return Map(ex);
	}

	private static SignInException Map(Exception ex) => ex switch
	{
		SignInException s => s,
		GotrueException { Reason: FailureHint.Reason.UserTooManyRequests } or GotrueException { StatusCode: 429 }
			=> new SignInException(AppResources.SignIn_ErrorTooMany, ex),
		GotrueException { Reason: FailureHint.Reason.Offline or FailureHint.Reason.NetworkError } or HttpRequestException
			=> new SignInException(AppResources.SignIn_ErrorNetwork, ex),
		GotrueException { Reason: FailureHint.Reason.UserBadEmailAddress }
			=> new SignInException(AppResources.SignIn_ErrorEmail, ex),
		GotrueException { StatusCode: 403 or 401 } or GotrueException { ErrorCode: "otp_expired" }
			=> new SignInException(AppResources.SignIn_ErrorCode, ex),
		_ => new SignInException(AppResources.SignIn_ErrorGeneric, ex),
	};
}

/// <summary>Aktuální uživatel pro doménu: účet, pokud je přihlášen, jinak lokální id zařízení.</summary>
public sealed class AppUser(IAccountService account, LocalUser local) : ICurrentUser
{
	public string UserId => account.UserId ?? local.UserId;
	public bool IsAuthenticated => account.UserId is not null;
}
