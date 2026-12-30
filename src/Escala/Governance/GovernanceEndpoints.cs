using Escala.Accounts;

namespace Escala.Governance;

public static class GovernanceEndpoints
{
    /// <summary>Our own pages, an owner's part and who does what, by the name each has in its address and in the container.</summary>
    public static readonly IReadOnlyList<string> Roles = ["your-part", "association", "board", "management-company"];

    /// <summary>The governing documents that are each one document, by the name each has in its address and in the container.</summary>
    public static readonly IReadOnlyList<string> GoverningDocuments = ["declaration", "bylaws"];

    /// <summary>A page as it is kept: Markdown, with its title as the first heading.</summary>
    private sealed record RolePage(string Slug, string Markdown);

    /// <summary>An Association document as it is kept: HTML in the form the documents are set in.</summary>
    private sealed record Official(string Slug, string Html);

    /// <summary>Whether a rule could have this name: lower-case letters, digits and hyphens, and nothing that could lead out of its folder.</summary>
    public static bool IsRuleName(string slug) =>
        slug.Length is > 0 and <= 80 && slug.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    public static void MapGovernance(this WebApplication app)
    {
        // For everyone, signed in or not.
        var allowed = app.MapGroup("/api/governance");

        // The section's overview, as it is kept.
        allowed.MapGet("/how-it-works", async (HttpContext context, CancellationToken cancellationToken) =>
            context.RequestServices.GetService<IDocuments>() is { } documents
            && await documents.ReadAsync("site/how-it-works.json", cancellationToken) is { } overview
                ? Results.Text(overview, "application/json")
                : Results.NotFound());

        allowed.MapGet("/roles/{slug}", async (string slug, HttpContext context, CancellationToken cancellationToken) =>
            Roles.Contains(slug)
            && context.RequestServices.GetService<IDocuments>() is { } documents
            && await documents.ReadAsync($"site/roles/{slug}.md", cancellationToken) is { } markdown
                ? Results.Ok(new RolePage(slug, markdown))
                : Results.NotFound());

        allowed.MapGet("/documents/{slug}", async (string slug, HttpContext context, CancellationToken cancellationToken) =>
            GoverningDocuments.Contains(slug)
            && context.RequestServices.GetService<IDocuments>() is { } documents
            && await documents.ReadAsync($"site/{slug}.html", cancellationToken) is { } html
                ? Results.Ok(new Official(slug, html))
                : Results.NotFound());

        // The rules in effect, each with a few lines on what it covers, as
        // the list is kept beside them.
        allowed.MapGet("/rules", async (HttpContext context, CancellationToken cancellationToken) =>
            context.RequestServices.GetService<IDocuments>() is { } documents
            && await documents.ReadAsync("site/policies/index.json", cancellationToken) is { } index
                ? Results.Text(index, "application/json")
                : Results.NotFound());

        allowed.MapGet("/rules/{slug}", async (string slug, HttpContext context, CancellationToken cancellationToken) =>
            IsRuleName(slug)
            && context.RequestServices.GetService<IDocuments>() is { } documents
            && await documents.ReadAsync($"site/policies/{slug}.html", cancellationToken) is { } html
                ? Results.Ok(new Official(slug, html))
                : Results.NotFound());
    }
}
