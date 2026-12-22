using System.Collections.Concurrent;
using System.Threading.Channels;
using Npgsql;

namespace Escala.Messages;

/// <summary>
/// The browsers that are waiting to hear of a change, by whose they are. What
/// they are told is small: which conversation changed, or that their list
/// did. They ask for the rest.
/// </summary>
public sealed class MessageHub
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Channel<string>, byte>> listening = new();

    /// <summary>Starts listening for one person. Disposing what comes back stops it.</summary>
    public Listening Listen(Guid account)
    {
        // A browser that stops reading loses the oldest of what it has not read; it asks for everything when it comes back.
        var channel = System.Threading.Channels.Channel.CreateBounded<string>(new BoundedChannelOptions(64) { FullMode = BoundedChannelFullMode.DropOldest });
        listening.GetOrAdd(account, _ => new()).TryAdd(channel, 0);
        return new Listening(channel.Reader, () =>
        {
            if (listening.TryGetValue(account, out var channels))
            {
                channels.TryRemove(channel, out _);
            }
        });
    }

    public void Tell(Guid account, string what)
    {
        if (listening.TryGetValue(account, out var channels))
        {
            foreach (var channel in channels.Keys)
            {
                channel.Writer.TryWrite(what);
            }
        }
    }

    public sealed class Listening(ChannelReader<string> reader, Action stop) : IDisposable
    {
        public ChannelReader<string> Reader => reader;
        public void Dispose() => stop();
    }
}

/// <summary>
/// Hears every change from the database, whichever copy of the service made
/// it, and tells the browsers here that are waiting on it.
/// </summary>
public sealed class MessageListener(NpgsqlDataSource database, MessageStore store, MessageHub hub, ILogger<MessageListener> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var heard = Channel.CreateUnbounded<string>();
                await using var connection = await database.OpenConnectionAsync(stoppingToken);
                connection.Notification += (_, said) => heard.Writer.TryWrite(said.Payload);
                await using (var listen = new NpgsqlCommand($"listen {MessageStore.Channel}", connection))
                {
                    await listen.ExecuteNonQueryAsync(stoppingToken);
                }
                while (!stoppingToken.IsCancellationRequested)
                {
                    // Waking now and then is how a connection that has gone quiet for good is noticed.
                    await connection.WaitAsync(TimeSpan.FromSeconds(30), stoppingToken);
                    while (heard.Reader.TryRead(out var payload))
                    {
                        await PassOn(payload, stoppingToken);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogWarning(error, "Listening for messages stopped, and will start again.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ContinueWith(_ => { }, CancellationToken.None);
            }
        }
    }

    private async Task PassOn(string payload, CancellationToken cancellationToken)
    {
        if (payload.Length < 3 || !Guid.TryParse(payload.AsSpan(2), out var about))
        {
            return;
        }
        if (payload[0] == 'p')
        {
            hub.Tell(about, "list");
            return;
        }
        foreach (var member in await store.MembersOfAsync(about, cancellationToken))
        {
            hub.Tell(member, about.ToString());
        }
    }
}
