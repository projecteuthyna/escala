using Escala.Accounts;
using Escala.Governance;

namespace Escala.News;

public static class NewsEndpoints
{
    /// <summary>A story in the list. `Parts` are the titles of its pieces, in order, but for whom to call, `Letter` says it has one to read, and `New` that it came out since whoever is asking last opened News.</summary>
    private sealed record Listed(string Slug, DateOnly Day, string Source, string Glyph, string Headline, string? Line, string[] Parts, bool Letter, bool New, bool Draft);

    /// <summary>A story to read. `Documents` are their names; each is asked for by its place among them.</summary>
    private sealed record Shown(string Slug, DateOnly Day, string Source, string Headline, string? Line, Piece[] Pieces, string[] Documents, bool Draft);

    /// <summary>News is for members. To anyone else there is nothing here, and a draft is there only for an admin.</summary>
    public static void MapNews(this WebApplication app)
    {
        var news = app.MapGroup("/api/news");

        static async Task<Story?> Find(string slug, HttpContext context, CancellationToken cancellationToken) =>
            Access.MayReadTheNews(await Access.StandingAsync(context, cancellationToken))
            && await context.RequestServices.GetRequiredService<StoryStore>().FindAsync(slug, cancellationToken) is { } story
            && (story.Live || Access.MaySeeDrafts(context.User)) ? story : null;

        news.MapGet("", async (HttpContext context, CancellationToken cancellationToken) =>
        {
            var standing = await Access.StandingAsync(context, cancellationToken);
            if (!Access.MayReadTheNews(standing))
            {
                return Results.NotFound();
            }
            var stories = context.RequestServices.GetRequiredService<StoryStore>();
            var fresh = await stories.NewAsync(standing!.Id, cancellationToken);
            return Results.Ok((await stories.ListAsync(Access.MaySeeDrafts(context.User), cancellationToken))
                .Select(s => new Listed(s.Slug, s.Day, s.Source, s.Glyph, s.Headline, s.Line, [.. s.Pieces.Where(p => p.Kind != PieceKinds.Contacts).Select(p => p.Title).OfType<string>()], s.Pieces.Any(p => p.Kind == PieceKinds.Letter), fresh.Contains(s.Slug), !s.Live)));
        });

        // They have the list open, so nothing in it is new to them the next time.
        news.MapPost("/opened", async (HttpContext context, CancellationToken cancellationToken) =>
        {
            var standing = await Access.StandingAsync(context, cancellationToken);
            if (!Access.MayReadTheNews(standing))
            {
                return Results.NotFound();
            }
            await context.RequestServices.GetRequiredService<StoryStore>().OpenedAsync(standing!.Id, cancellationToken);
            return Results.NoContent();
        });

        news.MapGet("/{slug}", async (string slug, HttpContext context, CancellationToken cancellationToken) =>
            await Find(slug, context, cancellationToken) is { } s
                ? Results.Ok(new Shown(s.Slug, s.Day, s.Source, s.Headline, s.Line, s.Pieces, [.. s.Documents.Select(d => d.Name)], !s.Live))
                : Results.NotFound());

        // A document a story names, from the copy of it the site keeps. Nothing else there can be asked for here.
        news.MapGet("/{slug}/documents/{at:int}", async (string slug, int at, HttpContext context, CancellationToken cancellationToken) =>
            await Find(slug, context, cancellationToken) is { } story
            && story.Documents.ElementAtOrDefault(at) is { } document
            && context.RequestServices.GetService<IDocuments>() is { } documents
            && await documents.FileAsync(StoryRules.Served(document.File), cancellationToken) is { } file
                ? Results.File(file, "application/pdf")
                : Results.NotFound());
    }
}
