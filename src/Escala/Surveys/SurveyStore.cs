using System.Text.Json.Nodes;
using Npgsql;
using NpgsqlTypes;

namespace Escala.Surveys;

/// <summary>A survey as it is kept: what it asks, and whether it is a draft, open or closed.</summary>
public sealed record Survey(string Slug, string State, SurveyDefinition Definition, DateTimeOffset? ClosedAt, bool Home = false);

/// <summary>One person's answers as kept, one entry for each question. Nothing in it says who they are.</summary>
public sealed record KeptAnswers(Guid Id, DateOnly ReceivedOn, JsonObject Answers);
public sealed record KeptNote(Guid Id, DateOnly ReceivedOn, string Note, string Page);
public sealed record Tally(string Key, long Count);

/// <summary>How often each thing was picked in answer to one question.</summary>
public sealed record QuestionTally(string Question, Tally[] Counts);

/// <summary>What one source has sent, as the log has it.</summary>
public sealed record SourceActivity(string Source, DateTimeOffset FirstAt, DateTimeOffset LastAt, long Surveys, long Notes, long Refused, bool Blocked);

/// <summary>One survey's results: the counts, and every set of answers.</summary>
public sealed record SurveyResults(
    string Slug, string State, SurveyDefinition Definition, long Responses, long Accounts, QuestionTally[] Tallies, KeptAnswers[] Answers);

/// <summary>A survey in the list of them, with how many have answered.</summary>
public sealed record SurveyCount(string Slug, string Title, string State, long Responses);

/// <summary>Everything that isn't one survey's own: the surveys there are, the suggestion box, and where it all came from.</summary>
public sealed record Overview(SurveyCount[] Surveys, KeptNote[] Notes, SourceActivity[] Sources);

public enum Admission { Admitted, TooMany, Blocked }

/// <summary>
/// The surveys, their answers and the suggestion box's notes, and beside them a log
/// of what was sent from where. The two are kept apart: an answer or a note
/// carries only the day it came, and a line of the log carries a time and a
/// source's name but nothing that was written. The log is what lets the app
/// refuse a source that sends too much, and lets someone looking at the
/// results see that it happened.
/// </summary>
public sealed class SurveyStore(NpgsqlDataSource database)
{
    public const string SurveyKind = "survey";
    public const string Note = "note";
    public const string QuestionKind = "question";

    public const string Draft = "draft";
    public const string Open = "open";
    public const string Closed = "closed";

    /// <summary>How many of each kind one source may send in a day. Neighbors can share an address, so these are generous.</summary>
    public static int DailyLimit(string kind) => kind switch { SurveyKind => 10, QuestionKind => 60, _ => 30 };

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

    /// <summary>Keeps a new survey, or what an existing one asks. Its state is left as it was.</summary>
    public async Task KeepSurveyAsync(string slug, SurveyDefinition definition, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            "insert into surveys (slug, definition) values ($1, $2) on conflict (slug) do update set definition = excluded.definition");
        command.Parameters.AddWithValue(slug);
        command.Parameters.AddWithValue(NpgsqlDbType.Jsonb, SurveyRules.Write(definition));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Opens a new question on the home page and closes the ones that were open there.
    /// False where the name is taken, and then nothing changes.
    /// </summary>
    public async Task<bool> AskOnHomeAsync(string slug, SurveyDefinition definition, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var make = new NpgsqlCommand(
            "insert into surveys (slug, definition, state, opened_at, home) values ($1, $2, 'open', now(), true) on conflict (slug) do nothing", connection))
        {
            make.Parameters.AddWithValue(slug);
            make.Parameters.AddWithValue(NpgsqlDbType.Jsonb, SurveyRules.Write(definition));
            if (await make.ExecuteNonQueryAsync(cancellationToken) == 0)
            {
                return false;
            }
        }
        await using (var close = new NpgsqlCommand("update surveys set state = 'closed', closed_at = now() where home and state = 'open' and slug <> $1", connection))
        {
            close.Parameters.AddWithValue(slug);
            await close.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>Opens a survey, closes it, or takes it back to a draft.</summary>
    public async Task SetStateAsync(string slug, string state, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            """
            update surveys set state = $2,
                   opened_at = case when $2 = 'open' then coalesce(opened_at, now()) else opened_at end,
                   closed_at = case when $2 = 'closed' then now() else null end
            where slug = $1
            """);
        command.Parameters.AddWithValue(slug);
        command.Parameters.AddWithValue(state);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private const string SurveyColumns = "slug, state, definition::text, closed_at, home";

    private static Survey? AsSurvey(NpgsqlDataReader row) =>
        SurveyRules.Read(row.GetString(2)) is { } definition
            ? new Survey(row.GetString(0), row.GetString(1), definition, row.IsDBNull(3) ? null : row.GetFieldValue<DateTimeOffset>(3), row.GetBoolean(4))
            : null;

    public async Task<Survey?> FindSurveyAsync(string slug, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand($"select {SurveyColumns} from surveys where slug = $1");
        command.Parameters.AddWithValue(slug);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? AsSurvey(reader) : null;
    }

    /// <summary>The question on the home page, or null when there is none: the last one opened.</summary>
    public async Task<Survey?> FindHomeQuestionAsync(CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand($"select {SurveyColumns} from surveys where home and state = 'open' order by opened_at desc nulls last limit 1");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? AsSurvey(reader) : null;
    }

    /// <summary>How many gave each answer to a question that is a survey of its own, by the key of what they picked.</summary>
    public async Task<Dictionary<string, long>> CountAnswersAsync(string survey, string question, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("select answers ->> $2, count(*) from survey_answers where survey = $1 and answers ->> $2 <> '' group by 1");
        command.Parameters.AddWithValue(survey);
        command.Parameters.AddWithValue(question);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var counts = new Dictionary<string, long>();
        while (await reader.ReadAsync(cancellationToken))
        {
            counts[reader.GetString(0)] = reader.GetInt64(1);
        }
        return counts;
    }

    /// <summary>Every survey: the open ones first, then the closed with the latest first, then the drafts.</summary>
    public async Task<Survey[]> ListSurveysAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        var surveys = await List(connection,
            $"""
            select {SurveyColumns} from surveys
            order by case state when 'open' then 0 when 'closed' then 1 else 2 end, closed_at desc nulls last, opened_at desc nulls last, created_at desc
            """,
            AsSurvey, cancellationToken);
        return [.. surveys.OfType<Survey>()];
    }

    public async Task SaveAnswersAsync(string survey, JsonObject answers, string source, CancellationToken cancellationToken, string kind = SurveyKind)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var insert = new NpgsqlCommand("insert into survey_answers (survey, answers) values ($1, $2)", connection, transaction))
        {
            insert.Parameters.AddWithValue(survey);
            insert.Parameters.AddWithValue(NpgsqlDbType.Jsonb, answers.ToJsonString());
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }
        await Log(connection, transaction, kind, source, "accepted", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SaveNoteAsync(string note, string page, string source, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var insert = new NpgsqlCommand("insert into suggestion_notes (note, page) values ($1, $2)", connection, transaction))
        {
            insert.Parameters.AddWithValue(note);
            insert.Parameters.AddWithValue(page);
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

    /// <summary>Notes that this account's owner has taken a survey: the fact, and nothing of when or what they answered.</summary>
    public Task MarkAccountAsync(string survey, Guid accountId, CancellationToken cancellationToken) =>
        Run("insert into survey_takers (survey, account_id) values ($1, $2) on conflict do nothing", cancellationToken, survey, accountId);

    public async Task<bool> IsMarkedAsync(string survey, Guid accountId, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("select exists (select 1 from survey_takers where survey = $1 and account_id = $2)");
        command.Parameters.AddWithValue(survey);
        command.Parameters.AddWithValue(accountId);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>Forgets an account that has been deleted, in the list the first survey kept for itself too.</summary>
    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await Run("delete from survey_takers where account_id = $1", cancellationToken, accountId);
        await Run("delete from survey_accounts where account_id = $1", cancellationToken, accountId);
    }

    public Task BlockAsync(string source, CancellationToken cancellationToken) =>
        Run("insert into blocked_sources (source) values ($1) on conflict do nothing", cancellationToken, source);

    public Task UnblockAsync(string source, CancellationToken cancellationToken) =>
        Run("delete from blocked_sources where source = $1", cancellationToken, source);

    public Task RemoveAnswersAsync(Guid id, CancellationToken cancellationToken) =>
        Run("delete from survey_answers where id = $1", cancellationToken, id);

    public Task RemoveNoteAsync(Guid id, CancellationToken cancellationToken) =>
        Run("delete from suggestion_notes where id = $1", cancellationToken, id);

    /// <summary>Drops the lines of the log that are older than it is kept.</summary>
    public Task TrimLogAsync(CancellationToken cancellationToken) =>
        Run("delete from submission_log where at < now() - $1", cancellationToken, LogKept);

    private async Task Run(string sql, CancellationToken cancellationToken, params object[] parameters)
    {
        await using var command = database.CreateCommand(sql);
        foreach (var parameter in parameters)
        {
            command.Parameters.AddWithValue(parameter);
        }
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>One survey's results, or null where there is no such survey.</summary>
    public async Task<SurveyResults?> ReadSurveyAsync(string slug, CancellationToken cancellationToken)
    {
        if (await FindSurveyAsync(slug, cancellationToken) is not { } survey)
        {
            return null;
        }
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var read = new NpgsqlCommand("select id, received_on, answers::text from survey_answers where survey = $1 order by received_on desc, id", connection);
        read.Parameters.AddWithValue(slug);
        var answers = new List<KeptAnswers>();
        await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                answers.Add(new KeptAnswers(reader.GetGuid(0), reader.GetFieldValue<DateOnly>(1), JsonNode.Parse(reader.GetString(2))!.AsObject()));
            }
        }
        await using var count = new NpgsqlCommand("select count(*) from survey_takers where survey = $1", connection);
        count.Parameters.AddWithValue(slug);
        var accounts = (long)(await count.ExecuteScalarAsync(cancellationToken))!;

        var tallies = survey.Definition.Questions.Where(q => q.Kind != SurveyRules.Written).Select(question => new QuestionTally(question.Id,
            [.. answers.SelectMany(a => SurveyRules.Counted(question, a.Answers)).GroupBy(k => k).Select(g => new Tally(g.Key, g.LongCount()))
                .OrderByDescending(t => t.Count).ThenBy(t => t.Key, StringComparer.Ordinal)]));
        return new SurveyResults(survey.Slug, survey.State, survey.Definition, answers.Count, accounts, [.. tallies], [.. answers]);
    }

    public async Task<Overview> ReadOverviewAsync(CancellationToken cancellationToken)
    {
        var surveys = await ListSurveysAsync(cancellationToken);
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        var counts = (await List(connection, "select survey, count(*) from survey_answers group by survey", r => (r.GetString(0), r.GetInt64(1)), cancellationToken))
            .ToDictionary(c => c.Item1, c => c.Item2);
        var notes = await List(connection,
            "select id, received_on, note, page from suggestion_notes order by received_on desc, id",
            r => new KeptNote(r.GetGuid(0), r.GetFieldValue<DateOnly>(1), r.GetString(2), r.GetString(3)), cancellationToken);
        var sources = await List(connection,
            """
            select l.source, min(l.at), max(l.at),
                   count(*) filter (where l.kind in ('survey', 'question') and l.outcome = 'accepted'),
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
        return new Overview(
            [.. surveys.Select(s => new SurveyCount(s.Slug, s.Definition.Title, s.State, counts.GetValueOrDefault(s.Slug)))], notes, sources);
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
