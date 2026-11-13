using System.Text.Json.Serialization;
using FastBuddy.Core.Models;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace FastBuddy.App.Services.Sync;

/// <summary>Řádek tabulky <c>public.fasts</c> v Supabase.</summary>
[Table("fasts")]
public sealed class FastRemoteRow : BaseModel
{
	[PrimaryKey("id", true)] public Guid Id { get; set; }
	[Column("owner_id")] public Guid OwnerId { get; set; }
	[Column("plan_type")] public int PlanType { get; set; }
	[Column("target_minutes")] public int TargetMinutes { get; set; }
	[Column("started_at")] public DateTimeOffset StartedAt { get; set; }
	[Column("ended_at", JsonIgnoreCondition.Never)] public DateTimeOffset? EndedAt { get; set; }
	[Column("note", JsonIgnoreCondition.Never)] public string? Note { get; set; }
	[Column("created_at")] public DateTimeOffset CreatedAt { get; set; }
	[Column("updated_at")] public DateTimeOffset UpdatedAt { get; set; }
	[Column("is_deleted")] public bool IsDeleted { get; set; }
	// Nastavuje server (trigger) – klient ho nikdy neposílá.
	[Column("server_updated_at", JsonIgnoreCondition.Never, true, true)] public DateTimeOffset ServerUpdatedAt { get; set; }

	public static FastRemoteRow From(Fast f) => new()
	{
		Id = f.Id,
		OwnerId = Guid.Parse(f.OwnerId),
		PlanType = (int)f.PlanType,
		TargetMinutes = f.TargetMinutes,
		StartedAt = f.StartedAt.ToUniversalTime(),
		EndedAt = f.EndedAt?.ToUniversalTime(),
		Note = f.Note,
		CreatedAt = f.CreatedAt.ToUniversalTime(),
		UpdatedAt = f.UpdatedAt.ToUniversalTime(),
		IsDeleted = f.IsDeleted,
	};

	public Fast ToFast() => new()
	{
		Id = Id,
		OwnerId = OwnerId.ToString(),
		PlanType = (FastPlanType)PlanType,
		TargetMinutes = TargetMinutes,
		StartedAt = StartedAt.ToUniversalTime(),
		EndedAt = EndedAt?.ToUniversalTime(),
		Note = Note,
		CreatedAt = CreatedAt.ToUniversalTime(),
		UpdatedAt = UpdatedAt.ToUniversalTime(),
		IsDeleted = IsDeleted,
		SyncState = SyncState.Synced,
	};
}

/// <summary>Řádek tabulky <c>public.statuses</c> – co o mně vidí přátelé.</summary>
[Table("statuses")]
public sealed class StatusRemoteRow : BaseModel
{
	[PrimaryKey("user_id", true)] public Guid UserId { get; set; }
	[Column("is_fasting")] public bool IsFasting { get; set; }
	[Column("fast_started_at", JsonIgnoreCondition.Never)] public DateTimeOffset? FastStartedAt { get; set; }
	[Column("target_minutes", JsonIgnoreCondition.Never)] public int? TargetMinutes { get; set; }
	[Column("current_streak")] public int CurrentStreak { get; set; }
	[Column("updated_at")] public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Řádek tabulky <c>public.profiles</c> (jen sloupce, které aplikace čte/mění).</summary>
[Table("profiles")]
public sealed class ProfileRemoteRow : BaseModel
{
	[PrimaryKey("id", false)] public Guid Id { get; set; }
	[Column("display_name")] public string DisplayName { get; set; } = "";
	[Column("updated_at")] public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Řádek tabulky <c>public.friendships</c> (jen čtení; zakládá se přes RPC).</summary>
[Table("friendships")]
public sealed class FriendshipRemoteRow : BaseModel
{
	[Column("user_id")] public Guid UserId { get; set; }
	[Column("friend_id")] public Guid FriendId { get; set; }
}

/// <summary>Řádek tabulky <c>public.cheers</c> – povzbuzení mezi přáteli.</summary>
[Table("cheers")]
public sealed class CheerRemoteRow : BaseModel
{
	[PrimaryKey("id", true)] public Guid Id { get; set; }
	[Column("from_user")] public Guid FromUser { get; set; }
	[Column("to_user")] public Guid ToUser { get; set; }
	[Column("emoji")] public string Emoji { get; set; } = "";
	// Čas vytvoření nastaví server.
	[Column("created_at", JsonIgnoreCondition.Never, true, true)] public DateTimeOffset CreatedAt { get; set; }
	[Column("seen_at", JsonIgnoreCondition.Never)] public DateTimeOffset? SeenAt { get; set; }
}
