using Azure.Core;
using Npgsql;

namespace Escala.Storage;

public sealed class DatabaseOptions
{
    /// <summary>The Postgres server. Left empty, the app keeps nothing between restarts: for tests and a laptop only.</summary>
    public string Host { get; set; } = "";
    public string Name { get; set; } = "escala";

    /// <summary>The Postgres role, which is the managed identity's name. It signs in with an Entra token.</summary>
    public string Username { get; set; } = "mi-escala";

    /// <summary>A whole connection string, for a test database that takes a password.</summary>
    public string ConnectionString { get; set; } = "";

    public bool Configured => Host.Length > 0 || ConnectionString.Length > 0;
}

public static class Database
{
    private const long SchemaLock = 0x45_53_43_41_4C_41; // "ESCALA"

    /// <summary>The tables, in the order they were added. A change is appended, never edited.</summary>
    private static readonly string[] Changes =
    [
        """
        create table session_keys (
            id serial primary key,
            name text not null,
            xml text not null,
            created_at timestamptz not null default now()
        );
        """,
    ];

    /// <summary>
    /// The data source for the app's database. It signs in as the managed
    /// identity with an Entra token for a password, so there is no password to keep.
    /// </summary>
    public static NpgsqlDataSource Connect(DatabaseOptions options, TokenCredential credential)
    {
        if (options.ConnectionString.Length > 0)
        {
            return NpgsqlDataSource.Create(options.ConnectionString);
        }
        var builder = new NpgsqlDataSourceBuilder(new NpgsqlConnectionStringBuilder
        {
            Host = options.Host, Database = options.Name, Username = options.Username,
            SslMode = SslMode.VerifyFull, MaxPoolSize = 10, Timeout = 15, CommandTimeout = 30,
        }.ConnectionString);
        var scope = new TokenRequestContext(["https://ossrdbms-aad.database.windows.net/.default"]);
        builder.UsePasswordProvider(
            _ => credential.GetToken(scope, default).Token,
            async (_, cancellationToken) => (await credential.GetTokenAsync(scope, cancellationToken)).Token);
        return builder.Build();
    }

    /// <summary>Makes the tables, if they aren't there. Safe to call again, and from several copies at once.</summary>
    public static async Task PrepareAsync(NpgsqlDataSource database, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await Run(connection, $"select pg_advisory_xact_lock({SchemaLock})", cancellationToken);
        await Run(connection, "create table if not exists escala_schema (version int primary key, applied_at timestamptz not null default now())", cancellationToken);
        await using var read = new NpgsqlCommand("select coalesce(max(version), 0) from escala_schema", connection);
        var applied = (int)(await read.ExecuteScalarAsync(cancellationToken))!;
        for (var version = applied + 1; version <= Changes.Length; version++)
        {
            await Run(connection, Changes[version - 1], cancellationToken);
            await Run(connection, $"insert into escala_schema (version) values ({version})", cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task Run(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
