using Npgsql;
using NpgsqlTypes;

namespace Escala.Home;

/// <summary>Something good to know: a line, a few words under it, and the days it is shown from and until, where it has them.</summary>
public sealed record Known(long Id, string Title, string Body, DateOnly? From, DateOnly? Until);

/// <summary>What the home page says is good to know. The days are Seattle's.</summary>
public sealed class GoodToKnowStore(NpgsqlDataSource database)
{
    public const int Title = 200;
    public const int Body = 600;

    private const string Columns = "id, title, body, shows_from, shows_until";
    private const string Today = "(now() at time zone 'America/Los_Angeles')::date";

    private static Known AsKnown(NpgsqlDataReader row) => new(
        row.GetInt64(0), row.GetString(1), row.GetString(2),
        row.IsDBNull(3) ? null : row.GetFieldValue<DateOnly>(3), row.IsDBNull(4) ? null : row.GetFieldValue<DateOnly>(4));

    /// <summary>All of them, the newest first.</summary>
    public async Task<Known[]> ListAsync(CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand($"select {Columns} from good_to_know order by id desc");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var all = new List<Known>();
        while (await reader.ReadAsync(cancellationToken))
        {
            all.Add(AsKnown(reader));
        }
        return [.. all];
    }

    /// <summary>The one the home page shows today: the newest whose days take today in. Null where there is none.</summary>
    public async Task<Known?> CurrentAsync(CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            $"""
            select {Columns} from good_to_know
            where (shows_from is null or shows_from <= {Today}) and (shows_until is null or shows_until >= {Today})
            order by id desc limit 1
            """);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? AsKnown(reader) : null;
    }

    /// <summary>Keeps a new one, or changes the one with this id. Null where there is none with that id.</summary>
    public async Task<Known?> KeepAsync(long? id, string title, string body, DateOnly? from, DateOnly? until, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(id is null
            ? $"insert into good_to_know (title, body, shows_from, shows_until) values ($1, $2, $3, $4) returning {Columns}"
            : $"update good_to_know set title = $1, body = $2, shows_from = $3, shows_until = $4 where id = $5 returning {Columns}");
        command.Parameters.AddWithValue(title);
        command.Parameters.AddWithValue(body);
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Date, Value = from is { } first ? first : DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Date, Value = until is { } last ? last : DBNull.Value });
        if (id is { } which)
        {
            command.Parameters.AddWithValue(which);
        }
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? AsKnown(reader) : null;
    }

    public async Task<bool> RemoveAsync(long id, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("delete from good_to_know where id = $1");
        command.Parameters.AddWithValue(id);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }
}

public static class HomeEndpoints
{
    private sealed record Shown(string Title, string Body);

    public static void MapHome(this WebApplication app)
    {
        // For everyone, signed in or not.
        app.MapGet("/api/good-to-know", async (HttpContext context, CancellationToken cancellationToken) =>
            context.RequestServices.GetService<GoodToKnowStore>() is { } store && await store.CurrentAsync(cancellationToken) is { } known
                ? Results.Ok(new Shown(known.Title, known.Body))
                : Results.NotFound());

        app.MapGet("/api/coming-soon/{name}", async (string name, HttpContext context, CancellationToken cancellationToken) =>
            context.RequestServices.GetService<ComingSoonStore>() is { } store && await store.ReadAsync(name, cancellationToken) is { } coming
                ? Results.Ok(coming)
                : Results.NotFound());
    }
}
