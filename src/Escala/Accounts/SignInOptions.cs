namespace Escala.Accounts;

/// <summary>Where people sign in: Escala's own Microsoft Entra External ID tenant, and the app's registration in it.</summary>
public sealed class SignInOptions
{
    public string Host { get; set; } = "";
    public string TenantId { get; set; } = "";
    public string ClientId { get; set; } = "";

    /// <summary>The registration's secret. It comes from the vault, never from a file.</summary>
    public string ClientSecret { get; set; } = "";

    public string Authority => $"https://{Host}/{TenantId}/v2.0";
}

/// <summary>Where the keys that seal the session cookie are kept, so a restart doesn't sign everyone out.</summary>
public sealed class SessionKeyOptions
{
    /// <summary>The vault key that wraps each stored key. Left empty, stored keys are not wrapped: for tests and a laptop only.</summary>
    public string VaultKey { get; set; } = "";
}
