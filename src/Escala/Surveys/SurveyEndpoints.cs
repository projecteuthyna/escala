using System.Security.Claims;
using System.Text.Json;
using Escala.Accounts;
using Microsoft.AspNetCore.Mvc;

namespace Escala.Surveys;

public static class SurveyEndpoints
{
    /// <summary>
    /// Set once a browser has sent a survey, one cookie for each survey. It
    /// says only that, and is the same for everyone.
    /// </summary>
    public static string TakenCookie(string slug) => $"escala.survey.{slug}";

    /// <summary>The first survey, from when it was the only one: its cookie had no survey's name in it.</summary>
    public const string FirstSurvey = "resident-app";
    private const string FirstSurveyCookie = "escala.survey";

    private const string SlugRoute = "{slug:regex(^[a-z0-9][a-z0-9-]{{0,62}}$)}";

    /// <summary>A survey in the home page's list.</summary>
    private sealed record Listed(string Slug, string Title, string Length, string State, DateTimeOffset? ClosedAt, bool Taken);

    /// <summary>A survey as its own page needs it.</summary>
    private sealed record Asked(string Slug, string State, SurveyDefinition Definition, bool Taken);
    private sealed record NoteGiven(string? Note);

    public static void MapSurvey(this WebApplication app)
    {
        var body = new RequestSizeLimitAttribute(64 * 1024);

        // The surveys a visitor may know of: the open ones and the closed
        // ones. A draft is there only for the accounts that may see results.
        app.MapGet("/api/surveys", async (HttpContext context, CancellationToken cancellationToken) =>
        {
            if (context.RequestServices.GetService<SurveyStore>() is not { } store)
            {
                return Results.Ok(Array.Empty<Listed>());
            }
            var listed = new List<Listed>();
            foreach (var survey in await store.ListSurveysAsync(cancellationToken))
            {
                if (MaySee(context.User, survey))
                {
                    listed.Add(new Listed(survey.Slug, survey.Definition.Title, survey.Definition.Length, survey.State, survey.ClosedAt,
                        await TakenAsync(context, store, survey.Slug, cancellationToken)));
                }
            }
            return Results.Ok(listed);
        });

        app.MapGet($"/api/surveys/{SlugRoute}", async (string slug, HttpContext context, CancellationToken cancellationToken) =>
            context.RequestServices.GetService<SurveyStore>() is { } store
            && await store.FindSurveyAsync(slug, cancellationToken) is { } survey && MaySee(context.User, survey)
                ? Results.Ok(new Asked(survey.Slug, survey.State, survey.Definition, await TakenAsync(context, store, slug, cancellationToken)))
                : Results.NotFound());

        app.MapPost($"/api/surveys/{SlugRoute}/answers", async (string slug, HttpContext context, JsonElement given, CancellationToken cancellationToken) =>
        {
            if (context.RequestServices.GetService<SurveyStore>() is not { } store)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
            if (await store.FindSurveyAsync(slug, cancellationToken) is not { } survey || !MaySee(context.User, survey))
            {
                return Results.NotFound();
            }
            // Only an open survey takes answers.
            if (survey.State != SurveyStore.Open)
            {
                return Results.Conflict();
            }
            if (SurveyRules.Check(survey.Definition, given) is not { } answers)
            {
                return Results.BadRequest();
            }
            // A survey sent back with nothing answered is taken, and not kept.
            if (SurveyRules.Any(answers))
            {
                var source = await SourceOf(context, cancellationToken);
                if (await store.AdmitAsync(SurveyStore.SurveyKind, source, cancellationToken) != Admission.Admitted)
                {
                    return Results.StatusCode(StatusCodes.Status429TooManyRequests);
                }
                await store.SaveAnswersAsync(slug, answers, source, cancellationToken);
            }
            Remember(context, slug);
            if (AccountOf(context.User) is { } account)
            {
                await store.MarkAccountAsync(slug, account, cancellationToken);
            }
            return Results.NoContent();
        }).WithMetadata(body);

        app.MapPost("/api/notes", async (HttpContext context, NoteGiven? given, CancellationToken cancellationToken) =>
        {
            var note = (given?.Note ?? "").Trim();
            if (note.Length == 0 || note.Length > SurveyRules.LongText)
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
        // that may see them. To anyone else there is nothing here.
        var allowed = app.MapGroup("/api/results").AddEndpointFilter(async (context, next) =>
            !Access.MaySeeResults(context.HttpContext.User) ? Results.NotFound()
            : context.HttpContext.RequestServices.GetService<SurveyStore>() is null ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable)
            : await next(context));
        // The filter above has seen that there is a store, so the handlers below take it as given.
        static SurveyStore Store(HttpContext context) => context.RequestServices.GetRequiredService<SurveyStore>();
        allowed.MapGet("", (HttpContext context, CancellationToken cancellationToken) => Store(context).ReadOverviewAsync(cancellationToken));
        allowed.MapGet($"/surveys/{SlugRoute}", async (string slug, HttpContext context, CancellationToken cancellationToken) =>
            await Store(context).ReadSurveyAsync(slug, cancellationToken) is { } results ? Results.Ok(results) : Results.NotFound());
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

    /// <summary>A draft is seen only by the accounts that may see results; an open or closed survey by anyone.</summary>
    private static bool MaySee(ClaimsPrincipal user, Survey survey) => survey.State != SurveyStore.Draft || Access.MaySeeResults(user);

    /// <summary>
    /// Whether this visitor has taken a survey: this browser has, or the
    /// account signed in has from another. Each is brought in step with the other.
    /// </summary>
    private static async Task<bool> TakenAsync(HttpContext context, SurveyStore store, string slug, CancellationToken cancellationToken)
    {
        var taken = context.Request.Cookies.ContainsKey(TakenCookie(slug))
            || (slug == FirstSurvey && context.Request.Cookies.ContainsKey(FirstSurveyCookie));
        if (AccountOf(context.User) is { } account)
        {
            if (taken)
            {
                await store.MarkAccountAsync(slug, account, cancellationToken);
            }
            else if (await store.IsMarkedAsync(slug, account, cancellationToken))
            {
                Remember(context, slug);
                taken = true;
            }
        }
        return taken;
    }

    public static Guid? AccountOf(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && Guid.TryParse(user.FindFirstValue(SignIn.Claims.AccountId), out var id) ? id : null;

    private static Task<string> SourceOf(HttpContext context, CancellationToken cancellationToken) =>
        context.RequestServices.GetRequiredService<SourceNamer>().NameAsync(context.Connection.RemoteIpAddress, cancellationToken);

    private static void Remember(HttpContext context, string slug) =>
        context.Response.Cookies.Append(TakenCookie(slug), "1", new CookieOptions
        {
            HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = context.Request.IsHttps, MaxAge = TimeSpan.FromDays(400), Path = "/",
        });
}
