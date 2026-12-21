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
        // The survey and the suggestion box. An answer or a note carries the
        // day it came and nothing about who sent it; the log carries when and
        // from which source, and nothing that was written.
        """
        create table survey_responses (
            id uuid primary key default gen_random_uuid(),
            received_on date not null default current_date,
            wants text not null,
            uses text[] not null,
            uses_other text not null,
            matters_most text not null,
            in_the_way text not null,
            anything_else text not null
        );
        create table suggestion_notes (
            id uuid primary key default gen_random_uuid(),
            received_on date not null default current_date,
            note text not null
        );
        create table survey_accounts (
            account_id uuid primary key,
            marked_at timestamptz not null default now()
        );
        create table submission_log (
            id bigserial primary key,
            at timestamptz not null default now(),
            kind text not null,
            source text not null,
            outcome text not null
        );
        create index submission_log_source_at on submission_log (source, at);
        create table blocked_sources (
            source text primary key,
            blocked_at timestamptz not null default now()
        );
        create table sealed_keys (
            name text primary key,
            value text not null
        );
        """,
        // Surveys as data: each is a row holding what it asks, and its answers
        // are kept against it, one entry for each question. survey_responses
        // and survey_accounts, the first survey's own tables, are left as they
        // were; what they hold is moved across by data/first-survey.sql.
        """
        create table surveys (
            slug text primary key,
            definition jsonb not null,
            state text not null default 'draft' check (state in ('draft', 'open', 'closed')),
            created_at timestamptz not null default now(),
            opened_at timestamptz,
            closed_at timestamptz
        );
        create table survey_answers (
            id uuid primary key default gen_random_uuid(),
            survey text not null references surveys (slug),
            received_on date not null default current_date,
            answers jsonb not null
        );
        create index survey_answers_survey on survey_answers (survey, received_on);
        create table survey_takers (
            survey text not null references surveys (slug),
            account_id uuid not null,
            marked_at timestamptz not null default now(),
            primary key (survey, account_id)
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
