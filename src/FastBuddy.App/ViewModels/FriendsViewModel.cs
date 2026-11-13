using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FastBuddy.App.Helpers;
using FastBuddy.App.Resources.Localization;
using FastBuddy.App.Services;
using FastBuddy.App.Services.Account;
using FastBuddy.Core.Abstractions;
using FastBuddy.Core.Friends;
using FastBuddy.Core.Sync;

namespace FastBuddy.App.ViewModels;

/// <summary>Jeden přítel v seznamu; texty se přepočítávají tikáním (čas půstu běží).</summary>
public sealed partial class FriendItem : ObservableObject
{
	public FriendItem(Friend friend, DateTimeOffset now)
	{
		UserId = friend.UserId;
		Name = string.IsNullOrWhiteSpace(friend.DisplayName) ? AppResources.Friends_NoName : friend.DisplayName;
		Initial = Name[..1].ToUpperInvariant();
		Status = friend.Status;
		Refresh(now);
	}

	public string UserId { get; }
	public string Name { get; }
	public string Initial { get; }
	public FriendStatus? Status { get; }

	[ObservableProperty] public partial string StatusText { get; set; } = "";
	[ObservableProperty] public partial double Progress { get; set; }
	[ObservableProperty] public partial bool IsFasting { get; set; }
	[ObservableProperty] public partial bool GoalReached { get; set; }
	[ObservableProperty] public partial string StreakText { get; set; } = "";

	public void Refresh(DateTimeOffset now)
	{
		IsFasting = Status?.IsFasting ?? false;
		GoalReached = Status?.GoalReached(now) ?? false;
		Progress = Status?.Progress(now) ?? 0;
		StreakText = Status is { CurrentStreakDays: > 0 } st ? $"🔥 {st.CurrentStreakDays}" : "";
		StatusText = Status switch
		{
			null => AppResources.Friends_StatusUnknown,
			{ IsFasting: false } => AppResources.Friends_StatusNotFasting,
			var s when GoalReached => string.Format(AppResources.Friends_StatusGoalReached, Format.Duration(s.Elapsed(now)!.Value)),
			var s => string.Format(AppResources.Friends_StatusFasting, Format.Duration(s.Elapsed(now)!.Value),
				Format.Duration(TimeSpan.FromMinutes(s.TargetMinutes ?? 0))),
		};
	}
}

/// <summary>Přijaté povzbuzení v seznamu.</summary>
public sealed record CheerItem(Guid Id, string Text, string Detail)
{
	public static CheerItem From(Cheer c) => new(c.Id, CheerText.Full(c.Emoji),
		$"{(string.IsNullOrWhiteSpace(c.FromName) ? AppResources.Friends_NoName : c.FromName)} · {Format.LocalTime(c.SentAt)}");
}

public sealed partial class FriendsViewModel : ObservableObject
{
	private const int MaxNameLength = 40;

	private readonly IFriendsService _friends;
	private readonly IAccountService _account;
	private readonly IClock _clock;
	private readonly INavigationService _nav;
	private readonly IDialogService _dialogs;
	private readonly ISyncService _sync;
	private IDispatcherTimer? _ticker;
	private bool _visible;

	public FriendsViewModel(IFriendsService friends, IAccountService account, IClock clock,
		INavigationService nav, IDialogService dialogs, ISyncService sync)
	{
		_friends = friends;
		_account = account;
		_clock = clock;
		_nav = nav;
		_dialogs = dialogs;
		_sync = sync;
		IsSignedIn = account.IsSignedIn;
		_account.SignedInChanged += (_, _) => MainThread.BeginInvokeOnMainThread(OnAccountChanged);
		// Živá změna (přítel začal/ukončil půst, nový přítel) → obnovit, pokud se na obrazovku zrovna díváš.
		_friends.Changed += (_, _) => MainThread.BeginInvokeOnMainThread(() =>
		{
			if (_visible) _ = LoadAsync(); // jinak se načte při příštím zobrazení
		});
		_friends.CheerReceived += (_, cheer) => MainThread.BeginInvokeOnMainThread(() =>
		{
			if (Cheers.Any(c => c.Id == cheer.Id)) return;
			Cheers.Insert(0, CheerItem.From(cheer));
			HasCheers = true;
		});
	}

	public ObservableCollection<FriendItem> Friends { get; } = [];
	public ObservableCollection<CheerItem> Cheers { get; } = [];

	[ObservableProperty] public partial bool IsSignedIn { get; set; }
	[ObservableProperty] public partial bool HasFriends { get; set; }
	[ObservableProperty] public partial bool HasCheers { get; set; }
	[ObservableProperty] public partial bool IsLoaded { get; set; }
	[ObservableProperty] public partial bool IsRefreshing { get; set; }
	[ObservableProperty] public partial bool IsBusy { get; set; }
	[ObservableProperty] public partial string MyName { get; set; } = "";
	[ObservableProperty] public partial string? InviteCode { get; set; }
	[ObservableProperty] public partial string EnteredCode { get; set; } = "";
	[ObservableProperty] public partial string? Message { get; set; }
	[ObservableProperty] public partial string? Error { get; set; }

	public bool HasInviteCode => !string.IsNullOrEmpty(InviteCode);
	public bool ShowEmpty => IsLoaded && !HasFriends;
	partial void OnIsLoadedChanged(bool value) => OnPropertyChanged(nameof(ShowEmpty));
	partial void OnHasFriendsChanged(bool value) => OnPropertyChanged(nameof(ShowEmpty));
	partial void OnInviteCodeChanged(string? value) => OnPropertyChanged(nameof(HasInviteCode));

	public async Task OnAppearingAsync()
	{
		_visible = true;
		if (!IsSignedIn) return;
		_ = _friends.StartLiveAsync();
		StartTicker();
		// Vždy znovu načíst: odebrání přítele ani nové přátelství živě nepřijde (jen změny stavu).
		await LoadAsync();
	}

	public void OnDisappearing()
	{
		_visible = false;
		_ticker?.Stop();
	}

	[RelayCommand]
	private async Task RefreshAsync()
	{
		try { await LoadAsync(); }
		finally { IsRefreshing = false; }
	}

	private async Task LoadAsync()
	{
		if (!IsSignedIn) return;
		try
		{
			var list = await _friends.GetFriendsAsync();
			// Někdo přijal můj kód → kód je spotřebovaný, nebudeme ho dál ukazovat.
			if (IsLoaded && list.Count > Friends.Count) InviteCode = null;
			var now = _clock.UtcNow;
			Friends.Clear();
			foreach (var f in list) Friends.Add(new FriendItem(f, now));
			HasFriends = Friends.Count > 0;
			var cheers = await _friends.GetUnseenCheersAsync();
			Cheers.Clear();
			foreach (var c in cheers) Cheers.Add(CheerItem.From(c));
			HasCheers = Cheers.Count > 0;
			if (string.IsNullOrEmpty(MyName)) MyName = await _friends.GetMyNameAsync();
			Error = null;
		}
		catch (FriendsException ex) { Error = Text(ex); }
		finally { IsLoaded = true; }
	}

	[RelayCommand]
	private Task SignInAsync() => _nav.GoToSignInAsync();

	[RelayCommand]
	private async Task EditNameAsync()
	{
		var name = await _dialogs.PromptAsync(AppResources.Friends_YourName, AppResources.Friends_NamePrompt, MyName, MaxNameLength);
		if (name is null || string.IsNullOrWhiteSpace(name) || name.Trim() == MyName) return;
		await Busy(async () =>
		{
			await _friends.SetMyNameAsync(name);
			MyName = name.Trim();
		});
	}

	[RelayCommand]
	private Task CreateCodeAsync() => Busy(async () => InviteCode = await _friends.CreateInviteCodeAsync());

	[RelayCommand]
	private async Task ShareCodeAsync()
	{
		if (InviteCode is not { } code) return;
		await Share.Default.RequestAsync(new ShareTextRequest
		{
			Title = AppResources.Friends_InviteTitle,
			Text = string.Format(AppResources.Friends_ShareMessage, code),
		});
	}

	[RelayCommand]
	private Task AddFriendAsync() => Busy(async () =>
	{
		var friend = await _friends.AcceptInviteCodeAsync(EnteredCode);
		EnteredCode = "";
		Message = string.IsNullOrWhiteSpace(friend.DisplayName)
			? AppResources.Friends_AddedNoName
			: string.Format(AppResources.Friends_Added, friend.DisplayName);
		_sync.RequestSync(); // můj stav se tím zapíše znovu → nový přítel mě hned uvidí
		await LoadAsync();
	});

	[RelayCommand]
	private async Task SendCheerAsync(FriendItem item)
	{
		var options = CheerKinds.Emojis.Select(e => (Emoji: e, Label: CheerText.Full(e))).ToList();
		var choice = await _dialogs.ActionSheetAsync(string.Format(AppResources.Cheer_SendTitle, item.Name), null,
			options.Select(o => o.Label).ToArray());
		var emoji = options.FirstOrDefault(o => o.Label == choice).Emoji;
		if (emoji is null) return;
		await Busy(async () =>
		{
			await _friends.SendCheerAsync(item.UserId, emoji);
			Message = string.Format(AppResources.Cheer_Sent, item.Name);
		});
	}

	[RelayCommand]
	private async Task DismissCheersAsync()
	{
		var ids = Cheers.Select(c => c.Id).ToList();
		Cheers.Clear();
		HasCheers = false;
		try { await _friends.MarkCheersSeenAsync(ids); }
		catch (FriendsException) { } // nevadí – příště se ukážou znovu
	}

	[RelayCommand]
	private async Task FriendOptionsAsync(FriendItem item)
	{
		var choice = await _dialogs.ActionSheetAsync(item.Name, AppResources.Friends_Remove);
		if (choice != AppResources.Friends_Remove) return;
		var ok = await _dialogs.ConfirmAsync(AppResources.Friends_Remove,
			string.Format(AppResources.Friends_RemoveConfirm, item.Name), AppResources.Friends_RemoveAccept);
		if (!ok) return;
		await Busy(async () =>
		{
			await _friends.RemoveFriendAsync(item.UserId);
			Friends.Remove(item);
			HasFriends = Friends.Count > 0;
		});
	}

	private async Task Busy(Func<Task> action)
	{
		if (IsBusy) return;
		IsBusy = true;
		Error = null;
		Message = null;
		try { await action(); }
		catch (FriendsException ex) { Error = Text(ex); }
		finally { IsBusy = false; }
	}

	private void OnAccountChanged()
	{
		IsSignedIn = _account.IsSignedIn;
		Friends.Clear();
		Cheers.Clear();
		HasFriends = HasCheers = false;
		IsLoaded = false;
		MyName = "";
		InviteCode = null;
		Message = Error = null;
		if (_visible && IsSignedIn) _ = OnAppearingAsync();
	}

	private void StartTicker()
	{
		if (_ticker is null)
		{
			_ticker = Application.Current!.Dispatcher.CreateTimer();
			_ticker.Interval = TimeSpan.FromSeconds(30);
			_ticker.Tick += (_, _) =>
			{
				var now = _clock.UtcNow;
				foreach (var f in Friends) f.Refresh(now);
			};
		}
		_ticker.Start();
	}

	private static string Text(FriendsException ex) => ex.Error switch
	{
		FriendsError.InvalidCode => AppResources.Friends_ErrorInvalidCode,
		FriendsError.OwnCode => AppResources.Friends_ErrorOwnCode,
		FriendsError.Network => AppResources.SignIn_ErrorNetwork,
		_ => AppResources.Friends_ErrorGeneric,
	};
}
