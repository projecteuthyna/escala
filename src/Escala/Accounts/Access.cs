using System.Security.Claims;

namespace Escala.Accounts;

/// <summary>
/// What a signed-in account may do. The tenant says which roles an account
/// holds; this says what each role allows, and is the only place that does.
/// </summary>
public static class Access
{
    /// <summary>The roles on the app's registration in the tenant, by the value each has there.</summary>
    public static class Roles
    {
        public const string Admin = "Admin";
    }

    /// <summary>The survey's results, and what can be done about misuse.</summary>
    public static bool MaySeeResults(ClaimsPrincipal user) => Holds(user, Roles.Admin);

    /// <summary>The governance section, while it is being written.</summary>
    public static bool MaySeeGovernance(ClaimsPrincipal user) => Holds(user, Roles.Admin);

    /// <summary>Messages, while they are being tried out.</summary>
    public static bool MayUseMessages(ClaimsPrincipal user) => Holds(user, Roles.Admin);

    /// <summary>Asking to become a member, and what members have, while it is being tried out.</summary>
    public static bool MayBecomeAMember(ClaimsPrincipal user) => Holds(user, Roles.Admin);

    /// <summary>Saying who is a member.</summary>
    public static bool MayKeepTheMembership(ClaimsPrincipal user) => Holds(user, Roles.Admin);

    private static bool Holds(ClaimsPrincipal user, string role) =>
        user.Identity?.IsAuthenticated == true && user.HasClaim(SignIn.Claims.Role, role);
}
