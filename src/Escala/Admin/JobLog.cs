using Npgsql;

namespace Escala.Admin;

/// <summary>Something the service does again and again while it runs, and how often.</summary>
public sealed record Job(string Name, TimeSpan Every)
{
    /// <summary>Drops the lines of the submission log that are older than it is kept.</summary>
    public static readonly Job TrimLog = new("trim-log", TimeSpan.FromHours(1));

    /// <summary>Brings the archive in step with the documents container.</summary>
    public static readonly Job KeepArchive = new("keep-archive", TimeSpan.FromMinutes(10));

    public static readonly Job[] All = [KeepArchive, TrimLog];
}

/// <summary>How a job's runs have gone. Failure is what its last run ended with, and empty when that went well.</summary>
public sealed record JobStanding(string Name, int EveryMinutes, DateTimeOffset? StartedAt, DateTimeOffset? FinishedAt, DateTimeOffset? SucceededAt, string Failure);

/// <summary>Keeps when each job last ran and how it went, one row for each job.</summary>
public sealed class JobLog(NpgsqlDataSource database, ILogger<JobLog> logger)
{
    private const int LongestFailure = 300;

    /// <summary>Runs a job once and notes how it went. What the job throws is thrown on; a note that can't be made never stops a job.</summary>
    public async Task RunAsync(Job job, Func<CancellationToken, Task> run, CancellationToken cancellationToken)
    {
        await Note(job, "started_at = now()", "", cancellationToken);
        try
        {
            await run(cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            var failure = $"{error.GetType().Name}: {error.Message}";
            await Note(job, "finished_at = now(), failure = $2", failure.Length > LongestFailure ? failure[..LongestFailure] : failure, cancellationToken);
            throw;
        }
        await Note(job, "finished_at = now(), succeeded_at = now(), failure = $2", "", cancellationToken);
    }

    /// <summary>Every job there is, whether or not it has run.</summary>
    public async Task<JobStanding[]> StandingsAsync(CancellationToken cancellationToken)
    {
        var kept = new Dictionary<string, JobStanding>();
        await using var command = database.CreateCommand("select name, started_at, finished_at, succeeded_at, failure from job_runs");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            DateTimeOffset? At(int column) => reader.IsDBNull(column) ? null : reader.GetFieldValue<DateTimeOffset>(column);
            kept[reader.GetString(0)] = new(reader.GetString(0), 0, At(1), At(2), At(3), reader.GetString(4));
        }
        return [.. Job.All.Select(job => (kept.GetValueOrDefault(job.Name) ?? new(job.Name, 0, null, null, null, "")) with { EveryMinutes = (int)job.Every.TotalMinutes })];
    }

    private async Task Note(Job job, string set, string failure, CancellationToken cancellationToken)
    {
        try
        {
            await using var command = database.CreateCommand("insert into job_runs (name) values ($1) on conflict (name) do nothing");
            command.Parameters.AddWithValue(job.Name);
            await command.ExecuteNonQueryAsync(cancellationToken);
            await using var update = database.CreateCommand($"update job_runs set {set} where name = $1 and $2::text is not null");
            update.Parameters.AddWithValue(job.Name);
            update.Parameters.AddWithValue(failure);
            await update.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(error, "How the job {Job} went wasn't noted.", job.Name);
        }
    }
}
