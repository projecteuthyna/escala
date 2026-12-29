using Escala.Accounts;
using Escala.Governance;

namespace Escala.Archive;

public static class ArchiveEndpoints
{
    /// <summary>The longest thing that can be asked.</summary>
    public const int Longest = 300;

    /// <summary>What a search found. `Words` says the model couldn't be asked, so only the words were looked for.</summary>
    private sealed record Answer(Found[] Found, bool Words);

    // All of it is for members. To anyone else there is nothing here.
    public static void MapArchive(this WebApplication app)
    {
        // With no database there is no archive.
        if (app.Services.GetService<ArchiveStore>() is null)
        {
            return;
        }
        var archive = app.MapGroup("/api/governance/archive").AddEndpointFilter(async (context, next) =>
            Access.MayUseTheArchive(await Access.StandingAsync(context.HttpContext, context.HttpContext.RequestAborted))
                ? await next(context)
                : Results.NotFound());

        archive.MapGet("", (ArchiveStore store, CancellationToken cancellationToken) => store.MeetingsAsync(cancellationToken));

        // What is asked is not kept or logged.
        archive.MapGet("/search", async (string? q, HttpContext context, ArchiveStore store, ILogger<Answer> logger, CancellationToken cancellationToken) =>
        {
            var asked = string.Concat((q ?? "").Select(c => char.IsControl(c) ? ' ' : c)).Trim();
            if (asked.Length is 0 or > Longest)
            {
                return Results.BadRequest();
            }
            float[]? meaning = null;
            if (context.RequestServices.GetService<IMeaning>() is { } model)
            {
                using var soon = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                soon.CancelAfter(TimeSpan.FromSeconds(6));
                try
                {
                    meaning = (await model.OfAsync([asked], soon.Token))[0];
                }
                catch (Exception error) when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogWarning("The model didn't answer a search ({Kind}), so its words were looked for.", error.GetType().Name);
                }
            }
            return Results.Ok(new Answer(await store.SearchAsync(asked, meaning, cancellationToken), meaning is null));
        });

        archive.MapGet("/files/{id}", async (string id, ArchiveStore store, IDocuments documents, CancellationToken cancellationToken) =>
            await store.HasFileAsync(id, cancellationToken) && await documents.FileAsync($"archive/files/{id}.pdf", cancellationToken) is { } file
                ? Results.File(file, "application/pdf")
                : Results.NotFound());
    }
}
