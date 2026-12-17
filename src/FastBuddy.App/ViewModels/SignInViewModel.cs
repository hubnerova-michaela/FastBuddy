using System.Net.Mail;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FastBuddy.App.Resources.Localization;
using FastBuddy.App.Services;
using FastBuddy.App.Services.Account;

namespace FastBuddy.App.ViewModels;

/// <summary>Přihlášení ve dvou krocích: e-mail → 6místný kód.</summary>
public sealed partial class SignInViewModel(IAccountService account, INavigationService nav)
	: ObservableObject, IQueryAttributable
{
	// Přihlášení i založení účtu je stejný krok (kód e-mailem); liší se jen nadpis a úvodní text.
	[ObservableProperty] public partial string PageTitle { get; set; } = AppResources.SignIn_Title;
	[ObservableProperty] public partial string Intro { get; set; } = AppResources.SignIn_Intro;

	public void ApplyQueryAttributes(IDictionary<string, object> query)
	{
		var register = query.TryGetValue("mode", out var mode) && mode as string == "register";
		PageTitle = register ? AppResources.SignIn_TitleRegister : AppResources.SignIn_Title;
		Intro = register ? AppResources.SignIn_IntroRegister : AppResources.SignIn_Intro;
	}

	private const int ResendSeconds = 60;
	private IDispatcherTimer? _timer;
	private int _resendLeft;

	// Adresa, na kterou kód opravdu odešel. Pole s e-mailem se v kroku s kódem jen skryje
	// a klávesnice do něj může dál psát, proto se při ověření nečte znovu z něj.
	private string _sentTo = "";

	[ObservableProperty, NotifyPropertyChangedFor(nameof(IsEmailStep))]
	public partial bool IsCodeStep { get; set; }

	public bool IsEmailStep => !IsCodeStep;

	[ObservableProperty] public partial string? Email { get; set; }
	[ObservableProperty] public partial string? Code { get; set; }
	[ObservableProperty] public partial string? Error { get; set; }
	[ObservableProperty] public partial string CodeSentText { get; set; } = "";

	[ObservableProperty, NotifyCanExecuteChangedFor(nameof(SendCodeCommand), nameof(VerifyCommand), nameof(ResendCommand))]
	public partial bool IsBusy { get; set; }

	[ObservableProperty, NotifyCanExecuteChangedFor(nameof(ResendCommand))]
	public partial string ResendText { get; set; } = AppResources.SignIn_Resend;

	private bool CanResend => !IsBusy && _resendLeft <= 0;
	private bool NotBusy => !IsBusy;

	[RelayCommand(CanExecute = nameof(NotBusy))]
	private async Task SendCodeAsync()
	{
		Error = null;
		if (!IsValidEmail(Email))
		{
			Error = AppResources.SignIn_ErrorEmail;
			return;
		}
		await SendCodeToAsync(Email!.Trim());
	}

	private async Task SendCodeToAsync(string email)
	{
		Error = null;
		if (await RunAsync(() => account.SendCodeAsync(email)))
		{
			_sentTo = email;
			CodeSentText = string.Format(AppResources.SignIn_CodeSent, email);
			Code = null;
			IsCodeStep = true;
			StartResendCountdown();
		}
	}

	[RelayCommand(CanExecute = nameof(NotBusy))]
	private async Task VerifyAsync()
	{
		Error = null;
		var code = new string((Code ?? "").Where(char.IsDigit).ToArray());
		if (code.Length != 6)
		{
			Error = AppResources.SignIn_ErrorCode;
			return;
		}
		if (await RunAsync(() => account.VerifyCodeAsync(_sentTo, code)))
			await nav.GoBackAsync();
	}

	[RelayCommand(CanExecute = nameof(CanResend))]
	private Task ResendAsync() => SendCodeToAsync(_sentTo);

	[RelayCommand]
	private void ChangeEmail()
	{
		Error = null;
		Email = _sentTo;
		IsCodeStep = false;
	}

	private async Task<bool> RunAsync(Func<Task> action)
	{
		IsBusy = true;
		try
		{
			await action();
			return true;
		}
		catch (SignInException ex)
		{
			Error = ex.Message;
			return false;
		}
		catch (Exception)
		{
			Error = AppResources.SignIn_ErrorGeneric;
			return false;
		}
		finally
		{
			IsBusy = false;
		}
	}

	private void StartResendCountdown()
	{
		_resendLeft = ResendSeconds;
		UpdateResendText();
		_timer ??= CreateTimer();
		_timer.Start();
	}

	private IDispatcherTimer CreateTimer()
	{
		var t = Application.Current!.Dispatcher.CreateTimer();
		t.Interval = TimeSpan.FromSeconds(1);
		t.Tick += (_, _) =>
		{
			_resendLeft--;
			UpdateResendText();
			if (_resendLeft <= 0) t.Stop();
		};
		return t;
	}

	private void UpdateResendText() =>
		ResendText = _resendLeft > 0 ? string.Format(AppResources.SignIn_ResendIn, _resendLeft) : AppResources.SignIn_Resend;

	private static bool IsValidEmail(string? email)
	{
		if (string.IsNullOrWhiteSpace(email)) return false;
		try { return new MailAddress(email.Trim()).Address == email.Trim() && email.Contains('.'); }
		catch (FormatException) { return false; }
	}
}
