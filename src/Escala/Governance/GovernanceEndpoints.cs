using Escala.Accounts;

namespace Escala.Governance;

public static class GovernanceEndpoints
{
    /// <summary>The pages under Who does what, by the name each has in its address and in the container.</summary>
    public static readonly IReadOnlyList<string> Roles = ["association", "board", "management-company"];

    /// <summary>A page as it is kept: Markdown, with its title as the first heading.</summary>
    private sealed record RolePage(string Slug, string Markdown);

    public static void MapGovernance(this WebApplication app)
    {
        // For the accounts that may see the governance section. To anyone
        // else there is nothing here.
        var allowed = app.MapGroup("/api/governance").AddEndpointFilter(async (context, next) =>
            !Access.MaySeeGovernance(context.HttpContext.User) ? Results.NotFound() : await next(context));

        allowed.MapGet("/roles/{slug}", async (string slug, HttpContext context, CancellationToken cancellationToken) =>
            Roles.Contains(slug)
            && context.RequestServices.GetService<IDocuments>() is { } documents
            && await documents.ReadAsync($"site/roles/{slug}.md", cancellationToken) is { } markdown
                ? Results.Ok(new RolePage(slug, markdown))
                : Results.NotFound());
    }
}
