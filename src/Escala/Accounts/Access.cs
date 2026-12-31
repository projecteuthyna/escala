using System.Security.Claims;
using Escala.Surveys;

namespace Escala.Accounts;

/// <summary>
/// What a signed-in account may do. The tenant says who runs the site, by the
/// roles an account holds there. The app's database says what everyone else
/// may do, by the capabilities an account has been given. This says what each
/// role and each capability allows, and is the only place that does.
/// </summary>
public static class Access
{
    /// <summary>The roles on the app's registration in the tenant, by the value each has there.</summary>
    public static class Roles
    {
        public const string Admin = "Admin";
    }

    /// <summary>The admin pages: the accounts and who is a member, the invitation codes, the surveys' results, and how the site is doing.</summary>
    public static bool MayAdminister(ClaimsPrincipal user) => Holds(user, Roles.Admin);

    /// <summary>Asking to become a member: anyone signed in.</summary>
    public static bool MayBecomeAMember(ClaimsPrincipal user) => SignedIn(user);

    /// <summary>Saying how to join a Board meeting on Zoom.</summary>
    public static bool MayKeepTheMeetings(ClaimsPrincipal user) => Holds(user, Roles.Admin);

    /// <summary>Messages, and being found there by neighbors: a member who has turned it on.</summary>
    public static bool MayUseMessages(AccountStanding? account) => Has(account, Capabilities.Member) && account!.Messages;

    /// <summary>Having a phone the app can tell of something new.</summary>
    public static bool MayBeToldByPhone(AccountStanding? account) => Has(account, Capabilities.Member);

    /// <summary>What a meeting's page has beyond its date: the agenda, the papers, how to join it.</summary>
    public static bool MaySeeTheMeetings(AccountStanding? account) => Has(account, Capabilities.Member);

    /// <summary>The archive of the meetings' documents, and searching it.</summary>
    public static bool MayUseTheArchive(AccountStanding? account) => Has(account, Capabilities.Member);

    /// <summary>The stories in News.</summary>
    public static bool MayReadTheNews(AccountStanding? account) => Has(account, Capabilities.Member);

    /// <summary>A story that isn't out yet, for a member who is an admin too.</summary>
    public static bool MaySeeDrafts(ClaimsPrincipal user) => Holds(user, Roles.Admin);

    /// <summary>What the app keeps of whoever is asking, or null where it keeps nothing of them or they aren't signed in.</summary>
    public static async Task<AccountStanding?> StandingAsync(HttpContext context, CancellationToken cancellationToken) =>
        SignedIn(context.User) && SurveyEndpoints.AccountOf(context.User) is { } account && context.RequestServices.GetService<AccountStore>() is { } accounts
            ? await accounts.FindAsync(account, cancellationToken)
            : null;

    private static bool Has(AccountStanding? account, string capability) => account?.Capabilities.Contains(capability) == true;

    private static bool SignedIn(ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true;

    private static bool Holds(ClaimsPrincipal user, string role) => SignedIn(user) && user.HasClaim(SignIn.Claims.Role, role);
}
