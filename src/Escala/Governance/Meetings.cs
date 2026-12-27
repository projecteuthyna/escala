using System.Globalization;
using System.Text;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;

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
/// what the directors were sent to read, are files under `site/` in the documents container.
/// </summary>
public sealed record Meeting(
    DateOnly Date, TimeOnly? Time, string? Place, string? Earlier, Part[]? Parts, Item[]? Agenda, Item[]? Decided, string? Raised, Zoom? Zoom = null,
    string Kind = Kinds.Board, string? Line = null, string? Email = null, string? Form = null, string? Package = null);

/// <summary>The dates, and the agenda a Board meeting has until its own is out.</summary>
public sealed record MeetingList(Item[] Usual, Meeting[] Meetings);

/// <summary>What a meeting may say, checked before it is kept.</summary>
public static partial class MeetingRules
{
    public const int Title = 200;
    public const int Words = 2000;
    public const int Most = 60;

    /// <summary>A file's path under `site/` in the documents container: lower-case names, and a PDF.</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"^[a-z0-9][a-z0-9-]*(/[a-z0-9][a-z0-9-]*)*\.pdf$")]
    private static partial System.Text.RegularExpressions.Regex Path();

    /// <summary>What is wrong with a meeting, in words for whoever is keeping it, or null where nothing is.</summary>
    public static string? Problem(Meeting meeting)
    {
        if (meeting.Kind is not (Kinds.Board or Kinds.Annual or Kinds.Nominations))
        {
            return $"kind is '{Kinds.Board}', '{Kinds.Annual}' or '{Kinds.Nominations}'.";
        }
        foreach (var (name, path) in new[] { ("form", meeting.Form), ("package", meeting.Package) })
        {
            if (path is not null && (path.Length > Title || !Path().IsMatch(path)))
            {
                return $"{name} is a PDF's path under site/ in the documents container, such as packages/2031-05-06.pdf.";
            }
        }
        foreach (var (name, said) in new[] { ("line", meeting.Line), ("place", meeting.Place), ("email", meeting.Email) })
        {
            if (said?.Length > Title)
            {
                return $"{name} is at most {Title} characters.";
            }
        }
        foreach (var (name, said) in new[] { ("earlier", meeting.Earlier), ("raised", meeting.Raised) })
        {
            if (said?.Length > Words)
            {
                return $"{name} is at most {Words} characters.";
            }
        }
        foreach (var (name, items) in new[] { ("agenda", meeting.Agenda), ("decided", meeting.Decided) })
        {
            if (Problem(name, items) is { } problem)
            {
                return problem;
            }
        }
        if (meeting.Parts?.Length > Most)
        {
            return $"parts has at most {Most}.";
        }
        foreach (var part in meeting.Parts ?? [])
        {
            if (string.IsNullOrWhiteSpace(part.Title) || part.Title.Length > Title || part.Text?.Length > Words)
            {
                return $"A part has a title of at most {Title} characters, and text of at most {Words}.";
            }
            if (Problem($"The part '{part.Title}'", part.Items) is { } problem)
            {
                return problem;
            }
        }
        return null;
    }

    public static string? Problem(string name, Item[]? items) =>
        items?.Length > Most ? $"{name} has at most {Most} items."
        : items?.Any(i => string.IsNullOrWhiteSpace(i.Title) || i.Title.Length > Title || i.Note?.Length > Words || i.Outcome?.Length > Title) == true
            ? $"{name}: each item has a title of at most {Title} characters, a note of at most {Words} and an outcome of at most {Title}."
            : null;
}

/// <summary>
/// The dates as they are kept in the database. How to join on Zoom is kept
/// apart, in meeting_zoom, and a meeting is read with it.
/// </summary>
public sealed class MeetingStore(NpgsqlDataSource database)
{
    private static readonly JsonSerializerOptions Form = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<MeetingList> ReadAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        Item[] usual = [];
        await using (var read = new NpgsqlCommand("select items::text from usual_agenda where kind = 'board'", connection))
        {
            if (await read.ExecuteScalarAsync(cancellationToken) is string kept)
            {
                usual = JsonSerializer.Deserialize<Item[]>(kept, Form) ?? [];
            }
        }
        await using var command = new NpgsqlCommand(
            """
            select m.held_on, m.kind, m.starts, m.line, m.place, m.earlier, m.email, m.raised, m.form, m.package,
                   m.agenda::text, m.decided::text, m.parts::text, z.link, z.number, z.passcode, z.phone
            from meetings m left join meeting_zoom z on z.meeting_on = m.held_on and z.link <> ''
            order by m.held_on
            """, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var meetings = new List<Meeting>();
        while (await reader.ReadAsync(cancellationToken))
        {
            string? Said(int at) => reader.IsDBNull(at) ? null : reader.GetString(at);
            T? Kept<T>(int at) where T : class => reader.IsDBNull(at) ? null : JsonSerializer.Deserialize<T>(reader.GetString(at), Form);
            meetings.Add(new Meeting(
                reader.GetFieldValue<DateOnly>(0), reader.IsDBNull(2) ? null : reader.GetFieldValue<TimeOnly>(2), Said(4), Said(5),
                Kept<Part[]>(12), Kept<Item[]>(10), Kept<Item[]>(11), Said(7),
                reader.IsDBNull(13) ? null : new Zoom(reader.GetString(13), reader.GetString(14), reader.GetString(15), reader.GetString(16)),
                reader.GetString(1), Said(3), Said(6), Said(8), Said(9)));
        }
        return new(usual, [.. meetings]);
    }

    /// <summary>Keeps a meeting in place of the one on its day, or as a new one. How to join on Zoom is not touched.</summary>
    public async Task KeepAsync(Meeting meeting, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            """
            insert into meetings (held_on, kind, starts, line, place, earlier, email, raised, form, package, agenda, decided, parts)
            values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13)
            on conflict (held_on) do update set
                kind = excluded.kind, starts = excluded.starts, line = excluded.line, place = excluded.place, earlier = excluded.earlier,
                email = excluded.email, raised = excluded.raised, form = excluded.form, package = excluded.package,
                agenda = excluded.agenda, decided = excluded.decided, parts = excluded.parts, changed_at = now()
            """);
        void Add(NpgsqlDbType type, object? value) => command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = type, Value = value ?? DBNull.Value });
        Add(NpgsqlDbType.Date, meeting.Date);
        Add(NpgsqlDbType.Text, meeting.Kind);
        Add(NpgsqlDbType.Time, meeting.Time);
        foreach (var said in new[] { meeting.Line, meeting.Place, meeting.Earlier, meeting.Email, meeting.Raised, meeting.Form, meeting.Package })
        {
            Add(NpgsqlDbType.Text, said);
        }
        Add(NpgsqlDbType.Jsonb, meeting.Agenda is null ? null : JsonSerializer.Serialize(meeting.Agenda, Form));
        Add(NpgsqlDbType.Jsonb, meeting.Decided is null ? null : JsonSerializer.Serialize(meeting.Decided, Form));
        Add(NpgsqlDbType.Jsonb, meeting.Parts is null ? null : JsonSerializer.Serialize(meeting.Parts, Form));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Takes a date away, with how to join it. False where there was none on that day.</summary>
    public async Task<bool> RemoveAsync(DateOnly day, CancellationToken cancellationToken)
    {
        await using var batch = database.CreateBatch();
        foreach (var sql in new[] { "delete from meeting_zoom where meeting_on = $1", "delete from meetings where held_on = $1" })
        {
            var command = new NpgsqlBatchCommand(sql);
            command.Parameters.AddWithValue(day);
            batch.BatchCommands.Add(command);
        }
        await batch.ExecuteNonQueryAsync(cancellationToken);
        return batch.BatchCommands[1].RecordsAffected > 0;
    }

    /// <summary>Keeps the agenda a Board meeting shows until it has one of its own.</summary>
    public async Task KeepUsualAsync(Item[] items, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            "insert into usual_agenda (kind, items) values ('board', $1) on conflict (kind) do update set items = excluded.items");
        command.Parameters.AddWithValue(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(items, Form));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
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
/// How to join a meeting on Zoom, by the meeting's day. With no link there is no way to join.
/// </summary>
public sealed class ZoomStore(NpgsqlDataSource database)
{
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
