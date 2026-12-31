using System.Globalization;
using Escala.Accounts;
using Escala.Governance;
using Npgsql;
using NpgsqlTypes;

namespace Escala.Phones;

/// <summary>What phones can be told of beside messages.</summary>
public static class AnnouncementKinds
{
    /// <summary>Someone was asked into a room. About is the room, and it is told to them alone.</summary>
    public const string Invitation = "invitation";

    /// <summary>A story came out in News. About is its slug.</summary>
    public const string Story = "story";

    /// <summary>A date in Governance is tomorrow. About is its day.</summary>
    public const string Date = "date";

    /// <summary>A meeting's minutes are in. About is its day.</summary>
    public const string Minutes = "minutes";
}

/// <summary>What the app shows of an announcement, and the page it opens.</summary>
public sealed record Announced(string Kind, string Title, string Text, string Path);

/// <summary>Which of the things there are to be told of someone wants to be.</summary>
public sealed record Wants(bool Messages, bool News, bool Governance);

/// <summary>
/// Finds what is newly out in News and Governance, and queues it for the
/// phones of the members who want to be told. Each thing is told once: the
/// first copy of the service to write it down is the one that queues it.
/// </summary>
public sealed class Announcements(NpgsqlDataSource database)
{
    /// <summary>The hours in Seattle when a phone may sound for something that can wait until morning.</summary>
    private const int Morning = 9, Night = 20;

    /// <summary>How long after a story comes out it is told of, so one taken straight back down is not.</summary>
    private static readonly TimeSpan Settled = TimeSpan.FromMinutes(5);

    /// <summary>Not static, so that a service on a machine without the time zones doesn't start, rather than starting and telling no one.</summary>
    private readonly TimeZoneInfo seattle = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");

    public async Task LookAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var there = TimeZoneInfo.ConvertTime(now, seattle);
        if (there.Hour is < Morning or >= Night)
        {
            return;
        }
        var today = DateOnly.FromDateTime(there.DateTime);
        // What came out longer ago than this, before phones could be told say, is left alone.
        await TellAsync(AnnouncementKinds.Story, "notify_news",
            "select slug from stories where live and published_at between $2 - interval '1 day' and $2 - $3", cancellationToken, now.UtcDateTime, Settled);
        await TellAsync(AnnouncementKinds.Date, "notify_governance", "select held_on::text from meetings where held_on = $2", cancellationToken, today.AddDays(1));
        await TellAsync(AnnouncementKinds.Minutes, "notify_governance",
            "select held_on::text from meetings where decided is not null and changed_at between $2 - interval '2 days' and $2 - $3 and held_on > $2::date - 60",
            cancellationToken, now.UtcDateTime, Settled);
    }

    private async Task TellAsync(string kind, string setting, string which, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = database.CreateCommand(
            $"""
            with told as (
                insert into announcements (kind, about) select $1, about from ({which}) found (about)
                on conflict do nothing returning id)
            insert into tellings (phone, announcement, due_at)
            select p.id, told.id, now() from told, phones p left join account_settings s on s.account_id = p.account_id
            where coalesce(s.{setting}, true) and {AccountStore.Holds("p.account_id", Capabilities.Member)}
            """);
        command.Parameters.AddWithValue(kind);
        foreach (var value in values)
        {
            command.Parameters.Add(value is DateTime at ? new NpgsqlParameter { Value = at, NpgsqlDbType = NpgsqlDbType.TimestampTz } : new NpgsqlParameter { Value = value });
        }
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Queues an invitation for the phones of whoever was asked in. It goes out once the transaction commits.</summary>
    internal static async Task InvitedAsync(NpgsqlConnection connection, Guid room, Guid person, CancellationToken cancellationToken)
    {
        // Asked in again after declining, they are told again.
        await AnsweredAsync(connection, room, person, cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            with made as (insert into announcements (kind, about, account_id) values ('invitation', $1::text, $2) returning id)
            insert into tellings (phone, announcement, due_at)
            select p.id, made.id, now() + interval '2 seconds' from made, phones p join account_settings s on s.account_id = p.account_id and s.notify_messages
            where p.account_id = $2
            """, connection);
        command.Parameters.AddWithValue(room.ToString());
        command.Parameters.AddWithValue(person);
        await command.ExecuteNonQueryAsync(cancellationToken);
        await using var wake = new NpgsqlCommand($"select pg_notify('{PhoneStore.Channel}', '')", connection);
        await wake.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>An invitation that was answered is not told of any more.</summary>
    internal static async Task AnsweredAsync(NpgsqlConnection connection, Guid room, Guid person, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("delete from announcements where kind = 'invitation' and about = $1::text and account_id = $2", connection);
        command.Parameters.AddWithValue(room.ToString());
        command.Parameters.AddWithValue(person);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>What one says, for a member's phone, or null where it is not for them or is no longer so.</summary>
    public async Task<Announced?> FindAsync(Guid id, Guid account, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            $"""
            select n.kind, n.about, c.name, a.name, s.headline, m.kind, m.starts
            from announcements n
            left join invitations i on n.kind = 'invitation' and i.conversation::text = n.about and i.account_id = n.account_id
                and {AccountStore.InMessages("i.account_id")}
            left join conversations c on c.id = i.conversation
            left join accounts a on a.account_id = i.invited_by
            left join stories s on n.kind = 'story' and s.slug = n.about and s.live
            left join meetings m on n.kind in ('date', 'minutes') and m.held_on::text = n.about
            where n.id = $1 and (n.account_id is null or n.account_id = $2)
            """);
        command.Parameters.AddWithValue(id);
        command.Parameters.AddWithValue(account);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }
        var (kind, about) = (reader.GetString(0), reader.GetString(1));
        string? Said(int at) => reader.IsDBNull(at) ? null : reader.GetString(at);
        if (Said(2) is { } room && Said(3) is { } by)
        {
            return new(kind, room, $"{by} invited you.", $"/rooms/{about}");
        }
        if (Said(4) is { } headline)
        {
            return new(kind, "News", headline, $"/news/{about}");
        }
        if (Said(5) is not { } what)
        {
            return null;
        }
        var name = what switch { Kinds.Annual => "Annual meeting", Kinds.Nominations => "Nominations for the Board", _ => "Board meeting" };
        var hour = reader.IsDBNull(6) ? null : reader.GetFieldValue<TimeOnly>(6).ToString("h:mm tt", CultureInfo.InvariantCulture);
        var text = kind == AnnouncementKinds.Minutes ? $"The minutes from {DateOnly.ParseExact(about, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("MMMM d", CultureInfo.InvariantCulture)} are in."
            : what == Kinds.Nominations ? hour is null ? "They close tomorrow." : $"They close tomorrow at {hour}."
            : hour is null ? "It’s tomorrow." : $"Tomorrow at {hour}.";
        return new(kind, name, text, $"/governance/meetings/{about}");
    }

    public async Task<Wants> WantsAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("select notify_messages, notify_news, notify_governance from account_settings where account_id = $1");
        command.Parameters.AddWithValue(account);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? new(reader.GetBoolean(0), reader.GetBoolean(1), reader.GetBoolean(2)) : new(true, true, true);
    }

    /// <summary>Changes the ones that are given. What was waiting to be told and isn't wanted is dropped.</summary>
    public async Task WantAsync(Guid account, bool? messages, bool? news, bool? governance, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            """
            insert into account_settings (account_id, notify_messages, notify_news, notify_governance)
            values ($1, coalesce($2, true), coalesce($3, true), coalesce($4, true))
            on conflict (account_id) do update set
                notify_messages = coalesce($2, account_settings.notify_messages),
                notify_news = coalesce($3, account_settings.notify_news),
                notify_governance = coalesce($4, account_settings.notify_governance)
            """);
        command.Parameters.AddWithValue(account);
        foreach (var wanted in new[] { messages, news, governance })
        {
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Boolean, Value = (object?)wanted ?? DBNull.Value });
        }
        await command.ExecuteNonQueryAsync(cancellationToken);
        await using var drop = database.CreateCommand(
            """
            delete from tellings t using phones p, account_settings s
            where p.id = t.phone and s.account_id = p.account_id and p.account_id = $1
              and ((t.notice is not null and not s.notify_messages)
                or exists (select 1 from announcements n where n.id = t.announcement and not case
                    when n.kind = 'invitation' then s.notify_messages when n.kind = 'story' then s.notify_news else s.notify_governance end))
            """);
        drop.Parameters.AddWithValue(account);
        await drop.ExecuteNonQueryAsync(cancellationToken);
    }
}
