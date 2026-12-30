using Npgsql;

namespace Escala.Home;

/// <summary>What the page of an app that isn't open yet says: a headline, the paragraphs under it, and what it asks.</summary>
public sealed record Coming(string App, string Title, string[] Paragraphs, string Ask);

/// <summary>The words on the pages of the apps that aren't open yet.</summary>
public sealed class ComingSoonStore(NpgsqlDataSource database)
{
    public const int Line = 200;
    public const int Paragraph = 600;
    public const int Paragraphs = 4;

    /// <summary>The apps, each by its address on the site.</summary>
    public static readonly string[] Apps = ["news", "living-here"];

    public async Task<Coming?> ReadAsync(string app, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("select app, title, paragraphs, ask from coming_soon where app = $1");
        command.Parameters.AddWithValue(app);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? new(reader.GetString(0), reader.GetString(1), reader.GetFieldValue<string[]>(2), reader.GetString(3))
            : null;
    }

    /// <summary>Keeps an app's words in place of the ones it had.</summary>
    public async Task KeepAsync(Coming coming, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            """
            insert into coming_soon (app, title, paragraphs, ask) values ($1, $2, $3, $4)
            on conflict (app) do update set title = excluded.title, paragraphs = excluded.paragraphs, ask = excluded.ask
            """);
        command.Parameters.AddWithValue(coming.App);
        command.Parameters.AddWithValue(coming.Title);
        command.Parameters.AddWithValue(coming.Paragraphs);
        command.Parameters.AddWithValue(coming.Ask);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
