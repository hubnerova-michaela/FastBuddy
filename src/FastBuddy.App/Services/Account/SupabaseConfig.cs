namespace FastBuddy.App.Services.Account;

/// <summary>
/// Připojení k projektu Supabase „fastbuddy“. Publishable klíč je veřejný (patří do aplikace);
/// přístup k datům hlídá RLS v databázi. Secret/service_role klíč sem nikdy nepatří.
/// </summary>
public static class SupabaseConfig
{
	public const string Url = "https://xvwxylqhfcznvyvzgdfi.supabase.co";
	public const string PublishableKey = "sb_publishable_JoWxbytN6WxM-YJWnYwfhg_MKWy7DbH";
}
