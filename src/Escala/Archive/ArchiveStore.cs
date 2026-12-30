using System.Globalization;
using Npgsql;
using NpgsqlTypes;

namespace Escala.Archive;

/// <summary>
/// A document in the archive. A meeting's has the day and the kind of meeting,
/// and is a file. One the Association is governed by has the page it is on. One
/// that is blocked is listed, and can't be opened or searched.
/// </summary>
public sealed record Document(string Id, string Title, DateOnly? Date, string Kind, string? Href = null, bool Blocked = false);

/// <summary>A passage that answers a search, and the document it is in.</summary>
public sealed record Found(string Document, string Title, DateOnly? Date, string Kind, string? Href, int? Page, string? Heading, string Body);

/// <summary>The archive as it is kept in the database: its documents, and the passages they are searched by.</summary>
public sealed class ArchiveStore(NpgsqlDataSource database)
{
    /// <summary>How many passages a search answers with.</summary>
    public const int Most = 12;

    /// <summary>
    /// How far a passage's meaning may be from what was asked and still count.
    /// It belongs to the model: with this one, what the records do speak of is
    /// nearer, and what has nothing to do with them is farther.
    /// </summary>
    private const double Farthest = 0.72;

    /// <summary>The documents of the meetings, the newest first.</summary>
    public async Task<Document[]> MeetingsAsync(CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            "select id, title, held_on, kind, href, exists (select 1 from archive_blocked where document = id) from archive_documents where held_on is not null order by held_on desc, kind, place");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var documents = new List<Document>();
        while (await reader.ReadAsync(cancellationToken))
        {
            documents.Add(new(reader.GetString(0), reader.GetString(1), reader.GetFieldValue<DateOnly>(2), reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetBoolean(5)));
        }
        return [.. documents];
    }

    /// <summary>Whether there is a file by this name that may be opened.</summary>
    public async Task<bool> HasFileAsync(string id, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("select exists (select 1 from archive_documents where id = $1 and held_on is not null) and not exists (select 1 from archive_blocked where document = $1)");
        command.Parameters.AddWithValue(id);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>Blocks the meetings' documents by these names, or opens them again. Returns the names there is no such document for, and changes nothing if there are any.</summary>
    public async Task<string[]> SetBlockedAsync(string[] ids, bool blocked, CancellationToken cancellationToken)
    {
        var there = (await MeetingsAsync(cancellationToken)).Select(d => d.Id).ToHashSet();
        string[] unknown = [.. ids.Where(id => !there.Contains(id))];
        if (unknown.Length == 0)
        {
            await using var command = database.CreateCommand(blocked
                ? "insert into archive_blocked (document) select distinct unnest($1) on conflict do nothing"
                : "delete from archive_blocked where document = any($1)");
            command.Parameters.AddWithValue(ids);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        return unknown;
    }

    /// <summary>Each document there is, with the mark of what it was made from.</summary>
    public async Task<Dictionary<string, string>> MarksAsync(CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("select id, mark from archive_documents");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var marks = new Dictionary<string, string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            marks[reader.GetString(0)] = reader.GetString(1);
        }
        return marks;
    }

    /// <summary>Keeps a document and its passages in place of what was there. The passages have no meaning until they are given one.</summary>
    public async Task KeepAsync(Document document, int place, string mark, IReadOnlyList<Passage> passages, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var command = new NpgsqlCommand(
            """
            with gone as (delete from archive_passages where document = $1)
            insert into archive_documents (id, title, held_on, kind, href, place, mark) values ($1, $2, $3, $4, $5, $6, $7)
            on conflict (id) do update set title = excluded.title, held_on = excluded.held_on, kind = excluded.kind, href = excluded.href, place = excluded.place, mark = excluded.mark
            """, connection))
        {
            command.Parameters.AddWithValue(document.Id);
            command.Parameters.AddWithValue(document.Title);
            command.Parameters.Add(new() { NpgsqlDbType = NpgsqlDbType.Date, Value = (object?)document.Date ?? DBNull.Value });
            command.Parameters.AddWithValue(document.Kind);
            command.Parameters.Add(new() { NpgsqlDbType = NpgsqlDbType.Text, Value = (object?)document.Href ?? DBNull.Value });
            command.Parameters.AddWithValue(place);
            command.Parameters.AddWithValue(mark);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await using (var command = new NpgsqlCommand(
            """
            insert into archive_passages (document, page, anchor, heading, body)
            select $1, page, anchor, coalesce(heading, ''), body from unnest($2, $3, $4, $5) with ordinality as given (page, anchor, heading, body, at) order by at
            """, connection))
        {
            command.Parameters.AddWithValue(document.Id);
            command.Parameters.AddWithValue(NpgsqlDbType.Array | NpgsqlDbType.Integer, passages.Select(p => p.Page).ToArray());
            command.Parameters.AddWithValue(NpgsqlDbType.Array | NpgsqlDbType.Text, passages.Select(p => p.Anchor).ToArray());
            command.Parameters.AddWithValue(NpgsqlDbType.Array | NpgsqlDbType.Text, passages.Select(p => p.Heading).ToArray());
            command.Parameters.AddWithValue(NpgsqlDbType.Array | NpgsqlDbType.Text, passages.Select(p => p.Body).ToArray());
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RemoveAsync(string[] ids, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("delete from archive_documents where id = any($1)");
        command.Parameters.AddWithValue(ids);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>The next passages that have no meaning yet, each as the model is to read it: what it is from, then what it says.</summary>
    public async Task<(long Id, string Text)[]> WithoutMeaningAsync(int most, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            """
            select p.id, d.title, d.kind, d.held_on, p.heading, p.body
            from archive_passages p join archive_documents d on d.id = p.document
            where p.meaning is null order by d.held_on desc nulls first, p.id limit $1
            """);
        command.Parameters.AddWithValue(most);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var passages = new List<(long, string)>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var from = reader.IsDBNull(3)
                ? reader.GetString(1)
                : $"{reader.GetString(1)}, {Archives.NameOf(reader.GetString(2))}, {reader.GetFieldValue<DateOnly>(3).ToString("MMMM d, yyyy", CultureInfo.InvariantCulture)}";
            passages.Add((reader.GetInt64(0), string.Join('\n', new[] { from, reader.GetString(4), reader.GetString(5) }.Where(said => said.Length > 0))));
        }
        return [.. passages];
    }

    public async Task GiveMeaningAsync(long[] ids, float[][] meanings, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            "update archive_passages p set meaning = given.meaning::halfvec from unnest($1, $2) as given (id, meaning) where p.id = given.id");
        command.Parameters.AddWithValue(ids);
        command.Parameters.AddWithValue(meanings.Select(Written).ToArray());
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// The passages closest to what was asked. Those nearest in meaning and
    /// those that have its words are each put in order, and a passage high in
    /// either comes first. `meaning` is null where the model couldn't be
    /// asked, and then any of the words will do. One passage is given from each
    /// document, or from each part of a governing one, and what several
    /// documents say in the very same words is given once, from the newest.
    /// Nothing is given from a document that is blocked.
    /// </summary>
    public async Task<Found[]> SearchAsync(string asked, float[]? meaning, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            """
            with asked as (
                select case when $2::text is null then replace(plainto_tsquery('english', $1)::text, '&', '|')::tsquery else websearch_to_tsquery('english', $1) end as words
            ), near as (
                select id, row_number() over (order by away) as at from (
                    select id, meaning <=> $2::halfvec as away from archive_passages where $2::text is not null and meaning is not null and document not in (select document from archive_blocked) order by away limit 80) n where away < $4
            ), saying as (
                select id, row_number() over (order by good desc, id desc) as at from (
                    select id, ts_rank(words, (select words from asked)) as good from archive_passages where words @@ (select words from asked) and document not in (select document from archive_blocked) order by good desc, id desc limit 80) s
            ), scored as (
                select id, coalesce(1.0 / (20 + near.at), 0) + coalesce(0.5 / (20 + saying.at), 0) as score from near full join saying using (id)
            ), best as (
                select distinct on (p.document, p.anchor) p.id, s.score from scored s join archive_passages p using (id) order by p.document, p.anchor, s.score desc, p.id
            ), once as (
                select distinct on (md5(p.body)) b.id, b.score from best b join archive_passages p using (id) join archive_documents d on d.id = p.document
                order by md5(p.body), d.held_on desc nulls first, p.id
            )
            select d.id, d.title, d.held_on, d.kind, d.href, p.page, p.heading, p.body, p.anchor
            from once b join archive_passages p using (id) join archive_documents d on d.id = p.document
            order by b.score desc, d.held_on desc nulls last, p.id limit $3
            """);
        command.Parameters.AddWithValue(asked);
        command.Parameters.Add(new() { NpgsqlDbType = NpgsqlDbType.Text, Value = meaning is null ? DBNull.Value : Written(meaning) });
        command.Parameters.AddWithValue(Most);
        command.Parameters.AddWithValue(Farthest);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var found = new List<Found>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var href = reader.IsDBNull(4) ? null : reader.GetString(4) + (reader.IsDBNull(8) ? "" : $"#{reader.GetString(8)}");
            found.Add(new(reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetFieldValue<DateOnly>(2), reader.GetString(3), href,
                reader.IsDBNull(5) ? null : reader.GetInt32(5), reader.GetString(6) is { Length: > 0 } heading ? heading : null, reader.GetString(7)));
        }
        return [.. found];
    }

    private static string Written(float[] meaning) => $"[{string.Join(',', meaning.Select(n => n.ToString("R", CultureInfo.InvariantCulture)))}]";
}
