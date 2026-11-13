using System.Globalization;
using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Models;
using FastBuddy.Core.Sync;
using Supabase.Postgrest;
using static Supabase.Postgrest.Constants;

namespace FastBuddy.App.Services.Sync;

/// <summary>Vzdálené úložiště půstů v Supabase (Postgrest). Přístup hlídá RLS – vidím jen svoje.</summary>
public sealed class SupabaseFastStore(Supabase.Client client, ICurrentUser user, IClock clock) : IRemoteFastStore
{
	private const int PageSize = 500;

	public async Task UpsertAsync(IReadOnlyList<Fast> fasts, CancellationToken ct)
	{
		await EnsureFreshSessionAsync();
		var rows = fasts.Select(FastRemoteRow.From).ToList();
		await client.From<FastRemoteRow>().Upsert(rows,
			new QueryOptions { OnConflict = "id", Returning = QueryOptions.ReturnType.Minimal }, ct);
	}

	public async Task<IReadOnlyList<RemoteFast>> PullAsync(DateTimeOffset? since, CancellationToken ct)
	{
		await EnsureFreshSessionAsync();
		var result = new List<RemoteFast>();
		var cursor = since;
		while (true)
		{
			var query = client.From<FastRemoteRow>().Order("server_updated_at", Ordering.Ascending).Limit(PageSize);
			if (cursor is { } c)
				query = query.Filter("server_updated_at", Operator.GreaterThan,
					c.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture));
			var page = (await query.Get(ct)).Models;
			result.AddRange(page.Select(r => new RemoteFast(r.ToFast(), r.ServerUpdatedAt)));
			if (page.Count < PageSize) return result;
			cursor = page[^1].ServerUpdatedAt;
		}
	}

	public async Task UpsertStatusAsync(PublicStatus status, CancellationToken ct)
	{
		await EnsureFreshSessionAsync();
		var row = new StatusRemoteRow
		{
			UserId = Guid.Parse(user.UserId),
			IsFasting = status.IsFasting,
			FastStartedAt = status.FastStartedAt?.ToUniversalTime(),
			TargetMinutes = status.TargetMinutes,
			CurrentStreak = status.CurrentStreak,
			UpdatedAt = clock.UtcNow,
		};
		await client.From<StatusRemoteRow>().Upsert(row,
			new QueryOptions { OnConflict = "user_id", Returning = QueryOptions.ReturnType.Minimal }, ct);
	}

	// Po delší době v pozadí může být přístupový token prošlý – obnovíme ho dřív, než narazíme na 401.
	private async Task EnsureFreshSessionAsync()
	{
		var token = client.Auth.CurrentSession?.AccessToken;
		if (token is not null && TokenExpiry(token) is { } exp && exp <= DateTimeOffset.UtcNow.AddMinutes(1))
			await client.Auth.RefreshSession();
	}

	/// <summary>Čas vypršení z JWT (claim „exp“), null když nejde přečíst.</summary>
	private static DateTimeOffset? TokenExpiry(string jwt)
	{
		try
		{
			var payload = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
			payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
			using var doc = System.Text.Json.JsonDocument.Parse(Convert.FromBase64String(payload));
			return DateTimeOffset.FromUnixTimeSeconds(doc.RootElement.GetProperty("exp").GetInt64());
		}
		catch (Exception) { return null; }
	}
}
