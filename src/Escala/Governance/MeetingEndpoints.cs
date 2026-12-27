using System.Text;
using Escala.Accounts;
using Escala.Membership;
using Escala.Surveys;
using Microsoft.AspNetCore.Mvc;

namespace Escala.Governance;

public static class MeetingEndpoints
{
    /// <summary>What anyone may know of a meeting: when it is, and whether there is an agenda, a way to join on Zoom, and minutes.</summary>
    private sealed record Listed(DateOnly Date, string Time, bool Agenda, bool Zoom, bool Minutes);

    /// <summary>What a member sees of one. `Usual` says the agenda is the one meetings have until their own is out.</summary>
    private sealed record Shown(string Place, string? Earlier, Part[] Parts, Item[] Agenda, bool Usual, Item[]? Decided, string? Raised, Zoom? Zoom, bool MayChange);

    private sealed record ZoomGiven(string? Link, string? Number, string? Passcode, string? Phone, bool? Later);

    public static void MapMeetings(this WebApplication app)
    {
        var meetings = app.MapGroup("/api/governance/meetings").WithMetadata(new RequestSizeLimitAttribute(16 * 1024));

        // The meetings as they are kept, each with what an admin has since put in about Zoom.
        static async Task<MeetingList> Read(HttpContext context, CancellationToken cancellationToken)
        {
            var list = await MeetingList.ReadAsync(context.RequestServices.GetService<IDocuments>(), cancellationToken);
            var changed = context.RequestServices.GetService<ZoomStore>() is { } store ? await store.ReadAsync(cancellationToken) : [];
            return list with { Meetings = [.. list.Meetings.Select(m => m with { Zoom = changed.GetValueOrDefault(m.Date, m.Zoom!) is { Link.Length: > 0 } zoom ? zoom : null })] };
        }

        static async Task<bool> IsMember(HttpContext context, CancellationToken cancellationToken) =>
            SurveyEndpoints.AccountOf(context.User) is { } account
            && context.RequestServices.GetService<MembershipStore>() is { } membership
            && await membership.NameOfMemberAsync(account, cancellationToken) is not null;

        // For everyone, signed in or not.
        meetings.MapGet("", async (HttpContext context, CancellationToken cancellationToken) =>
        {
            var list = await Read(context, cancellationToken);
            return list.Meetings.Select(m => new Listed(m.Date, $"{m.Time:HH:mm}", m.Agenda is not null, m.Zoom is not null, m.Decided is not null));
        });

        // For members. To anyone else there is nothing here.
        meetings.MapGet("/{day}", async (DateOnly day, HttpContext context, CancellationToken cancellationToken) =>
        {
            if (!await IsMember(context, cancellationToken))
            {
                return Results.NotFound();
            }
            var list = await Read(context, cancellationToken);
            return list.Meetings.FirstOrDefault(m => m.Date == day) is not { } meeting
                ? Results.NotFound()
                : Results.Ok(new Shown(meeting.Place, meeting.Earlier, meeting.Parts ?? [], meeting.Agenda ?? list.Usual, meeting.Agenda is null,
                    meeting.Decided, meeting.Raised, meeting.Zoom, Access.MayKeepTheMeetings(context.User)));
        });

        // The same address for everyone. Where the meeting is, and how to join it, go only into a member's copy.
        meetings.MapGet("/{day}/calendar", async (DateOnly day, HttpContext context, CancellationToken cancellationToken) =>
        {
            if ((await Read(context, cancellationToken)).Meetings.FirstOrDefault(m => m.Date == day) is not { } meeting)
            {
                return Results.NotFound();
            }
            var member = await IsMember(context, cancellationToken);
            var page = $"{context.Request.Scheme}://{context.Request.Host}/governance/meetings/{day:yyyy-MM-dd}";
            var text = MeetingCalendar.Write(meeting, page, member ? meeting.Place : null, member ? meeting.Zoom : null, DateTimeOffset.UtcNow);
            return Results.File(Encoding.UTF8.GetBytes(text), "text/calendar; charset=utf-8", $"escala-board-meeting-{day:yyyy-MM-dd}.ics");
        });

        // For whoever keeps the meetings. With no link, the details are taken away. `later` keeps the same ones for every meeting after this one too.
        meetings.MapPost("/{day}/zoom", async (DateOnly day, ZoomGiven given, HttpContext context, CancellationToken cancellationToken) =>
        {
            if (!Access.MayKeepTheMeetings(context.User))
            {
                return Results.NotFound();
            }
            if (context.RequestServices.GetService<ZoomStore>() is not { } store)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
            DateOnly[] all = [.. (await Read(context, cancellationToken)).Meetings.Select(m => m.Date)];
            if (!all.Contains(day))
            {
                return Results.NotFound();
            }
            var zoom = new Zoom(Line(given.Link), Line(given.Number), Line(given.Passcode), Line(given.Phone));
            if ((zoom.Link.Length > 0 && !Zoom.IsZoomLink(zoom.Link)) || new[] { zoom.Number, zoom.Passcode, zoom.Phone }.Any(d => d.Length > Zoom.LongestDetail))
            {
                return Results.BadRequest();
            }
            await store.KeepAsync(given.Later == true ? [.. all.Where(d => d >= day)] : [day], zoom.Link.Length > 0 ? zoom : new(""), cancellationToken);
            return Results.NoContent();
        });
    }

    /// <summary>What was written, on one line and without the space around it.</summary>
    private static string Line(string? written) => string.Concat((written ?? "").Where(c => !char.IsControl(c))).Trim();
}
