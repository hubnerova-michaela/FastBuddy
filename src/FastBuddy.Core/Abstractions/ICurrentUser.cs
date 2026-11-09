namespace FastBuddy.Core.Abstractions;

/// <summary>
/// Kdo je aktuální uživatel. Teď vrací stabilní lokální id zařízení;
/// po přidání Supabase Auth ho nahradí implementace vracející auth.uid().
/// </summary>
public interface ICurrentUser
{
    string UserId { get; }
    bool IsAuthenticated { get; }
}
