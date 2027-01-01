using Escala.Accounts;
using Npgsql;

namespace Escala.Phones;

/// <summary>The kinds of phone there are, each with its own way of being told.</summary>
public static class Systems
{
    public const string Apple = "ios";
    public const string Android = "android";
}

/// <summary>
/// Something a phone is to be told: a message, or an announcement of something
/// else. One with neither says to look again at a conversation's notifications.
/// </summary>
public sealed record Telling(long Id, Guid Phone, string System, string Token, bool Sandbox, Guid Account, Guid? Conversation, long? Message, int Tries, Guid? Announcement = null);

/// <summary>
/// The phones with the app on them, by whose they are, and what each is still
/// to be told.
///
/// A telling of a message hangs on the notice of it, so whatever ends the
/// notice, such as reading the message on another screen, ends the telling
/// too. A notice that a phone may be showing leaves a telling of its own when
/// it goes, so the phone knows to look again.
///
/// A telling is taken for a while, not for good: a copy of the service that
/// stops halfway leaves it to be taken again, and no two copies have it at once.
/// </summary>
public sealed class PhoneStore(NpgsqlDataSource database)
{
    /// <summary>The channel that says there is something to tell.</summary>
    public const string Channel = "escala_tellings";

    /// <summary>The most phones an account has. One more takes the place of the one longest unseen.</summary>
    public const int MostPhones = 10;

    /// <summary>How long a telling waits before it goes, so that a message read at once on an open page doesn't sound a phone.</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromSeconds(2);

    /// <summary>How long a telling is taken for. It is longer than a phone's company is given to answer.</summary>
    public static readonly TimeSpan Taken = TimeSpan.FromMinutes(1);

    private const int MostTries = 6;

    /// <summary>Keeps a phone as this account's. A phone is one person's at a time: whoever signed in on it last.</summary>
    public async Task KeepAsync(Guid account, string system, string token, bool sandbox, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        // Someone else's phone until now is a new one: nothing meant for them goes to it.
        await Run(connection, "delete from phones where token = $1 and account_id <> $2", cancellationToken, token, account);
        await Run(connection,
            """
            insert into phones (account_id, system, token, sandbox) values ($1, $2, $3, $4)
            on conflict (token) do update set system = excluded.system, sandbox = excluded.sandbox, seen_at = now()
            """, cancellationToken, account, system, token, sandbox);
        await Run(connection,
            "delete from phones where id in (select id from phones where account_id = $1 order by seen_at desc, id offset $2)", cancellationToken, account, MostPhones);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Forgets a phone of this account's, as when someone signs out on it.</summary>
    public async Task ForgetAsync(Guid account, string token, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await Run(connection, "delete from phones where account_id = $1 and token = $2", cancellationToken, account, token);
    }

    /// <summary>Queues a telling of a message for every phone of the people with a notice of it. It goes out once the transaction commits.</summary>
    internal static async Task QueueAsync(NpgsqlConnection connection, Guid conversation, long message, CancellationToken cancellationToken)
    {
        await Run(connection,
            """
            insert into tellings (phone, notice, conversation, due_at)
            select p.id, n.id, $1, now() + $3 from notices n
            join phones p on p.account_id = n.account_id
            join account_settings s on s.account_id = n.account_id and s.notify_messages
            where n.message = $2
            """, cancellationToken, conversation, message, Grace);
        await Wake(connection, cancellationToken);
    }

    /// <summary>
    /// Drops the notices `n`, of the messages `x`, that a condition picks out,
    /// and has the phones that may be showing them look again.
    /// </summary>
    internal static async Task DropNoticesAsync(NpgsqlConnection connection, string which, CancellationToken cancellationToken, params object[] values)
    {
        await Run(connection,
            $"""
            with gone as (
                delete from notices n using messages x where x.id = n.message and {which}
                returning n.account_id, x.conversation, n.told_at)
            insert into tellings (phone, conversation, due_at)
            select distinct p.id, g.conversation, now() + interval '1 second'
            from gone g join phones p on p.account_id = g.account_id where g.told_at is not null
            """, cancellationToken, values);
        await Wake(connection, cancellationToken);
    }

    private static Task Wake(NpgsqlConnection connection, CancellationToken cancellationToken) =>
        Run(connection, "select pg_notify($1, '')", cancellationToken, Channel);

    /// <summary>Whether someone wants to be told of messages on their phones. They are until they say otherwise.</summary>
    public async Task<bool> WantsMessagesAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var command = Command(connection, "select notify_messages from account_settings where account_id = $1", account);
        return await command.ExecuteScalarAsync(cancellationToken) is not false;
    }

    public async Task WantMessagesAsync(Guid account, bool wants, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await Run(connection,
            """
            insert into account_settings (account_id, notify_messages) values ($1, $2)
            on conflict (account_id) do update set notify_messages = excluded.notify_messages
            """, cancellationToken, account, wants);
        if (!wants)
        {
            await Run(connection, "delete from tellings t using phones p where p.id = t.phone and p.account_id = $1 and t.notice is not null", cancellationToken, account);
        }
    }

    /// <summary>
    /// Takes the tellings that are due, up to a number of them. What has
    /// waited a day, has been tried enough, or is for someone no longer in
    /// Messages is dropped. It passes over a notice someone else has hold of
    /// and never waits for one, so it can't hold up whoever is reading.
    /// </summary>
    public async Task<Telling[]> TakeAsync(int most, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await Run(connection,
            $"""
            delete from tellings where id in (
                select t.id from tellings t join phones p on p.id = t.phone where t.due_at <= now()
                  and (t.made_at < now() - interval '1 day' or t.tries >= {MostTries}
                       or ((t.notice is not null or exists (select 1 from announcements n where n.id = t.announcement and n.kind = 'invitation'))
                           and not {AccountStore.InMessages("p.account_id")}))
                for update of t skip locked)
            """, cancellationToken);
        var taken = new List<Telling>();
        await using (var command = Command(connection,
            """
            with free as materialized (
                select id from notices where id in (select notice from tellings where due_at <= now() order by due_at, id limit $1)
                for update skip locked),
            due as (
                select id from tellings where due_at <= now() and (notice is null or notice in (select id from free))
                order by due_at, id limit $1 for update skip locked),
            took as (
                update tellings t set tries = t.tries + 1, due_at = now() + $2 from due where t.id = due.id
                returning t.id, t.phone, t.notice, t.conversation, t.tries, t.announcement),
            told as (update notices n set told_at = now() from took where n.id = took.notice and n.told_at is null)
            select k.id, k.phone, p.system, p.token, p.sandbox, p.account_id, k.conversation, n.message, k.tries, k.announcement
            from took k join phones p on p.id = k.phone left join notices n on n.id = k.notice
            where k.notice is null or n.id is not null
            order by k.id
            """, most, Taken))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                taken.Add(new Telling(reader.GetInt64(0), reader.GetGuid(1), reader.GetString(2), reader.GetString(3), reader.GetBoolean(4),
                    reader.GetGuid(5), reader.IsDBNull(6) ? null : reader.GetGuid(6), reader.IsDBNull(7) ? null : reader.GetInt64(7), reader.GetInt32(8),
                    reader.IsDBNull(9) ? null : reader.GetGuid(9)));
            }
        }
        await transaction.CommitAsync(cancellationToken);
        return [.. taken];
    }

    /// <summary>A telling that is over with: the phone's company has it, or never will take it.</summary>
    public async Task DoneAsync(Telling telling, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await Run(connection, "delete from tellings where id = $1", cancellationToken, telling.Id);
    }

    /// <summary>Leaves a telling to be tried again, each time after a longer wait.</summary>
    public async Task LaterAsync(Telling telling, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await Run(connection, "update tellings set due_at = now() + $2 where id = $1", cancellationToken, telling.Id, TimeSpan.FromSeconds(5 * Math.Pow(4, telling.Tries - 1)));
    }

    /// <summary>Forgets a phone the app is no longer on, unless the app has been heard from there since the telling was taken.</summary>
    public async Task GoneAsync(Telling telling, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        // A telling that is taken is due again a while after it was, which says when that was by the database's own clock.
        await Run(connection,
            "delete from phones p using tellings t where p.id = $1 and p.token = $2 and t.id = $3 and p.seen_at < t.due_at - $4",
            cancellationToken, telling.Phone, telling.Token, telling.Id, Taken);
        await Run(connection, "delete from tellings where id = $1", cancellationToken, telling.Id);
    }

    /// <summary>How long until something is due, or null when nothing is waiting.</summary>
    public async Task<TimeSpan?> NextAsync(CancellationToken cancellationToken)
    {
        // The case is for an empty table: greatest passes over a null, and would say that something is due now.
        await using var command = database.CreateCommand("select case when min(due_at) is not null then greatest(min(due_at) - now(), interval '0') end from tellings");
        return await command.ExecuteScalarAsync(cancellationToken) is TimeSpan wait ? wait : null;
    }

    private static NpgsqlCommand Command(NpgsqlConnection connection, string sql, params object[] values)
    {
        var command = new NpgsqlCommand(sql, connection);
        foreach (var value in values)
        {
            command.Parameters.AddWithValue(value);
        }
        return command;
    }

    private static async Task Run(NpgsqlConnection connection, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = Command(connection, sql, values);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
