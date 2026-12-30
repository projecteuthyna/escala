using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Escala.Accounts;
using Microsoft.AspNetCore.Mvc;

namespace Escala.Surveys;

public static partial class SurveyEndpoints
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
    /// <summary>A note, and the page it was written on: the home page, unless it says.</summary>
    private sealed record NoteGiven(string? Note, string? Page);

    private const int LongestPage = 200;

    /// <summary>The address of one of the site's pages, and nothing else.</summary>
    [GeneratedRegex(@"^/(?:[a-z0-9-]+(?:/[a-z0-9-]+)*)?\z")]
    private static partial Regex APage();

    /// <summary>The home page's question. The counts are there once this visitor has answered and enough others have.</summary>
    private sealed record HomeQuestion(string Slug, string Ask, Option[] Options, bool Taken, int ShownAt, Tally[]? Counts);
    private sealed record PickGiven(string? Pick);

    /// <summary>How many answers a home page question has before anyone is shown them.</summary>
    public const int AnswersBeforeShown = 25;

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

        // The question on the home page. Anyone may answer it, once.
        app.MapGet("/api/question", async (HttpContext context, CancellationToken cancellationToken) =>
            context.RequestServices.GetService<SurveyStore>() is { } store && await store.FindHomeQuestionAsync(cancellationToken) is { } survey
                ? Results.Ok(await AsHomeQuestion(store, survey, await TakenAsync(context, store, survey.Slug, cancellationToken), cancellationToken))
                : Results.NotFound());

        app.MapPost($"/api/question/{SlugRoute}", async (string slug, PickGiven? given, HttpContext context, CancellationToken cancellationToken) =>
        {
            if (context.RequestServices.GetService<SurveyStore>() is not { } store)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
            if (await store.FindSurveyAsync(slug, cancellationToken) is not { Home: true, State: SurveyStore.Open } survey)
            {
                return Results.NotFound();
            }
            var question = survey.Definition.Questions.First();
            if (question.Options?.Any(o => o.Id == given?.Pick) != true)
            {
                return Results.BadRequest();
            }
            // A second answer changes nothing.
            if (!await TakenAsync(context, store, slug, cancellationToken))
            {
                var source = await SourceOf(context, cancellationToken);
                if (await store.AdmitAsync(SurveyStore.QuestionKind, source, cancellationToken) != Admission.Admitted)
                {
                    return Results.StatusCode(StatusCodes.Status429TooManyRequests);
                }
                await store.SaveAnswersAsync(slug, new() { [question.Id] = given!.Pick }, source, cancellationToken, SurveyStore.QuestionKind);
                Remember(context, slug);
                if (AccountOf(context.User) is { } account)
                {
                    await store.MarkAccountAsync(slug, account, cancellationToken);
                }
            }
            return Results.Ok(await AsHomeQuestion(store, survey, true, cancellationToken));
        }).WithMetadata(body);

        app.MapPost("/api/notes", async (HttpContext context, NoteGiven? given, CancellationToken cancellationToken) =>
        {
            var note = (given?.Note ?? "").Trim();
            var page = given?.Page ?? "/";
            if (note.Length == 0 || note.Length > SurveyRules.LongText || page.Length > LongestPage || !APage().IsMatch(page))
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
            await store.SaveNoteAsync(note, page, source, cancellationToken);
            return Results.NoContent();
        }).WithMetadata(body);

        // The results, and what can be done about misuse, for the accounts
        // that may see them. To anyone else there is nothing here.
        var allowed = app.MapGroup("/api/results").AddEndpointFilter(async (context, next) =>
            !Access.MayAdminister(context.HttpContext.User) ? Results.NotFound()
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

    private static async Task<HomeQuestion> AsHomeQuestion(SurveyStore store, Survey survey, bool taken, CancellationToken cancellationToken)
    {
        var question = survey.Definition.Questions.First();
        var options = question.Options ?? [];
        var counts = taken ? await store.CountAnswersAsync(survey.Slug, question.Id, cancellationToken) : [];
        return new HomeQuestion(survey.Slug, question.Ask, options, taken, AnswersBeforeShown,
            counts.Values.Sum() >= AnswersBeforeShown ? [.. options.Select(o => new Tally(o.Id, counts.GetValueOrDefault(o.Id)))] : null);
    }

    /// <summary>
    /// A draft is seen only by the accounts that may see results; an open or
    /// closed survey by anyone. The home page's question is not among the surveys.
    /// </summary>
    private static bool MaySee(ClaimsPrincipal user, Survey survey) => !survey.Home && (survey.State != SurveyStore.Draft || Access.MayAdminister(user));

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
