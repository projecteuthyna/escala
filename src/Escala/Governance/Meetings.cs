using System.Text;
using System.Text.Json;
using Npgsql;

namespace Escala.Governance;

/// <summary>One thing on an agenda, or one thing decided. `Speak` marks a part where owners may.</summary>
public sealed record Item(string Title, string? Note, bool? Speak, string? Outcome);

/// <summary>Something one meeting has that others don't, such as a vote to go over.</summary>
public sealed record Part(string Title, string Text);

/// <summary>A Board meeting as it is kept. The minutes are in once there is a list of what was decided.</summary>
public sealed record Meeting(DateOnly Date, TimeOnly Time, string Place, string? Earlier, Part[]? Parts, Item[]? Agenda, Item[]? Decided, string? Raised);

/// <summary>The Board's meetings, and the agenda one has until its own is out.</summary>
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
public sealed record Zoom(string Link, string Number, string Passcode, string Phone)
{
    public const int LongestLink = 500;
    public const int LongestDetail = 40;

    /// <summary>Whether a link is one of Zoom's own, so nothing else can be put behind the button.</summary>
    public static bool IsZoomLink(string link) =>
        link.Length <= LongestLink && Uri.TryCreate(link, UriKind.Absolute, out var to) && to.Scheme == Uri.UriSchemeHttps && to.UserInfo.Length == 0
        && (to.Host == "zoom.us" || to.Host.EndsWith(".zoom.us", StringComparison.Ordinal));
}

/// <summary>How to join each meeting on Zoom, by the meeting's day.</summary>
public sealed class ZoomStore(NpgsqlDataSource database)
{
    public async Task<HashSet<DateOnly>> DaysAsync(CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("select meeting_on from meeting_zoom");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var days = new HashSet<DateOnly>();
        while (await reader.ReadAsync(cancellationToken))
        {
            days.Add(reader.GetFieldValue<DateOnly>(0));
        }
        return days;
    }

    public async Task<Zoom?> FindAsync(DateOnly day, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("select link, number, passcode, phone from meeting_zoom where meeting_on = $1");
        command.Parameters.AddWithValue(day);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? new Zoom(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)) : null;
    }

    /// <summary>Keeps the same details for each of these days, in place of what was there. With none, takes away what was there.</summary>
    public async Task KeepAsync(DateOnly[] days, Zoom? zoom, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(zoom is null
            ? "delete from meeting_zoom where meeting_on = any($1)"
            : """
              insert into meeting_zoom (meeting_on, link, number, passcode, phone) select day, $2, $3, $4, $5 from unnest($1) day
              on conflict (meeting_on) do update set
                  link = excluded.link, number = excluded.number, passcode = excluded.passcode, phone = excluded.phone, changed_at = now()
              """);
        command.Parameters.AddWithValue(days);
        if (zoom is not null)
        {
            command.Parameters.AddWithValue(zoom.Link);
            command.Parameters.AddWithValue(zoom.Number);
            command.Parameters.AddWithValue(zoom.Passcode);
            command.Parameters.AddWithValue(zoom.Phone);
        }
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
        var starts = meeting.Date.ToDateTime(meeting.Time);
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
            $"UID:board-{meeting.Date:yyyy-MM-dd}@insideescala.com",
            $"DTSTAMP:{now.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}",
            $"DTSTART;TZID=America/Los_Angeles:{starts:yyyyMMdd'T'HHmmss}",
            $"DTEND;TZID=America/Los_Angeles:{starts.AddHours(1):yyyyMMdd'T'HHmmss}",
            "SUMMARY:Escala Board meeting",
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
