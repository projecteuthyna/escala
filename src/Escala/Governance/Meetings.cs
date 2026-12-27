using System.Globalization;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Escala.Governance;

/// <summary>One thing on an agenda, or one thing decided. `Speak` marks a part where owners may.</summary>
public sealed record Item(string Title, string? Note, bool? Speak, string? Outcome);

/// <summary>Something one meeting has that others don't, such as a vote to go over or what a report says: some words, a list, or both.</summary>
public sealed record Part(string Title, string? Text, Item[]? Items = null);

/// <summary>The kinds of date there are: a Board meeting, the owners' annual meeting, and the day nominations for the Board close.</summary>
public static class Kinds
{
    public const string Board = "board";
    public const string Annual = "annual";
    public const string Nominations = "nominations";
}

/// <summary>
/// A meeting as it is kept, or the day nominations close. `Time` and `Place` are missing until they are known, and
/// `Line` is for everyone. The minutes are in once there is a list of what was decided. `Form` and `Package`,
/// what the directors were sent to read, are files under `site/`.
/// </summary>
public sealed record Meeting(
    DateOnly Date, TimeOnly? Time, string? Place, string? Earlier, Part[]? Parts, Item[]? Agenda, Item[]? Decided, string? Raised, Zoom? Zoom = null,
    string Kind = Kinds.Board, string? Line = null, string? Email = null, string? Form = null, string? Package = null);

/// <summary>The dates, and the agenda a Board meeting has until its own is out.</summary>
public sealed record MeetingList(Item[] Usual, Meeting[] Meetings)
{
    private static readonly JsonSerializerOptions Form = new(JsonSerializerDefaults.Web);

    public static async Task<MeetingList> ReadAsync(IDocuments? documents, CancellationToken cancellationToken) =>
        documents is not null
        && await documents.ReadAsync("site/meetings.json", cancellationToken) is { } kept
        && JsonSerializer.Deserialize<MeetingList>(kept, Form) is { } list
            ? list with { Meetings = [.. list.Meetings.OrderBy(m => m.Date)] }
            : new([], []);
}

/// <summary>How to join a meeting on Zoom.</summary>
public sealed record Zoom(string Link, string Number = "", string Passcode = "", string Phone = "")
{
    public const int LongestLink = 500;
    public const int LongestDetail = 40;

    /// <summary>Whether a link is one of Zoom's own, so nothing else can be put behind the button.</summary>
    public static bool IsZoomLink(string link) =>
        link.Length <= LongestLink && Uri.TryCreate(link, UriKind.Absolute, out var to) && to.Scheme == Uri.UriSchemeHttps && to.UserInfo.Length == 0
        && (to.Host == "zoom.us" || to.Host.EndsWith(".zoom.us", StringComparison.Ordinal));
}

/// <summary>
/// What an admin has put in about joining a meeting on Zoom, by the meeting's day. It is used in place of what
/// the list of meetings says, and with no link it says there is no way to join.
/// </summary>
public sealed class ZoomStore(NpgsqlDataSource database)
{
    public async Task<Dictionary<DateOnly, Zoom>> ReadAsync(CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("select meeting_on, link, number, passcode, phone from meeting_zoom");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var kept = new Dictionary<DateOnly, Zoom>();
        while (await reader.ReadAsync(cancellationToken))
        {
            kept[reader.GetFieldValue<DateOnly>(0)] = new(reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4));
        }
        return kept;
    }

    /// <summary>Keeps the same details for each of these days, in place of what was there.</summary>
    public async Task KeepAsync(DateOnly[] days, Zoom zoom, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            """
            insert into meeting_zoom (meeting_on, link, number, passcode, phone) select day, $2, $3, $4, $5 from unnest($1) day
            on conflict (meeting_on) do update set
                link = excluded.link, number = excluded.number, passcode = excluded.passcode, phone = excluded.phone, changed_at = now()
            """);
        command.Parameters.AddWithValue(days);
        command.Parameters.AddWithValue(zoom.Link);
        command.Parameters.AddWithValue(zoom.Number);
        command.Parameters.AddWithValue(zoom.Passcode);
        command.Parameters.AddWithValue(zoom.Phone);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

/// <summary>A meeting as a calendar takes it, in the iCalendar form (RFC 5545).</summary>
public static class MeetingCalendar
{
    // Seattle's time, with the days the clocks change, so the image needs no list of time zones.
    private const string Seattle = """
        BEGIN:VTIMEZONE
        TZID:America/Los_Angeles
        BEGIN:DAYLIGHT
        DTSTART:20070311T020000
        RRULE:FREQ=YEARLY;BYMONTH=3;BYDAY=2SU
        TZOFFSETFROM:-0800
        TZOFFSETTO:-0700
        TZNAME:PDT
        END:DAYLIGHT
        BEGIN:STANDARD
        DTSTART:20071104T020000
        RRULE:FREQ=YEARLY;BYMONTH=11;BYDAY=1SU
        TZOFFSETFROM:-0700
        TZOFFSETTO:-0800
        TZNAME:PST
        END:STANDARD
        END:VTIMEZONE
        """;

    /// <summary>`place` and `zoom` are given for a member only. `page` is the meeting's page.</summary>
    public static string Write(Meeting meeting, string page, string? place, Zoom? zoom, DateTimeOffset now)
    {
        // A meeting with no time yet takes the whole day, and so does a day something closes.
        string[] when = meeting is { Time: { } time, Kind: not Kinds.Nominations } && meeting.Date.ToDateTime(time) is var starts
            ? [$"DTSTART;TZID=America/Los_Angeles:{starts:yyyyMMdd'T'HHmmss}", $"DTEND;TZID=America/Los_Angeles:{starts.AddHours(1):yyyyMMdd'T'HHmmss}"]
            : [$"DTSTART;VALUE=DATE:{meeting.Date:yyyyMMdd}", $"DTEND;VALUE=DATE:{meeting.Date.AddDays(1):yyyyMMdd}", "TRANSP:TRANSPARENT"];
        var name = meeting.Kind switch
        {
            Kinds.Annual => "Escala annual meeting",
            Kinds.Nominations => "Escala Board nominations close" + (meeting.Time is { } closes ? string.Create(CultureInfo.InvariantCulture, $" at {closes:h:mm tt}") : ""),
            _ => "Escala Board meeting",
        };
        var about = zoom is null ? page : string.Join('\n', new[]
        {
            $"Join on Zoom: {zoom.Link}",
            zoom.Number.Length > 0 ? $"Meeting ID: {zoom.Number}" : "",
            zoom.Passcode.Length > 0 ? $"Passcode: {zoom.Passcode}" : "",
            zoom.Phone.Length > 0 ? $"By phone: {zoom.Phone}" : "",
            "",
            page,
        }.Where((line, at) => line.Length > 0 || at == 4));
        string[] lines =
        [
            "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//Inside Escala//Meetings//EN", "METHOD:PUBLISH",
            .. Seattle.ReplaceLineEndings("\n").Split('\n'),
            "BEGIN:VEVENT",
            $"UID:{meeting.Kind}-{meeting.Date:yyyy-MM-dd}@insideescala.com",
            $"DTSTAMP:{now.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}",
            .. when,
            $"SUMMARY:{Escaped(name)}",
            .. place is null ? Array.Empty<string>() : [$"LOCATION:{Escaped($"{place}, Escala")}"],
            $"DESCRIPTION:{Escaped(about)}",
            $"URL:{page}",
            "END:VEVENT", "END:VCALENDAR",
        ];
        return string.Concat(lines.Select(line => Folded(line) + "\r\n"));
    }

    private static string Escaped(string text) =>
        text.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n");

    /// <summary>A line of at most 75 bytes, carried on after a space where it is longer.</summary>
    private static string Folded(string line)
    {
        var folded = new StringBuilder();
        var room = 75;
        foreach (var rune in line.EnumerateRunes())
        {
            if (rune.Utf8SequenceLength > room)
            {
                folded.Append("\r\n ");
                room = 74;
            }
            folded.Append(rune);
            room -= rune.Utf8SequenceLength;
        }
        return folded.ToString();
    }
}
