using System.Security.Claims;
using Escala.Accounts;
using Escala.Messages;
using Escala.Surveys;
using Microsoft.AspNetCore.Mvc;

namespace Escala.Membership;

public static class MembershipEndpoints
{
    private sealed record AskGiven(string? Way, string? Wrote);
    private sealed record CodeGiven(string? Code);
    private sealed record ProfileGiven(string? Name, string? Unit, string? Email, string? Phone, string? About);
    private sealed record MessagesGiven(bool? On);
    private sealed record NamedGiven(bool? On);
    private sealed record ToGiven(string? To);
    private sealed record InvitationGiven(int? Max, string? Note);

    public static void MapMembership(this WebApplication app)
    {
        // For anyone who follows an invitation's link, signed in or not: whether it is still good, and the name of the neighbor it is from where it says.
        app.MapGet("/api/invitations/{code}", async (string code, HttpContext context, CancellationToken cancellationToken) =>
            context.RequestServices.GetService<MembershipStore>() is not { } store
                ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable)
                : Results.Ok(await store.InvitationStandsAsync(code, cancellationToken) is not { } standing ? new { standing = "none", by = (string?)null }
                    : new { standing = standing.Good ? "good" : "over", by = standing.By is { Length: > 0 } by ? by : null }));

        // For anyone signed in. To anyone else there is nothing here.
        var mine = app.MapGroup("/api/membership").AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            if (!Access.MayBecomeAMember(http.User) || SurveyEndpoints.AccountOf(http.User) is null)
            {
                return Results.NotFound();
            }
            return http.RequestServices.GetService<MembershipStore>() is null
                ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable)
                : await next(context);
        }).WithMetadata(new RequestSizeLimitAttribute(16 * 1024));
        // The filters have seen that there is a store and someone signed in, so the handlers take both as given.
        static MembershipStore Store(HttpContext context) => context.RequestServices.GetRequiredService<MembershipStore>();
        static Guid Id(HttpContext context) => SurveyEndpoints.AccountOf(context.User)!.Value;
        static IResult Done(bool done) => done ? Results.NoContent() : Results.NotFound();

        mine.MapGet("", (HttpContext context, CancellationToken cancellationToken) => Store(context).MineAsync(Id(context), cancellationToken));

        mine.MapPost("/ask", async (AskGiven given, HttpContext context, CancellationToken cancellationToken) =>
        {
            if (given.Way is not (MembershipStore.ByEmail or MembershipStore.AtTheDesk) || Trimmed(given.Wrote, MembershipStore.LongestWritten) is not { Length: > 0 } wrote)
            {
                return Results.BadRequest();
            }
            var email = context.User.FindFirstValue(SignIn.Claims.Email) ?? "";
            var name = context.User.FindFirstValue(SignIn.Claims.Name) is { Length: > 0 } signedUpAs ? signedUpAs.Trim() : email;
            return await Store(context).AskAsync(Id(context), name, email, given.Way, wrote, cancellationToken) ? Results.NoContent() : Results.Conflict();
        });

        mine.MapPost("/start-over", async (HttpContext context, CancellationToken cancellationToken) =>
        {
            await Store(context).StartOverAsync(Id(context), cancellationToken);
            return Results.NoContent();
        });

        mine.MapPost("/code", async (CodeGiven given, HttpContext context, CancellationToken cancellationToken) =>
            await Store(context).EnterAsync(Id(context), given.Code ?? "", cancellationToken) switch
            {
                Entered.In => Results.NoContent(),
                Entered.Wrong => Results.BadRequest(),
                _ => Results.StatusCode(StatusCodes.Status410Gone),
            });

        // An invitation code makes a member at once. 400 is a code that does not exist, 410 one that can no longer be used, 429 too many wrong tries.
        mine.MapPost("/invitation", async (CodeGiven given, HttpContext context, CancellationToken cancellationToken) =>
        {
            var email = context.User.FindFirstValue(SignIn.Claims.Email) ?? "";
            var name = context.User.FindFirstValue(SignIn.Claims.Name) is { Length: > 0 } signedUpAs ? signedUpAs.Trim() : email;
            return await Store(context).UseInvitationAsync(Id(context), name, email, given.Code ?? "", cancellationToken) switch
            {
                Invited.In => Results.NoContent(),
                Invited.Wrong => Results.BadRequest(),
                Invited.Over => Results.StatusCode(StatusCodes.Status410Gone),
                Invited.Stopped => Results.StatusCode(StatusCodes.Status429TooManyRequests),
                _ => Results.Conflict(),
            };
        });

        // The link a member passes to neighbors, the same one each time. 404 for someone who is not a member.
        mine.MapGet("/link", async (HttpContext context, CancellationToken cancellationToken) =>
            await Store(context).SignUpLinkAsync(Id(context), false, cancellationToken) is { } link ? Results.Ok(link) : Results.NotFound());
        // A new link in its place. The one before stops working.
        mine.MapPost("/link/new", async (HttpContext context, CancellationToken cancellationToken) =>
            await Store(context).SignUpLinkAsync(Id(context), true, cancellationToken) is { } link ? Results.Ok(link) : Results.NotFound());
        mine.MapPost("/link/named", async (NamedGiven given, HttpContext context, CancellationToken cancellationToken) =>
            given.On is not { } on ? Results.BadRequest() : await Store(context).NameLinkAsync(Id(context), on, cancellationToken) ? Results.NoContent() : Results.NotFound());

        mine.MapGet("/profile", async (HttpContext context, CancellationToken cancellationToken) =>
            await Store(context).ProfileAsync(Id(context), cancellationToken) is { } profile ? Results.Ok(profile) : Results.NotFound());

        mine.MapPost("/profile", async (ProfileGiven given, HttpContext context, CancellationToken cancellationToken) =>
        {
            if (Trimmed(given.Name, MembershipStore.LongestName) is not { Length: > 0 } name
                || Trimmed(MessageStore.UnitAlone(given.Unit), MembershipStore.LongestUnit) is not { } unit
                || Trimmed(given.Email, MembershipStore.LongestEmail) is not { } email
                || Trimmed(given.Phone ?? "", MembershipStore.LongestPhone) is not { } phone
                || Trimmed(given.About ?? "", MembershipStore.LongestAbout) is not { } about
                || (email.Length > 0 && !LooksLikeAnAddress(email)))
            {
                return Results.BadRequest();
            }
            return Done(await Store(context).KeepProfileAsync(Id(context), name, unit, email, phone, about, cancellationToken));
        });

        // Messages, on or off, which is the member's own to say.
        mine.MapPost("/messages", async (MessagesGiven given, HttpContext context, CancellationToken cancellationToken) =>
            given.On is not { } on
                ? Results.BadRequest()
                : Done(await context.RequestServices.GetRequiredService<MessageStore>().TurnAsync(Id(context), on, cancellationToken)));

        // For whoever keeps the membership.
        var kept = mine.MapGroup("/kept").AddEndpointFilter(async (context, next) =>
            Access.MayAdminister(context.HttpContext.User) ? await next(context) : Results.NotFound());

        kept.MapGet("", (HttpContext context, CancellationToken cancellationToken) => Store(context).OverviewAsync(cancellationToken));
        kept.MapPost("/{id:guid}/confirm", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
            Done(await Store(context).ConfirmAsync(id, Id(context), cancellationToken)));
        kept.MapPost("/{id:guid}/code", async (Guid id, ToGiven given, HttpContext context, CancellationToken cancellationToken) =>
            Trimmed(given.To, MembershipStore.LongestEmail) is not { } to || (to.Length > 0 && !LooksLikeAnAddress(to))
                ? Results.BadRequest()
                : Done(await Store(context).MakeCodeAsync(id, to, cancellationToken)));
        kept.MapPost("/{id:guid}/left", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
            Done(await Store(context).LeftAtDeskAsync(id, cancellationToken)));
        kept.MapPost("/{id:guid}/send-back", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
            Done(await Store(context).CloseAsync(id, "no-email", cancellationToken)));
        kept.MapPost("/{id:guid}/decline", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
            Done(await Store(context).CloseAsync(id, "declined", cancellationToken)));
        kept.MapPost("/{id:guid}/end", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
            Done(await Store(context).EndAsync(id, cancellationToken)));
        kept.MapPost("/invitations", async (InvitationGiven given, HttpContext context, CancellationToken cancellationToken) =>
            given.Max is not (>= 1 and <= MembershipStore.MostPeopleOnACode) || Trimmed(given.Note, MembershipStore.LongestNote) is not { } note
                ? Results.BadRequest()
                : Results.Ok(new { code = await Store(context).MakeInvitationAsync(given.Max.Value, note, cancellationToken) }));
        kept.MapPost("/invitations/{code}/cancel", async (string code, HttpContext context, CancellationToken cancellationToken) =>
            Done(await Store(context).CancelInvitationAsync(code, cancellationToken)));
        kept.MapPost("/changes/{id:long}/seen", async (long id, HttpContext context, CancellationToken cancellationToken) =>
            Done(await Store(context).SeenAsync(id, cancellationToken)));
    }

    /// <summary>What was written, without the space around it, or null when it is longer than it may be.</summary>
    private static string? Trimmed(string? written, int longest) => (written ?? "").Trim() is { } text && text.Length <= longest ? text : null;

    private static bool LooksLikeAnAddress(string email) =>
        email.IndexOf('@') is > 0 and var at && at == email.LastIndexOf('@') && at < email.Length - 1 && !email.Any(char.IsWhiteSpace);
}
