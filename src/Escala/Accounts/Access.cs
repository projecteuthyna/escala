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

    /// <summary>Messages, for anyone signed in. They are for members, which is checked where they are served.</summary>
    public static bool MayUseMessages(ClaimsPrincipal user) => SignedIn(user);

    /// <summary>Asking to become a member, and what members have: anyone signed in.</summary>
    public static bool MayBecomeAMember(ClaimsPrincipal user) => SignedIn(user);

    /// <summary>Saying who is a member.</summary>
    public static bool MayKeepTheMembership(ClaimsPrincipal user) => Holds(user, Roles.Admin);

    /// <summary>Saying how to join a Board meeting on Zoom.</summary>
    public static bool MayKeepTheMeetings(ClaimsPrincipal user) => Holds(user, Roles.Admin);

    private static bool SignedIn(ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true;

    private static bool Holds(ClaimsPrincipal user, string role) => SignedIn(user) && user.HasClaim(SignIn.Claims.Role, role);
}
