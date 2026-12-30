using Microsoft.AspNetCore.Authentication.JwtBearer;
using ModelContextProtocol.AspNetCore.Authentication;
using ModelContextProtocol.Authentication;
using ModelContextProtocol.Protocol;

namespace Escala.Connector;

/// <summary>How the connector introduces itself to the clients and agents that connect.</summary>
public static class ServerIdentity
{
    public const string Name = "inside-escala";
    public const string Title = "Inside Escala";
    public const string Description =
        "Inside Escala, the site for Escala Condominium: the dates in Governance and what each meeting's page says, " +
        "what the home page says is good to know, the question the home page asks, and the stories in News.";
    public const string Website = "https://insideescala.com/";

    /// <summary>What an agent is told when it connects, before it calls anything.</summary>
    public const string Instructions = """
        Inside Escala is the site for Escala Condominium. These tools keep the parts of it that change often:
        the dates in Governance, what the home page says is good to know, the question the home page asks, the
        stories in News, and which of the archive's documents may be opened. All but a new story is live on
        insideescala.com at once, so show the person you're working with the words before you keep them.

        Meetings: meetings lists every date with all that is kept of it. A date is a Board meeting, the annual
        meeting or the day nominations close, and is known by its day. set_meeting makes one or changes the one
        on that day, and changes only what you give it: leave a field out to keep it, and give an empty string
        or an empty list to clear it. Anyone may see what a date is, when it is and its line. Its place, agenda,
        parts, what was decided and how to join on Zoom are shown to members only, so nothing that should stay
        with members goes in line. A Board meeting with no agenda of its own shows the usual one
        (set_usual_agenda), and its minutes are in once it has decided. form and package are PDFs in the
        documents container, published there apart from this; give the path under site/.

        Write in the site's plain words, not the notice's or the package's. A summary of a report takes in what
        affects owners' homes, money or say, and leaves out only what could point to a particular person.
        Nothing here names an owner, a resident or a unit.

        Good to know: the home page shows one, the newest whose days take today in. Give from and until to
        show one for a while and let the one before it come back after.

        The home page's question: one question answered with one press, anonymously, with everyone's answers
        shown once enough are in. ask_home_question opens a new one and closes the one before it. A question's
        words and options can't be changed once it is open, since answers have been given to them; ask a new one.

        News: the stories are for members only, and so far they are what management sends: the newsletter, and
        its notices to the whole building. stories lists them. save_story makes a draft that only an admin sees
        on the site; give the person you're working with its page, and publish_story once they say yes.
        Our own words in a story are its headline and the line under it. They report what management did or
        said, in the site's plain words, and never speak for management: 'Management will close the roof garden
        for repairs.' and not 'Stay off the roof garden.' The rest is management's, and stays so: every
        paragraph and every date is kept as it was written, with nothing left out or put better. What was said
        above about names is for our own words about the meetings, so staff are named here where management
        names them. A notice on the Escala letterhead is one letter piece, and one that came as a plain message
        can be too; its form or other PDF goes in documents. A newsletter is a piece for each of its parts: a
        text for what is to be read, dates for its dates, reservations and events, a schedule for the concierge
        team, and contacts; with the PDF it was sent as in documents.

        The archive: archive_records lists the documents of the meetings there have been. One found to have
        sensitive data in it, such as a whole bank account number, is blocked with block_records: it stays in the
        list with a line that says why, and nobody can open or search it. unblock_records opens it again.
        """;

    public static Implementation Implementation(string version) => new()
    {
        Name = Name, Title = Title, Version = version, Description = Description, WebsiteUrl = Website,
    };
}

/// <summary>The app roles on the connector's Entra app.</summary>
public static class ConnectorRoles
{
    /// <summary>Reading and changing what the site keeps that changes often.</summary>
    public const string ContentWrite = "Content.Write";
}

/// <summary>
/// Who may use the connector: holders of an app role on its Entra app, which is
/// in Project Euthyna's own tenant and not the one residents sign in through.
/// Left unset, the service has no connector.
/// </summary>
public sealed class ConnectorOptions
{
    public string TenantId { get; set; } = "";
    public string ClientId { get; set; } = "";

    /// <summary>The public client every connecting client signs in through (see <see cref="ConnectorSignIn"/>).</summary>
    public string PublicClientId { get; set; } = "";

    public bool Configured => TenantId.Length > 0 && ClientId.Length > 0 && PublicClientId.Length > 0;

    public string Scope => $"api://{ClientId}/access_as_user";
}

public static class ConnectorAccess
{
    public const string Policy = "Connector";

    /// <summary>The scheme that reads Entra's bearer tokens. The site's own sign-in stays the default.</summary>
    public const string Scheme = "connector";

    /// <summary>
    /// Entra ID bearer tokens for the connector. A caller without one gets a 401
    /// that points to the protected-resource metadata, which names this service
    /// as the authorization server (its sign-in endpoints stand in front of
    /// Entra's, see <see cref="ConnectorSignIn"/>). A caller with one but
    /// without the role gets a 403. No keys or shared secrets.
    /// </summary>
    public static IServiceCollection AddConnectorAccess(this IServiceCollection services, ConnectorOptions access)
    {
        services.AddSingleton(access);
        services.AddHttpClient(ConnectorSignIn.EntraClient);
        var authority = $"https://login.microsoftonline.com/{access.TenantId}/v2.0";

        services.AddAuthentication()
            .AddJwtBearer(Scheme, o =>
            {
                o.Authority = authority;
                o.MapInboundClaims = false;
                o.TokenValidationParameters.ValidAudiences = [access.ClientId, $"api://{access.ClientId}"];
                // Entra issues v1 or v2 tokens depending on the app's manifest.
                o.TokenValidationParameters.ValidIssuers = [authority, $"https://sts.windows.net/{access.TenantId}/"];
                o.TokenValidationParameters.RoleClaimType = "roles";
                o.TokenValidationParameters.NameClaimType = "name";
                o.ForwardChallenge = McpAuthenticationDefaults.AuthenticationScheme;
            })
            .AddMcp(o =>
            {
                o.ResourceMetadata = new ProtectedResourceMetadata
                {
                    AuthorizationServers = [authority],
                    ScopesSupported = [access.Scope],
                    ResourceName = ServerIdentity.Title,
                    ResourceDocumentation = ServerIdentity.Website,
                };
                // The authorization server is this service, at the address the client reached it by.
                o.Events.OnResourceMetadataRequest = context =>
                {
                    var metadata = context.ResourceMetadata
                        ?? throw new InvalidOperationException("The resource metadata is not configured.");
                    context.ResourceMetadata = new ProtectedResourceMetadata
                    {
                        Resource = metadata.Resource,
                        AuthorizationServers = [ConnectorSignIn.Origin(context.Request)],
                        ScopesSupported = metadata.ScopesSupported,
                        ResourceName = metadata.ResourceName,
                        ResourceDocumentation = metadata.ResourceDocumentation,
                    };
                    return Task.CompletedTask;
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policy, p => p.AddAuthenticationSchemes(Scheme).RequireAuthenticatedUser().RequireRole(ConnectorRoles.ContentWrite));
        return services;
    }
}
