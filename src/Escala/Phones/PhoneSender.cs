using Escala.Messages;
using Npgsql;

namespace Escala.Phones;

/// <summary>Hands the phones' companies what is due, as soon as it is. Every copy of the service runs one, and each telling is one copy's at a time.</summary>
public sealed class PhoneSender(
    NpgsqlDataSource database, PhoneStore phones, Announcements announcements, MessageStore messages, IEnumerable<ICarrier> carriers, ILogger<PhoneSender> logger) : BackgroundService
{
    private const int Batch = 50;
    private const int AtOnce = 8;

    /// <summary>The longest it goes without looking, whatever it has heard.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(30);

    private readonly Dictionary<string, ICarrier> carriers = carriers.ToDictionary(each => each.System);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await database.OpenConnectionAsync(stoppingToken);
                await using (var listen = new NpgsqlCommand($"listen {PhoneStore.Channel}", connection))
                {
                    await listen.ExecuteNonQueryAsync(stoppingToken);
                }
                while (!stoppingToken.IsCancellationRequested)
                {
                    await announcements.LookAsync(DateTimeOffset.UtcNow, stoppingToken);
                    while (await SendDueAsync(stoppingToken) == Batch)
                    {
                    }
                    var wait = await phones.NextAsync(stoppingToken) is { } next && next < Longest ? next : Longest;
                    // A little over, so that what is due then is due when it looks.
                    await connection.WaitAsync(wait + TimeSpan.FromMilliseconds(20), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogWarning(error, "Telling phones stopped, and will start again.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ContinueWith(_ => { }, CancellationToken.None);
            }
        }
    }

    /// <summary>Hands over one batch of what is due, and says how many there were.</summary>
    public async Task<int> SendDueAsync(CancellationToken cancellationToken)
    {
        var due = await phones.TakeAsync(Batch, cancellationToken);
        await Parallel.ForEachAsync(due, new ParallelOptions { MaxDegreeOfParallelism = AtOnce, CancellationToken = cancellationToken }, async (telling, stop) => await Send(telling, stop));
        return due.Length;
    }

    private async Task Send(Telling telling, CancellationToken cancellationToken)
    {
        if (!carriers.TryGetValue(telling.System, out var carrier))
        {
            await phones.DoneAsync(telling, cancellationToken);
            return;
        }
        Handed handed;
        string why;
        try
        {
            var count = telling.Message is null ? 0 : await messages.UnreadAsync(telling.Account, cancellationToken);
            (handed, why) = await carrier.HandAsync(telling, count, cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(error, "A phone on {System} couldn't be told, and will be tried again.", telling.System);
            await phones.LaterAsync(telling, cancellationToken);
            return;
        }
        switch (handed)
        {
            case Handed.Taken:
                await phones.DoneAsync(telling, cancellationToken);
                break;
            case Handed.Gone:
                await phones.GoneAsync(telling, cancellationToken);
                break;
            case Handed.Later:
                logger.LogWarning("A phone on {System} is to be tried again: {Why}.", telling.System, why);
                await phones.LaterAsync(telling, cancellationToken);
                break;
            default:
                logger.LogError("A telling for a phone on {System} was refused: {Why}.", telling.System, why);
                await phones.DoneAsync(telling, cancellationToken);
                break;
        }
    }
}
