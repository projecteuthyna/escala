using Npgsql;
using NpgsqlTypes;

namespace Escala.Surveys;

/// <summary>One person's answers. Nothing in it says who they are.</summary>
public sealed record Answers(string Wants, string[] Uses, string UsesOther, string MattersMost, string InTheWay, string AnythingElse);

public sealed record KeptAnswers(Guid Id, DateOnly ReceivedOn, string Wants, string[] Uses, string UsesOther, string MattersMost, string InTheWay, string AnythingElse);
public sealed record KeptNote(Guid Id, DateOnly ReceivedOn, string Note);
public sealed record Tally(string Key, long Count);

/// <summary>What one source has sent, as the log has it.</summary>
public sealed record SourceActivity(string Source, DateTimeOffset FirstAt, DateTimeOffset LastAt, long Surveys, long Notes, long Refused, bool Blocked);

public sealed record SurveyResults(
    long Responses, long Accounts, Tally[] Uses, Tally[] MattersMost, KeptAnswers[] Answers, KeptNote[] Notes, SourceActivity[] Sources);

public enum Admission { Admitted, TooMany, Blocked }

/// <summary>
/// The survey's answers and the suggestion box's notes, and beside them a log
/// of what was sent from where. The two are kept apart: an answer or a note
/// carries only the day it came, and a line of the log carries a time and a
/// source's name but nothing that was written. The log is what lets the app
/// refuse a source that sends too much, and lets someone looking at the
/// results see that it happened.
/// </summary>
public sealed class SurveyStore(NpgsqlDataSource database)
{
    public const string Survey = "survey";
    public const string Note = "note";

    /// <summary>How many of each kind one source may send in a day. Neighbors can share an address, so these are generous.</summary>
    public static int DailyLimit(string kind) => kind == Survey ? 10 : 30;

    /// <summary>Past this many refusals in a day, a source is still refused but no longer logged.</summary>
    private const int LoggedRefusals = 100;

    /// <summary>The log is kept this long.</summary>
    private static readonly TimeSpan LogKept = TimeSpan.FromDays(90);

    /// <summary>Whether this source may send one more of this kind now. A refusal is logged.</summary>
    public async Task<Admission> AdmitAsync(string kind, string source, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            """
            select exists (select 1 from blocked_sources where source = $1),
                   (select count(*) from submission_log where source = $1 and kind = $2 and outcome = 'accepted' and at > now() - interval '1 day'),
                   (select count(*) from submission_log where source = $1 and outcome <> 'accepted' and at > now() - interval '1 day')
            """, connection);
        read.Parameters.AddWithValue(source);
        read.Parameters.AddWithValue(kind);
        bool blocked;
        long accepted, refused;
        await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
        {
            await reader.ReadAsync(cancellationToken);
            (blocked, accepted, refused) = (reader.GetBoolean(0), reader.GetInt64(1), reader.GetInt64(2));
        }
        var admission = blocked ? Admission.Blocked : accepted >= DailyLimit(kind) ? Admission.TooMany : Admission.Admitted;
        if (admission != Admission.Admitted && refused < LoggedRefusals)
        {
            await Log(connection, null, kind, source, admission == Admission.Blocked ? "blocked" : "too-many", cancellationToken);
        }
        return admission;
    }

    public async Task SaveAnswersAsync(Answers answers, string source, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var insert = new NpgsqlCommand(
            "insert into survey_responses (wants, uses, uses_other, matters_most, in_the_way, anything_else) values ($1, $2, $3, $4, $5, $6)",
            connection, transaction))
        {
            insert.Parameters.AddWithValue(answers.Wants);
            insert.Parameters.AddWithValue(NpgsqlDbType.Array | NpgsqlDbType.Text, answers.Uses);
            insert.Parameters.AddWithValue(answers.UsesOther);
            insert.Parameters.AddWithValue(answers.MattersMost);
            insert.Parameters.AddWithValue(answers.InTheWay);
            insert.Parameters.AddWithValue(answers.AnythingElse);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }
        await Log(connection, transaction, Survey, source, "accepted", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SaveNoteAsync(string note, string source, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var insert = new NpgsqlCommand("insert into suggestion_notes (note) values ($1)", connection, transaction))
        {
            insert.Parameters.AddWithValue(note);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }
        await Log(connection, transaction, Note, source, "accepted", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task Log(NpgsqlConnection connection, NpgsqlTransaction? transaction, string kind, string source, string outcome, CancellationToken cancellationToken)
    {
        await using var insert = new NpgsqlCommand("insert into submission_log (kind, source, outcome) values ($1, $2, $3)", connection, transaction);
        insert.Parameters.AddWithValue(kind);
        insert.Parameters.AddWithValue(source);
        insert.Parameters.AddWithValue(outcome);
        await insert.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Notes that this account's owner has taken the survey: the fact, and nothing of what they answered.</summary>
    public Task MarkAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        Run("insert into survey_accounts (account_id) values ($1) on conflict do nothing", cancellationToken, accountId);

    public async Task<bool> IsMarkedAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("select exists (select 1 from survey_accounts where account_id = $1)");
        command.Parameters.AddWithValue(accountId);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    public Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        Run("delete from survey_accounts where account_id = $1", cancellationToken, accountId);

    public Task BlockAsync(string source, CancellationToken cancellationToken) =>
        Run("insert into blocked_sources (source) values ($1) on conflict do nothing", cancellationToken, source);

    public Task UnblockAsync(string source, CancellationToken cancellationToken) =>
        Run("delete from blocked_sources where source = $1", cancellationToken, source);

    public Task RemoveAnswersAsync(Guid id, CancellationToken cancellationToken) =>
        Run("delete from survey_responses where id = $1", cancellationToken, id);

    public Task RemoveNoteAsync(Guid id, CancellationToken cancellationToken) =>
        Run("delete from suggestion_notes where id = $1", cancellationToken, id);

    /// <summary>Drops the lines of the log that are older than it is kept.</summary>
    public Task TrimLogAsync(CancellationToken cancellationToken) =>
        Run("delete from submission_log where at < now() - $1", cancellationToken, LogKept);

    private async Task Run(string sql, CancellationToken cancellationToken, object parameter)
    {
        await using var command = database.CreateCommand(sql);
        command.Parameters.AddWithValue(parameter);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<SurveyResults> ReadAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        var answers = await List(connection,
            "select id, received_on, wants, uses, uses_other, matters_most, in_the_way, anything_else from survey_responses order by received_on desc, id",
            r => new KeptAnswers(r.GetGuid(0), r.GetFieldValue<DateOnly>(1), r.GetString(2), r.GetFieldValue<string[]>(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetString(7)),
            cancellationToken);
        var notes = await List(connection,
            "select id, received_on, note from suggestion_notes order by received_on desc, id",
            r => new KeptNote(r.GetGuid(0), r.GetFieldValue<DateOnly>(1), r.GetString(2)), cancellationToken);
        var sources = await List(connection,
            """
            select l.source, min(l.at), max(l.at),
                   count(*) filter (where l.kind = 'survey' and l.outcome = 'accepted'),
                   count(*) filter (where l.kind = 'note' and l.outcome = 'accepted'),
                   count(*) filter (where l.outcome <> 'accepted'),
                   exists (select 1 from blocked_sources b where b.source = l.source)
            from submission_log l group by l.source
            union all
            select b.source, b.blocked_at, b.blocked_at, 0, 0, 0, true from blocked_sources b
            where not exists (select 1 from submission_log l where l.source = b.source)
            order by 3 desc limit 200
            """,
            r => new SourceActivity(r.GetString(0), r.GetFieldValue<DateTimeOffset>(1), r.GetFieldValue<DateTimeOffset>(2), r.GetInt64(3), r.GetInt64(4), r.GetInt64(5), r.GetBoolean(6)),
            cancellationToken);
        await using var count = new NpgsqlCommand("select count(*) from survey_accounts", connection);
        var accounts = (long)(await count.ExecuteScalarAsync(cancellationToken))!;

        static Tally[] Count(IEnumerable<string> keys) =>
            [.. keys.GroupBy(k => k).Select(g => new Tally(g.Key, g.LongCount())).OrderByDescending(t => t.Count).ThenBy(t => t.Key, StringComparer.Ordinal)];
        return new SurveyResults(
            answers.Length, accounts,
            Count(answers.SelectMany(a => a.UsesOther.Length > 0 ? a.Uses.Append(Questions.Other) : a.Uses)),
            Count(answers.Select(a => a.MattersMost).Where(m => m.Length > 0)),
            answers, notes, sources);
    }

    private static async Task<T[]> List<T>(NpgsqlConnection connection, string sql, Func<NpgsqlDataReader, T> row, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<T>();
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(row(reader));
        }
        return [.. rows];
    }
}
