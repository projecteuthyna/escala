using Escala.Admin;

namespace Escala.Surveys;

/// <summary>Drops the lines of the log that are older than it is kept, every hour the service runs.</summary>
public sealed class LogKeeper(SurveyStore store, JobLog jobs, ILogger<LogKeeper> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var hourly = new PeriodicTimer(Job.TrimLog.Every);
        try
        {
            do
            {
                try
                {
                    await jobs.RunAsync(Job.TrimLog, store.TrimLogAsync, stoppingToken);
                }
                catch (Exception error) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning(error, "The log's old lines weren't dropped, and will be tried again in an hour.");
                }
            }
            while (await hourly.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
