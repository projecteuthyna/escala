using System.Security.Claims;
using Escala.Accounts;
using Escala.Phones;
using Escala.Surveys;
using Microsoft.AspNetCore.Mvc;

namespace Escala.Messages;

public static class MessageEndpoints
{
    private sealed record RoomGiven(string? Name, string? Purpose, bool? Open, Guid[]? Invite);
    private sealed record RoomEdited(string? Name, string? Purpose);
    private sealed record PersonGiven(Guid Person);
    private sealed record PeopleGiven(Guid[]? People);
    private sealed record TextGiven(string? Text);
    private sealed record ReadGiven(long To);
    private sealed record OnGiven(bool? On);
    private sealed record Started(Guid Id);
    private sealed record Kept(long Id);

    /// <summary>How long a waiting browser is left without a word, so nothing between it and here gives the connection up.</summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(20);

    public static void MapMessages(this WebApplication app)
    {
        // The rooms the site keeps, for the home page: their names, and nothing about who is in them.
        app.MapGet("/api/rooms", async (HttpContext context, CancellationToken cancellationToken) =>
            context.RequestServices.GetService<MessageStore>() is { } store
                ? Results.Ok(await store.StandingRoomsAsync(SurveyEndpoints.AccountOf(context.User), cancellationToken))
                : Results.Ok(Array.Empty<StandingRoom>()));

        // For members who have turned Messages on. To anyone else there is nothing here.
        var allowed = app.MapGroup("/api/messages").AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            if (SurveyEndpoints.AccountOf(http.User) is null)
            {
                return Results.NotFound();
            }
            if (http.RequestServices.GetService<MessageStore>() is null)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
            if (await Access.StandingAsync(http, http.RequestAborted) is not { } account || !Access.MayUseMessages(account))
            {
                return Results.NotFound();
            }
            http.Items[typeof(Person)] = new Person(account.Id, account.Name);
            return await next(context);
        }).WithMetadata(new RequestSizeLimitAttribute(64 * 1024));
        // The filter above has seen that there is a store and someone signed in who may use it, so the handlers below take both as given.
        static MessageStore Store(HttpContext context) => context.RequestServices.GetRequiredService<MessageStore>();
        static PhoneStore Phones(HttpContext context) => context.RequestServices.GetRequiredService<PhoneStore>();
        static Person Me(HttpContext context) => (Person)context.Items[typeof(Person)]!;
        static Guid Id(HttpContext context) => Me(context).Id;
        static IResult Answer(Outcome outcome) => outcome switch
        {
            Outcome.Done => Results.NoContent(),
            Outcome.Refused => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => Results.NotFound(),
        };

        allowed.MapGet("", (HttpContext context, CancellationToken cancellationToken) => Store(context).ListAsync(Me(context), cancellationToken));

        // How much is new, for the mark on Messages wherever someone is on the site.
        allowed.MapGet("/unread", async (HttpContext context, CancellationToken cancellationToken) =>
            Results.Ok(new { count = await Store(context).UnreadAsync(Id(context), cancellationToken) }));

        // For the app on a phone: what it should be showing notifications of, and what one of them says.
        allowed.MapGet("/notices", (HttpContext context, CancellationToken cancellationToken) => Store(context).WaitingAsync(Id(context), cancellationToken));
        allowed.MapGet("/notices/{message:long}", async (long message, HttpContext context, CancellationToken cancellationToken) =>
            await Store(context).NoticedAsync(Id(context), message, cancellationToken) is { } noticed ? Results.Ok(noticed) : Results.NotFound());

        // Whether someone's phones tell them of messages at all.
        allowed.MapGet("/notify", async (HttpContext context, CancellationToken cancellationToken) =>
            Results.Ok(new { on = await Phones(context).WantsMessagesAsync(Id(context), cancellationToken) }));
        allowed.MapPost("/notify", async (OnGiven given, HttpContext context, CancellationToken cancellationToken) =>
        {
            if (given.On is not { } on)
            {
                return Results.BadRequest();
            }
            await Phones(context).WantMessagesAsync(Id(context), on, cancellationToken);
            return Results.NoContent();
        });

        // What matches what was typed; with `all`, however many, which with nothing typed is everyone and every room there is to join.
        allowed.MapGet("/find", (string? q, bool? all, HttpContext context, CancellationToken cancellationToken) =>
            Store(context).FindAsync(Id(context), Trimmed(q, 80) ?? "", all ?? false, cancellationToken));

        allowed.MapPost("/rooms", async (RoomGiven given, HttpContext context, CancellationToken cancellationToken) =>
        {
            var purpose = (given.Purpose ?? "").Trim();
            if (Trimmed(given.Name, MessageStore.LongestName) is not { Length: > 0 } name || purpose.Length > MessageStore.LongestPurpose
                || given.Invite is { Length: > MessageStore.MostInvited })
            {
                return Results.BadRequest();
            }
            return Results.Ok(new Started(await Store(context).StartRoomAsync(Id(context), name, purpose, given.Open ?? true, given.Invite ?? [], cancellationToken)));
        });

        allowed.MapGet("/rooms/{id:guid}", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
            await Store(context).RoomAsync(Id(context), id, cancellationToken) is { } room ? Results.Ok(room) : Results.NotFound());

        allowed.MapPost("/rooms/{id:guid}", async (Guid id, RoomEdited given, HttpContext context, CancellationToken cancellationToken) =>
            Trimmed(given.Name, MessageStore.LongestName) is not { Length: > 0 } name || Trimmed(given.Purpose, MessageStore.LongestPurpose) is not { } purpose
                ? Results.BadRequest()
                : Answer(await Store(context).EditRoomAsync(Id(context), id, name, purpose, cancellationToken)));

        allowed.MapPost("/direct", async (PersonGiven given, HttpContext context, CancellationToken cancellationToken) =>
            await Store(context).DirectAsync(Id(context), given.Person, cancellationToken) is { } id ? Results.Ok(new Started(id)) : Results.NotFound());

        allowed.MapGet("/conversations/{id:guid}", async (Guid id, long? before, HttpContext context, CancellationToken cancellationToken) =>
            await Store(context).ReadAsync(Id(context), id, Math.Max(before ?? 0, 0), cancellationToken) is { } conversation ? Results.Ok(conversation) : Results.NotFound());

        allowed.MapPost("/conversations/{id:guid}/messages", async (Guid id, TextGiven given, HttpContext context, CancellationToken cancellationToken) =>
        {
            if (Trimmed(given.Text, MessageStore.LongestText) is not { Length: > 0 } text)
            {
                return Results.BadRequest();
            }
            return await Store(context).SayAsync(Id(context), id, text, cancellationToken) is { } kept ? Results.Ok(new Kept(kept)) : Results.NotFound();
        });

        allowed.MapPost("/conversations/{id:guid}/messages/{message:long}/delete", async (Guid id, long message, HttpContext context, CancellationToken cancellationToken) =>
            Answer(await Store(context).UnsayAsync(Id(context), id, message, cancellationToken)));

        allowed.MapPost("/conversations/{id:guid}/messages/{message:long}/report", async (Guid id, long message, HttpContext context, CancellationToken cancellationToken) =>
            Answer(await Store(context).ReportAsync(Id(context), id, message, cancellationToken)));

        allowed.MapPost("/conversations/{id:guid}/read", async (Guid id, ReadGiven given, HttpContext context, CancellationToken cancellationToken) =>
        {
            await Store(context).MarkReadAsync(Id(context), id, given.To, cancellationToken);
            return Results.NoContent();
        });

        allowed.MapPost("/conversations/{id:guid}/mute", async (Guid id, OnGiven given, HttpContext context, CancellationToken cancellationToken) =>
            given.On is not { } on ? Results.BadRequest() : Answer(await Store(context).MuteAsync(Id(context), id, on, cancellationToken)));

        allowed.MapPost("/conversations/{id:guid}/join", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
            Answer(await Store(context).JoinAsync(Id(context), id, cancellationToken)));
        allowed.MapPost("/conversations/{id:guid}/decline", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
            Answer(await Store(context).DeclineAsync(Id(context), id, cancellationToken)));
        allowed.MapPost("/conversations/{id:guid}/leave", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
            Answer(await Store(context).LeaveAsync(Id(context), id, cancellationToken)));
        allowed.MapPost("/conversations/{id:guid}/invite", async (Guid id, PeopleGiven given, HttpContext context, CancellationToken cancellationToken) =>
            given.People is not { Length: > 0 and <= MessageStore.MostInvited } people
                ? Results.BadRequest()
                : Answer(await Store(context).InviteAsync(Id(context), id, people, cancellationToken)));

        allowed.MapGet("/people/{id:guid}", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
            await Store(context).CardAsync(Id(context), id, cancellationToken) is { } card ? Results.Ok(card) : Results.NotFound());
        allowed.MapPost("/people/{id:guid}/block", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
            Answer(await Store(context).BlockAsync(Id(context), id, true, cancellationToken)));
        allowed.MapPost("/people/{id:guid}/unblock", async (Guid id, HttpContext context, CancellationToken cancellationToken) =>
            Answer(await Store(context).BlockAsync(Id(context), id, false, cancellationToken)));

        // What a browser waits on to hear of a change: a line naming the
        // conversation that changed, or `list` when only the list did.
        allowed.MapGet("/events", async (HttpContext context, CancellationToken cancellationToken) =>
        {
            var hub = context.RequestServices.GetRequiredService<MessageHub>();
            context.Response.ContentType = "text/event-stream";
            // Nothing on the way may hold this back to compress it or keep it.
            context.Response.Headers.CacheControl = "no-store, no-transform";
            context.Response.Headers["X-Accel-Buffering"] = "no";
            using var listening = hub.Listen(Id(context));
            try
            {
                await context.Response.WriteAsync(": listening\n\n", cancellationToken);
                await context.Response.Body.FlushAsync(cancellationToken);
                while (!cancellationToken.IsCancellationRequested)
                {
                    using var quiet = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    quiet.CancelAfter(Quiet);
                    string line;
                    try
                    {
                        line = $"data: {await listening.Reader.ReadAsync(quiet.Token)}\n\n";
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        line = ": still here\n\n";
                    }
                    await context.Response.WriteAsync(line, cancellationToken);
                    await context.Response.Body.FlushAsync(cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                // The browser went away.
            }
        });
    }

    /// <summary>What was written, without the space around it, or null when it is longer than it may be.</summary>
    private static string? Trimmed(string? written, int longest) => (written ?? "").Trim() is { } text && text.Length <= longest ? text : null;
}
