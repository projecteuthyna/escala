using System.Text.Json;
using System.Text.RegularExpressions;
using Escala.Surveys;
using Npgsql;
using NpgsqlTypes;

namespace Escala.News;

/// <summary>Someone to write to or call.</summary>
public sealed record Contact(string Name, string? Role = null, string? Email = null, string? Phone = null);

/// <summary>
/// Something with a date: a meeting, a room that is taken, something on in the city. `Until` is its last day where it
/// runs for more than one, and `Time` is as it would be said, such as '3 to 5 PM'. `Page` is where on the site there is more.
/// </summary>
public sealed record Dated(DateOnly On, string Title, DateOnly? Until = null, string? Time = null, string? Place = null, string? Note = null, string? Page = null);

/// <summary>Who is on, one day.</summary>
public sealed record OnDuty(DateOnly On, string[] Names);

/// <summary>
/// One piece of a story. What it says and not how it looks, which is the page's to decide for the screen it is on.
/// Words are paragraphs of plain text, and a letter's `Headings` are those of them that head what follows.
/// Which of the others a piece has goes by its kind.
/// </summary>
public sealed record Piece(
    string Kind, string? Title = null, string[]? Words = null, string[]? Signed = null,
    Contact[]? Contacts = null, Dated[]? Dates = null, OnDuty[]? Days = null, string[]? Headings = null);

/// <summary>A document that goes with a story: a PDF, by its path in the record. The site serves the copy of it kept with its own documents.</summary>
public sealed record Attached(string Name, string File);

/// <summary>
/// A story as it is kept. `Day` is the day it came out, and `Origin` the message in the record it was made from.
/// While it is not `Live` it is a draft, which only an admin is shown.
/// </summary>
public sealed record Story(
    string Slug, DateOnly Day, string Source, string Glyph, string Headline, string? Line, Piece[] Pieces, Attached[] Documents, string? Origin, bool Live);

/// <summary>The kinds of piece there are.</summary>
public static class PieceKinds
{
    /// <summary>Words, under a title or not, and whom to write to where they say so.</summary>
    public const string Text = "text";

    /// <summary>A letter shown on the Escala letterhead, from its greeting to its signature.</summary>
    public const string Letter = "letter";
    public const string Dates = "dates";
    public const string Schedule = "schedule";
    public const string Contacts = "contacts";
}

/// <summary>What a story may say, checked before it is kept.</summary>
public static partial class StoryRules
{
    /// <summary>Who a story can be from.</summary>
    public const string Management = "management";

    public static readonly string[] Glyphs = ["bell", "calendar", "car", "clock", "concierge", "key", "landmark", "mail", "newspaper", "package", "person", "people", "stairs", "trash", "warning", "wine", "wrench"];

    /// <summary>Where the site keeps its copy of a story's document: under `news/` in its own documents, at the file's path in the record.</summary>
    public static string Served(string file) => "news/" + file;

    public const int Short = 200;
    public const int Long = 4000;
    public const int Most = 60;

    [GeneratedRegex(@"^[^/\\\p{C}][^\\\p{C}]*\.pdf$", RegexOptions.IgnoreCase)]
    private static partial Regex Pdf();

    [GeneratedRegex(@"^/[a-z0-9][a-z0-9/-]*$")]
    private static partial Regex OurPage();

    [GeneratedRegex(@"^[^@\s<>]+@[^@\s<>]+\.[^@\s<>]+$")]
    private static partial Regex Email();

    /// <summary>What is wrong with a story, in words for whoever is keeping it, or null where nothing is.</summary>
    public static string? Problem(Story story)
    {
        if (!SurveyRules.Slug().IsMatch(story.Slug))
        {
            return "slug is lower-case letters, digits and hyphens, starting with a letter or digit, at most 63 characters.";
        }
        if (story.Source != Management)
        {
            return $"source is '{Management}'.";
        }
        if (!Glyphs.Contains(story.Glyph))
        {
            return $"glyph is one of {string.Join(", ", Glyphs)}.";
        }
        if (!Said(story.Headline, Short))
        {
            return $"A story has a headline of at most {Short} characters.";
        }
        if (Over(story.Line, 600))
        {
            return "line is at most 600 characters.";
        }
        if (Over(story.Origin, 600))
        {
            return "origin is at most 600 characters.";
        }
        if (story.Pieces.Length is 0 or > Most)
        {
            return $"A story has 1 to {Most} pieces.";
        }
        if (story.Pieces.Count(p => p.Kind == PieceKinds.Letter) > 1)
        {
            return "A story has one letter at most.";
        }
        if (story.Documents.Length > 10 || story.Documents.Any(d => !Said(d.Name, Short) || Over(d.File, 600) || d.File.Contains("..") || !Pdf().IsMatch(d.File)))
        {
            return $"A story has at most 10 documents, each with a name of at most {Short} characters and a file: a PDF's path in the record container, as it is listed there.";
        }
        return story.Pieces.Select((piece, at) => Problem(piece) is { } problem ? $"Piece {at + 1}: {problem}" : null).FirstOrDefault(p => p is not null);
    }

    private static string? Problem(Piece piece)
    {
        if (Over(piece.Title, Short))
        {
            return $"title is at most {Short} characters.";
        }
        if (piece.Words is { } words && (words.Length > Most || words.Any(w => !Said(w, Long))))
        {
            return $"words is at most {Most} paragraphs, each of 1 to {Long} characters.";
        }
        if (piece.Contacts is { } contacts && (contacts.Length > Most || contacts.Any(c => !Said(c.Name, Short) || Over(c.Role, Short) || Over(c.Phone, 40) || Over(c.Email, Short) || (c.Email is not null && !Email().IsMatch(c.Email)))))
        {
            return $"each contact has a name, and may have a role, an email address and a phone number.";
        }
        // Only what goes with the kind, so nothing is kept that the page would leave out.
        (string Name, bool Given, string[] Kinds)[] has =
        [
            ("words", piece.Words is { Length: > 0 }, [PieceKinds.Text, PieceKinds.Letter]),
            ("signed", piece.Signed is { Length: > 0 }, [PieceKinds.Letter]),
            ("contacts", piece.Contacts is { Length: > 0 }, [PieceKinds.Text, PieceKinds.Contacts]),
            ("dates", piece.Dates is { Length: > 0 }, [PieceKinds.Dates]),
            ("days", piece.Days is { Length: > 0 }, [PieceKinds.Schedule]),
            ("headings", piece.Headings is { Length: > 0 }, [PieceKinds.Letter]),
        ];
        if (has.FirstOrDefault(h => h.Given && !h.Kinds.Contains(piece.Kind)).Name is { } stray)
        {
            return $"a {piece.Kind} has no {stray}.";
        }
        switch (piece.Kind)
        {
            case PieceKinds.Text:
                return has[0].Given ? null : "a text has words.";
            case PieceKinds.Letter:
                return !has[0].Given || piece.Title is not null ? "a letter has words, and no title of its own."
                    : piece.Signed is { } signed && (signed.Length > 6 || signed.Any(s => !Said(s, Short))) ? $"signed is at most 6 lines of at most {Short} characters."
                    : piece.Headings?.Any(h => !Said(h, Short) || !piece.Words!.Contains(h)) == true ? $"each of headings is one of the letter's words, exactly, and at most {Short} characters." : null;
            case PieceKinds.Dates:
                return piece.Title is null || !has[3].Given || piece.Dates!.Length > Most ? $"dates has a title and 1 to {Most} dates."
                    : piece.Dates.Any(d => !Said(d.Title, Short) || Over(d.Time, Short) || Over(d.Place, Short) || Over(d.Note, 600) || d.Until < d.On) ? "each date has a title, and an until that is not before it."
                    : piece.Dates.Any(d => d.Page is not null && (Over(d.Page, Short) || !OurPage().IsMatch(d.Page))) ? "page is a page of the site's own, such as /governance/meetings/2031-05-06."
                    : null;
            case PieceKinds.Schedule:
                return piece.Title is null || !has[4].Given || piece.Days!.Length > 42 ? "a schedule has a title and 1 to 42 days."
                    : piece.Days.Any(d => d.Names is not { Length: > 0 and <= 30 } || d.Names.Any(n => !Said(n, 100))) ? "each day has the names of who is on."
                    : piece.Days.DistinctBy(d => d.On).Count() != piece.Days.Length ? "a schedule has each day once." : null;
            case PieceKinds.Contacts:
                return piece.Title is null || !has[2].Given ? "contacts has a title and the contacts." : null;
            default:
                return "kind is text, letter, dates, schedule or contacts.";
        }
    }

    private static bool Said(string? words, int most) => !string.IsNullOrWhiteSpace(words) && words.Length <= most;

    private static bool Over(string? words, int most) => words?.Length > most;
}

/// <summary>The stories as they are kept in the database. Each time one is changed, what it was before is kept in story_versions.</summary>
public sealed class StoryStore(NpgsqlDataSource database)
{
    private static readonly JsonSerializerOptions Form = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private const string Columns = "slug, day, source, glyph, headline, line, pieces::text, documents::text, origin, live";

    private static Story AsStory(NpgsqlDataReader row) => new(
        row.GetString(0), row.GetFieldValue<DateOnly>(1), row.GetString(2), row.GetString(3), row.GetString(4), row.IsDBNull(5) ? null : row.GetString(5),
        JsonSerializer.Deserialize<Piece[]>(row.GetString(6), Form) ?? [], JsonSerializer.Deserialize<Attached[]>(row.GetString(7), Form) ?? [],
        row.IsDBNull(8) ? null : row.GetString(8), row.GetBoolean(9));

    /// <summary>The stories, the newest first, with the drafts or without.</summary>
    public async Task<Story[]> ListAsync(bool drafts, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand($"select {Columns} from stories where live or $1 order by day desc, made_at desc");
        command.Parameters.AddWithValue(drafts);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var all = new List<Story>();
        while (await reader.ReadAsync(cancellationToken))
        {
            all.Add(AsStory(reader));
        }
        return [.. all];
    }

    /// <summary>Whether a story has come out since this account last opened News, or at all where it never has.</summary>
    public async Task<bool> AnyNewAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            "select exists (select 1 from stories where live and published_at > coalesce((select opened_at from news_opened where account_id = $1), '-infinity'))");
        command.Parameters.AddWithValue(account);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>The stories that came out since this account last opened News. None where it never has, since then all of them would be.</summary>
    public async Task<HashSet<string>> NewAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("select slug from stories, news_opened where live and account_id = $1 and published_at > opened_at");
        command.Parameters.AddWithValue(account);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var slugs = new HashSet<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            slugs.Add(reader.GetString(0));
        }
        return slugs;
    }

    /// <summary>Notes that this account has News open now, in place of when it last did.</summary>
    public async Task OpenedAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            "insert into news_opened (account_id) values ($1) on conflict (account_id) do update set opened_at = now()");
        command.Parameters.AddWithValue(account);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<Story?> FindAsync(string slug, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand($"select {Columns} from stories where slug = $1");
        command.Parameters.AddWithValue(slug);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? AsStory(reader) : null;
    }

    /// <summary>Keeps a story in place of the one with its slug, or as a new one.</summary>
    public async Task KeepAsync(Story story, CancellationToken cancellationToken)
    {
        await using var batch = database.CreateBatch();
        var before = new NpgsqlBatchCommand("insert into story_versions (slug, story) select slug, to_jsonb(s) from stories s where slug = $1");
        before.Parameters.AddWithValue(story.Slug);
        batch.BatchCommands.Add(before);
        var keep = new NpgsqlBatchCommand(
            """
            insert into stories (slug, day, source, glyph, headline, line, pieces, documents, origin, live, published_at)
            values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, case when $10 then now() end)
            on conflict (slug) do update set
                day = excluded.day, source = excluded.source, glyph = excluded.glyph, headline = excluded.headline, line = excluded.line,
                pieces = excluded.pieces, documents = excluded.documents, origin = excluded.origin, live = excluded.live, changed_at = now(),
                published_at = coalesce(stories.published_at, excluded.published_at)
            """);
        void Add(NpgsqlDbType type, object? value) => keep.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = type, Value = value ?? DBNull.Value });
        Add(NpgsqlDbType.Text, story.Slug);
        Add(NpgsqlDbType.Date, story.Day);
        Add(NpgsqlDbType.Text, story.Source);
        Add(NpgsqlDbType.Text, story.Glyph);
        Add(NpgsqlDbType.Text, story.Headline);
        Add(NpgsqlDbType.Text, story.Line);
        Add(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(story.Pieces, Form));
        Add(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(story.Documents, Form));
        Add(NpgsqlDbType.Text, story.Origin);
        Add(NpgsqlDbType.Boolean, story.Live);
        batch.BatchCommands.Add(keep);
        await batch.ExecuteNonQueryAsync(cancellationToken);
    }
}
