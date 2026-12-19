using System.Security.Claims;
using Escala.Accounts;
using Microsoft.AspNetCore.Mvc;

namespace Escala.Surveys;

/// <summary>Who may see the survey's results.</summary>
public sealed class ResultsOptions
{
    /// <summary>The accounts that may, each by its sign-in email or its account id. It comes from the app's settings, never from a file here.</summary>
    public string[] Allow { get; set; } = [];

    public bool Allows(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true
        && new[] { user.FindFirstValue(SignIn.Claims.Email), user.FindFirstValue(SignIn.Claims.AccountId) }
            .Any(id => !string.IsNullOrWhiteSpace(id) && Allow.Contains(id, StringComparer.OrdinalIgnoreCase));
}

public static class SurveyEndpoints
{
    /// <summary>Set once a browser has sent the survey. It says only that, and is the same for everyone.</summary>
    public const string TakenCookie = "escala.survey";

    private sealed record State(bool Taken);
    private sealed record NoteGiven(string? Note);

    public static void MapSurvey(this WebApplication app)
    {
        var results = app.Configuration.GetSection("Results").Get<ResultsOptions>() ?? new();
        var body = new RequestSizeLimitAttribute(64 * 1024);

        app.MapGet("/survey", (IWebHostEnvironment host) => Page(host, "survey.html"));
        app.MapGet("/results", (HttpContext context, IWebHostEnvironment host) =>
            context.User.Identity?.IsAuthenticated != true ? Results.Redirect("/signin")
            : results.Allows(context.User) ? Page(host, "results.html")
            : Results.NotFound());

        // Whether this visitor has taken the survey: this browser has, or the
        // account signed in has from another. Each is brought in step with the other.
        app.MapGet("/api/survey", async (HttpContext context, CancellationToken cancellationToken) =>
        {
            var taken = context.Request.Cookies.ContainsKey(TakenCookie);
            if (context.RequestServices.GetService<SurveyStore>() is { } store && AccountOf(context.User) is { } account)
            {
                if (taken)
                {
                    await store.MarkAccountAsync(account, cancellationToken);
                }
                else if (await store.IsMarkedAsync(account, cancellationToken))
                {
                    Remember(context);
                    taken = true;
                }
            }
            return Results.Ok(new State(taken));
        });

        app.MapPost("/api/survey", async (HttpContext context, Answers? given, CancellationToken cancellationToken) =>
        {
            if (Questions.Check(given) is not { } answers)
            {
                return Results.BadRequest();
            }
            if (context.RequestServices.GetService<SurveyStore>() is not { } store)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
            // A survey sent back with nothing answered is taken, and not kept.
            if (Questions.Any(answers))
            {
                var source = await SourceOf(context, cancellationToken);
                if (await store.AdmitAsync(SurveyStore.Survey, source, cancellationToken) != Admission.Admitted)
                {
                    return Results.StatusCode(StatusCodes.Status429TooManyRequests);
                }
                await store.SaveAnswersAsync(answers, source, cancellationToken);
            }
            Remember(context);
            if (AccountOf(context.User) is { } account)
            {
                await store.MarkAccountAsync(account, cancellationToken);
            }
            return Results.NoContent();
        }).WithMetadata(body);

        app.MapPost("/api/notes", async (HttpContext context, NoteGiven? given, CancellationToken cancellationToken) =>
        {
            var note = (given?.Note ?? "").Trim();
            if (note.Length == 0 || note.Length > Questions.LongText)
            {
                return Results.BadRequest();
            }
            if (context.RequestServices.GetService<SurveyStore>() is not { } store)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
            var source = await SourceOf(context, cancellationToken);
            if (await store.AdmitAsync(SurveyStore.Note, source, cancellationToken) != Admission.Admitted)
            {
                return Results.StatusCode(StatusCodes.Status429TooManyRequests);
            }
            await store.SaveNoteAsync(note, source, cancellationToken);
            return Results.NoContent();
        }).WithMetadata(body);

        // The results, and what can be done about misuse, for the accounts
        // allowed to see them. To anyone else there is nothing here.
        var allowed = app.MapGroup("/api/results").AddEndpointFilter(async (context, next) =>
            !results.Allows(context.HttpContext.User) ? Results.NotFound()
            : context.HttpContext.RequestServices.GetService<SurveyStore>() is null ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable)
            : await next(context));
        // The filter above has seen that there is a store, so the handlers below take it as given.
        static SurveyStore Store(HttpContext context) => context.RequestServices.GetRequiredService<SurveyStore>();
        allowed.MapGet("", (HttpContext context, CancellationToken cancellationToken) => Store(context).ReadAsync(cancellationToken));
        allowed.MapPost("/sources/{source:regex(^[0-9a-f]{{20}}$)}/block", async (string source, HttpContext context, CancellationToken cancellationToken) =>
        {
            await Store(context).BlockAsync(source, cancellationToken);
            return Results.NoContent();
        });
        allowed.MapPost("/sources/{source:regex(^[0-9a-f]{{20}}$)}/unblock", async (string source, HttpContext context, CancellationToken cancellationToken) =>
        {
            await Store(context).UnblockAsync(source, cancellationToken);
            return Results.NoContent();
        });
        allowed.MapPost("/answers/{id:guid}/remove", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
        {
            await Store(context).RemoveAnswersAsync(id, cancellationToken);
            return Results.NoContent();
        });
        allowed.MapPost("/notes/{id:guid}/remove", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
        {
            await Store(context).RemoveNoteAsync(id, cancellationToken);
            return Results.NoContent();
        });
    }

    public static Guid? AccountOf(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && Guid.TryParse(user.FindFirstValue(SignIn.Claims.AccountId), out var id) ? id : null;

    private static Task<string> SourceOf(HttpContext context, CancellationToken cancellationToken) =>
        context.RequestServices.GetRequiredService<SourceNamer>().NameAsync(context.Connection.RemoteIpAddress, cancellationToken);

    private static void Remember(HttpContext context) =>
        context.Response.Cookies.Append(TakenCookie, "1", new CookieOptions
        {
            HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = context.Request.IsHttps, MaxAge = TimeSpan.FromDays(400), Path = "/",
        });

    /// <summary>One of the site's pages, built from src/web into wwwroot.</summary>
    private static IResult Page(IWebHostEnvironment host, string name) =>
        host.WebRootFileProvider.GetFileInfo(name) is { Exists: true, PhysicalPath: { } path }
            ? Results.File(path, "text/html; charset=utf-8")
            : Results.NotFound();
}
