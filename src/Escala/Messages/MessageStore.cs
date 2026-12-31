using System.Text.RegularExpressions;
using Escala.Accounts;
using Escala.Phones;
using Npgsql;

namespace Escala.Messages;

public sealed record Person(Guid Id, string Name);

/// <summary>A conversation in someone's list: what it is, the last thing said in it, and how much of it is new to them.</summary>
public sealed record Listed(
    Guid Id, string Kind, string Name, string Purpose, bool Open, long People, Person? With,
    string? LastText, string? LastBy, bool LastMine, DateTimeOffset LastAt, long Unread, bool Muted);

/// <summary>A room someone has been asked into and has not yet answered.</summary>
public sealed record Invited(Guid Id, string Name, string Purpose, long People, string InvitedBy);

public sealed record Listing(Person Me, Listed[] Conversations, Invited[] Invitations);
public sealed record Member(Guid Id, string Name, string Role);

/// <summary>One entry in a conversation: something said, or a notice that someone joined.</summary>
public sealed record Said(long Id, string Kind, Guid By, string ByName, bool Mine, string Text, DateTimeOffset At, string? InvitedBy);

/// <summary>A conversation as one of the people in it reads it. Away is a direct one whose other person isn't in Messages now: it can be read, and not written in.</summary>
public sealed record Conversation(
    Guid Id, string Kind, string Name, string Purpose, bool Open, string Role, Person? With,
    Member[] People, Said[] Messages, long ReadTo, bool More, bool Away, bool Muted);

/// <summary>A message someone has yet to read, and which conversation it is in.</summary>
public sealed record Waiting(long Id, Guid Conversation);

/// <summary>A message as a notification of it reads: who said what, and the room's name where it was in one.</summary>
public sealed record Noticed(long Id, Guid Conversation, string Kind, string Room, Guid By, string ByName, string Text, DateTimeOffset At);

public sealed record FoundRoom(Guid Id, string Name, string Purpose, long People);

/// <summary>A room the site keeps, as the home page shows it to anyone. In says whether whoever is asking is in it.</summary>
public sealed record StandingRoom(Guid Id, string Name, string Purpose, bool In);

/// <summary>Someone a search turned up. The unit is empty where they have not said.</summary>
public sealed record FoundPerson(Guid Id, string Name, string Unit);
public sealed record Found(FoundPerson[] People, FoundRoom[] Rooms);

/// <summary>What one person sees of another: their name and whatever else they chose to show, whether they have blocked them, and the rooms both are in.</summary>
public sealed record Card(Guid Id, string Name, string Unit, string Email, string Phone, string About, bool Blocked, FoundRoom[] Rooms);

/// <summary>
/// A room's own page. Role is empty for someone not in it, who is told how
/// many people are and not who. InvitedBy is who has asked them in, if anyone.
/// </summary>
public sealed record RoomPage(Guid Id, string Name, string Purpose, bool Open, long Count, string Role, string? InvitedBy, Member[] People, bool Standing);

public enum Outcome { Done, NotFound, Refused }

/// <summary>
/// Rooms, direct conversations and what is said in them.
///
/// A room is open, or by invitation. An open room can be found and joined by
/// anyone who may use messages, and someone who joins reads what was said
/// before. A room by invitation is known only to the people in it and the
/// people asked in, and someone who joins reads only what is said afterwards.
///
/// Blocking is one rule: what a blocked person writes is not shown to whoever
/// blocked them, anywhere, and nothing tells the blocked person so.
///
/// Messages is on or off for each member, and off until they turn it on.
/// Someone with it off is not found, not seen in a room and not written to.
/// Their place in their rooms and conversations is kept for when it is on
/// again, and what they wrote stays, with their name on it.
/// </summary>
public sealed partial class MessageStore(NpgsqlDataSource database)
{
    public const string Room = "room";
    public const string Direct = "direct";
    public const string Owner = "owner";

    public const int LongestText = 4000;
    public const int LongestName = 60;
    public const int LongestPurpose = 140;
    public const int MostInvited = 50;
    public const int PageOfMessages = 50;

    /// <summary>The channel a change is announced on, to every copy of the service.</summary>
    public const string Channel = "escala_messages";

    /// <summary>Whether `p.account_id` is in Messages.</summary>
    private static readonly string Here = AccountStore.InMessages("p.account_id");

    /// <summary>How many people there are to see in the conversation `c`.</summary>
    private static readonly string PeopleCount = $"(select count(*) from members n where n.conversation = c.id and {AccountStore.InMessages("n.account_id")})";

    /// <summary>A unit as it is kept and looked for: its number, without the word in front of it.</summary>
    public static string UnitAlone(string? written) => UnitWord().Replace((written ?? "").Trim(), "");

    [GeneratedRegex(@"^(unit\b|apt\b\.?|#)\s*(?=\S)", RegexOptions.IgnoreCase)]
    private static partial Regex UnitWord();

    /// <summary>What whoever blocked the author ($1) is not shown, for a message `x`.</summary>
    private const string NotBlocked = "not exists (select 1 from blocks b where b.blocker = $1 and b.blocked = x.author)";

    /// <summary>Someone's conversations, the one last spoken in first, and the rooms they are asked into.</summary>
    public async Task<Listing> ListAsync(Person me, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        // A direct conversation nobody has written in yet shows only to whoever started it.
        var conversations = await Rows(Command(new NpgsqlCommand(
            $"""
            select c.id, c.kind, c.name, c.purpose, c.open,
                   {PeopleCount},
                   o.account_id, op.name, l.body, lp.name, l.author, coalesce(l.at, c.created_at),
                   (select count(*) from messages x
                     where x.conversation = c.id and x.kind = 'said' and x.id > m.read_to and x.id > m.sees_from
                       and x.author <> $1 and {NotBlocked}),
                   m.muted
            from members m
            join conversations c on c.id = m.conversation
            left join members o on c.kind = 'direct' and o.conversation = c.id and o.account_id <> $1
            left join accounts op on op.account_id = o.account_id
            left join lateral (
                select x.body, x.author, x.at from messages x
                where x.conversation = c.id and x.kind = 'said' and x.id > m.sees_from and {NotBlocked}
                order by x.id desc limit 1) l on true
            left join accounts lp on lp.account_id = l.author
            where m.account_id = $1
              and not (c.kind = 'direct' and (o.account_id is null
                   or exists (select 1 from blocks b where b.blocker = $1 and b.blocked = o.account_id)
                   or (l.author is null and c.created_by is distinct from $1)))
            order by 12 desc
            """, connection), me.Id), row => new Listed(
                row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetString(3), row.GetBoolean(4), row.GetInt64(5),
                row.IsDBNull(6) ? null : new Person(row.GetGuid(6), row.GetString(7)),
                row.IsDBNull(8) ? null : row.GetString(8), row.IsDBNull(9) ? null : row.GetString(9),
                !row.IsDBNull(10) && row.GetGuid(10) == me.Id, row.GetFieldValue<DateTimeOffset>(11), row.GetInt64(12), row.GetBoolean(13)), cancellationToken);
        var invitations = await Rows(Command(new NpgsqlCommand(
            $"""
            select c.id, c.name, c.purpose, {PeopleCount}, p.name
            from invitations i
            join conversations c on c.id = i.conversation
            join accounts p on p.account_id = i.invited_by
            where i.account_id = $1 and not exists (select 1 from blocks b where b.blocker = $1 and b.blocked = i.invited_by)
            order by i.invited_at desc
            """, connection), me.Id), row => new Invited(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetInt64(3), row.GetString(4)), cancellationToken);
        return new Listing(me, conversations, invitations);
    }

    /// <summary>
    /// A conversation as one of the people in it reads it: the latest page of
    /// what was said, or the page before the message `before`. Null to anyone
    /// who is not in it.
    /// </summary>
    public async Task<Conversation?> ReadAsync(Guid me, Guid conversation, long before, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        string kind, name, purpose, role;
        bool open, muted;
        long readTo, seesFrom;
        await using (var reader = await Command(new NpgsqlCommand(
            """
            select c.kind, c.name, c.purpose, c.open, m.role, m.read_to, m.sees_from, m.muted
            from members m join conversations c on c.id = m.conversation
            where m.account_id = $1 and c.id = $2
            """, connection), me, conversation).ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }
            (kind, name, purpose, open, role, readTo, seesFrom, muted) = (reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetBoolean(3), reader.GetString(4), reader.GetInt64(5), reader.GetInt64(6), reader.GetBoolean(7));
        }
        var people = await PeopleIn(connection, conversation, cancellationToken);
        var messages = await Rows(Command(new NpgsqlCommand(
            $"""
            select x.id, x.kind, x.author, p.name, x.body, x.at, ip.name
            from messages x
            join accounts p on p.account_id = x.author
            left join accounts ip on ip.account_id = x.other
            where x.conversation = $2 and x.id > $3 and ($4 = 0 or x.id < $4) and {NotBlocked}
            order by x.id desc limit {PageOfMessages + 1}
            """, connection), me, conversation, seesFrom, before), row => new Said(
                row.GetInt64(0), row.GetString(1), row.GetGuid(2), row.GetString(3), row.GetGuid(2) == me, row.GetString(4),
                row.GetFieldValue<DateTimeOffset>(5), row.IsDBNull(6) ? null : row.GetString(6)), cancellationToken);
        var more = messages.Length > PageOfMessages;
        var page = messages.Take(PageOfMessages).Reverse().ToArray();
        // The other person in a direct conversation is named whether or not they are in Messages now.
        var with = kind != Direct ? null : (await Rows(Command(new NpgsqlCommand(
            "select p.account_id, p.name from members m join accounts p on p.account_id = m.account_id where m.conversation = $1 and m.account_id <> $2", connection),
            conversation, me), row => new Person(row.GetGuid(0), row.GetString(1)), cancellationToken)).FirstOrDefault();
        var away = with is not null && !people.Any(p => p.Id == with.Id);
        return new Conversation(conversation, kind, name, purpose, open, role, with, people, page, readTo, more, away, muted);
    }

    /// <summary>
    /// Says something in a conversation, and queues a notice for everyone else
    /// in it who has not muted it or blocked the author. Null to anyone who is not in it,
    /// and in a direct conversation whose other person isn't in Messages now.
    /// </summary>
    public async Task<long?> SayAsync(Guid me, Guid conversation, string text, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (await Scalar(connection,
            $"""
            select 1 from members m join conversations c on c.id = m.conversation
            where m.account_id = $1 and c.id = $2
              and (c.kind = 'room' or exists (select 1 from members p where p.conversation = c.id and p.account_id <> $1 and {Here}))
            """, cancellationToken, me, conversation) is null)
        {
            return null;
        }
        var id = (long)(await Scalar(connection,
            "insert into messages (conversation, kind, author, body) values ($2, 'said', $1, $3) returning id", cancellationToken, me, conversation, text))!;
        await Run(connection, "update conversations set last_at = now() where id = $1", cancellationToken, conversation);
        await Run(connection, "update members set read_to = $3 where account_id = $1 and conversation = $2", cancellationToken, me, conversation, id);
        await Run(connection,
            $"""
            insert into notices (account_id, message)
            select p.account_id, $3 from members p
            where p.conversation = $2 and p.account_id <> $1 and not p.muted and {Here}
              and not exists (select 1 from blocks b where b.blocker = p.account_id and b.blocked = $1)
            """, cancellationToken, me, conversation, id);
        await PhoneStore.QueueAsync(connection, conversation, id, cancellationToken);
        await Announce(connection, conversation, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return id;
    }

    /// <summary>
    /// Deletes something its author said, for everyone, and any notice of it.
    /// What anyone else wrote is not found, whoever asks.
    /// </summary>
    public async Task<Outcome> UnsayAsync(Guid me, Guid conversation, long message, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await PhoneStore.DropNoticesAsync(connection, "x.id = $3 and x.conversation = $2 and x.author = $1 and x.kind = 'said'", cancellationToken, me, conversation, message);
        if (await Scalar(connection,
            "delete from messages where id = $3 and conversation = $2 and author = $1 and kind = 'said' returning id",
            cancellationToken, me, conversation, message) is null)
        {
            return Outcome.NotFound;
        }
        await Announce(connection, conversation, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Outcome.Done;
    }

    /// <summary>Asks us to look at a message someone else wrote, which whoever asks can read. Asking twice is asking once.</summary>
    public async Task<Outcome> ReportAsync(Guid me, Guid conversation, long message, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        return await Scalar(connection,
            """
            insert into reports (message, account_id)
            select x.id, $1 from messages x join members m on m.conversation = x.conversation and m.account_id = $1
            where x.id = $3 and x.conversation = $2 and x.kind = 'said' and x.author <> $1 and x.id > m.sees_from
            on conflict (message, account_id) do update set at = now(), done_at = null
            returning 1
            """, cancellationToken, me, conversation, message) is null ? Outcome.NotFound : Outcome.Done;
    }

    /// <summary>Deletes a message that was reported, for everyone in the conversation. One that wasn't can't be deleted by anyone but whoever wrote it.</summary>
    public async Task<Outcome> RemoveReportedAsync(long message, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await PhoneStore.DropNoticesAsync(connection, "x.id = $1 and exists (select 1 from reports r where r.message = x.id)", cancellationToken, message);
        if (await Scalar(connection, "delete from messages x where x.id = $1 and exists (select 1 from reports r where r.message = x.id) returning x.conversation",
            cancellationToken, message) is not Guid conversation)
        {
            return Outcome.NotFound;
        }
        await Announce(connection, conversation, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Outcome.Done;
    }

    /// <summary>Records how far someone has read, and drops the notices for what they have now seen.</summary>
    public async Task MarkReadAsync(Guid me, Guid conversation, long to, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await Run(connection,
            """
            update members set read_to = greatest(read_to, least($3, (select coalesce(max(id), 0) from messages where conversation = $2)))
            where account_id = $1 and conversation = $2
            """, cancellationToken, me, conversation, to);
        await PhoneStore.DropNoticesAsync(connection, "n.account_id = $1 and x.conversation = $2 and x.id <= $3", cancellationToken, me, conversation, to);
        // Their other pages show what is new too.
        await Announce(connection, me, cancellationToken, toPerson: true);
    }

    /// <summary>Mutes a conversation for someone, or stops muting it. Muted, it is read as before and sends them no notices.</summary>
    public async Task<Outcome> MuteAsync(Guid me, Guid conversation, bool on, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (await Scalar(connection, "update members set muted = $3 where account_id = $1 and conversation = $2 returning 1", cancellationToken, me, conversation, on) is null)
        {
            return Outcome.NotFound;
        }
        if (on)
        {
            await PhoneStore.DropNoticesAsync(connection, "n.account_id = $1 and x.conversation = $2", cancellationToken, me, conversation);
        }
        await Announce(connection, me, cancellationToken, toPerson: true);
        await transaction.CommitAsync(cancellationToken);
        return Outcome.Done;
    }

    /// <summary>What someone has notices of, oldest first: all that their phone should be showing.</summary>
    public async Task<Waiting[]> WaitingAsync(Guid me, CancellationToken cancellationToken) =>
        await Rows(Command(database.CreateCommand(
            "select x.id, x.conversation from notices n join messages x on x.id = n.message where n.account_id = $1 order by x.id"), me),
            row => new Waiting(row.GetInt64(0), row.GetGuid(1)), cancellationToken);

    /// <summary>One message someone has a notice of, or null where they have none: it has been read, or was never for them.</summary>
    public async Task<Noticed?> NoticedAsync(Guid me, long message, CancellationToken cancellationToken) =>
        (await Rows(Command(database.CreateCommand(
            """
            select x.id, c.id, c.kind, c.name, a.account_id, a.name, x.body, x.at
            from notices n join messages x on x.id = n.message join conversations c on c.id = x.conversation join accounts a on a.account_id = x.author
            where n.account_id = $1 and x.id = $2
            """), me, message),
            row => new Noticed(row.GetInt64(0), row.GetGuid(1), row.GetString(2), row.GetString(3), row.GetGuid(4), row.GetString(5), row.GetString(6),
                row.GetFieldValue<DateTimeOffset>(7)), cancellationToken)).FirstOrDefault();

    /// <summary>How much is new to someone: messages they have not read, and rooms they are asked into.</summary>
    public async Task<long> UnreadAsync(Guid me, CancellationToken cancellationToken)
    {
        await using var command = Command(database.CreateCommand(
            $"""
            select (select count(*) from members m join messages x on x.conversation = m.conversation
                     where m.account_id = $1 and x.kind = 'said' and x.id > m.read_to and x.id > m.sees_from
                       and x.author <> $1 and {NotBlocked})
                 + (select count(*) from invitations i
                     where i.account_id = $1 and not exists (select 1 from blocks b where b.blocker = $1 and b.blocked = i.invited_by))
            """), me);
        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>Starts a room, with whoever starts it as its owner, and asks in the people named.</summary>
    public async Task<Guid> StartRoomAsync(Guid me, string name, string purpose, bool open, Guid[] invite, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var id = (Guid)(await Scalar(connection,
            "insert into conversations (kind, name, purpose, open, created_by) values ('room', $2, $3, $4, $1) returning id",
            cancellationToken, me, name, purpose, open))!;
        await Run(connection, "insert into members (conversation, account_id, role) values ($2, $1, 'owner')", cancellationToken, me, id);
        await Invite(connection, me, id, invite, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return id;
    }

    /// <summary>The rooms the site keeps, in their order. `me` is null for someone who isn't a member.</summary>
    public async Task<StandingRoom[]> StandingRoomsAsync(Guid? me, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        return await Rows(Command(new NpgsqlCommand(
            """
            select c.id, c.name, c.purpose, exists (select 1 from members m where m.conversation = c.id and m.account_id = $1)
            from conversations c where c.standing is not null order by c.standing
            """, connection), me ?? Guid.Empty), row => new StandingRoom(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetBoolean(3)), cancellationToken);
    }

    /// <summary>A room's page, or null to anyone it is not there for: a room by invitation is there for the people in it and the people asked in.</summary>
    public async Task<RoomPage?> RoomAsync(Guid me, Guid room, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        var found = await Rows(Command(new NpgsqlCommand(
            $"""
            select c.name, c.purpose, c.open, {PeopleCount}, coalesce(m.role, ''), a.name, c.standing is not null
            from conversations c
            left join members m on m.conversation = c.id and m.account_id = $1
            left join invitations i on i.conversation = c.id and i.account_id = $1
                and not exists (select 1 from blocks b where b.blocker = $1 and b.blocked = i.invited_by)
            left join accounts a on a.account_id = i.invited_by
            where c.id = $2 and c.kind = 'room' and (c.open or m.account_id is not null or i.account_id is not null)
            """, connection), me, room),
            row => new RoomPage(room, row.GetString(0), row.GetString(1), row.GetBoolean(2), row.GetInt64(3), row.GetString(4), row.IsDBNull(5) ? null : row.GetString(5), [], row.GetBoolean(6)),
            cancellationToken);
        if (found is not [var page])
        {
            return null;
        }
        return page.Role.Length == 0 ? page : page with { People = await PeopleIn(connection, room, cancellationToken) };
    }

    /// <summary>Changes what a room is called and what it is for, which is its owner's to do.</summary>
    public async Task<Outcome> EditRoomAsync(Guid me, Guid room, string name, string purpose, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        if (await Scalar(connection,
            "select m.role from members m join conversations c on c.id = m.conversation where m.account_id = $1 and c.id = $2 and c.kind = 'room'",
            cancellationToken, me, room) is not string role)
        {
            return Outcome.NotFound;
        }
        if (role != Owner)
        {
            return Outcome.Refused;
        }
        await Run(connection, "update conversations set name = $2, purpose = $3 where id = $1", cancellationToken, room, name, purpose);
        await Announce(connection, room, cancellationToken);
        return Outcome.Done;
    }

    /// <summary>Who there is to see in a conversation: the people in it who are in Messages now.</summary>
    private static Task<Member[]> PeopleIn(NpgsqlConnection connection, Guid conversation, CancellationToken cancellationToken) =>
        Rows(Command(new NpgsqlCommand(
            $"""
            select p.account_id, p.name, m.role from members m join accounts p on p.account_id = m.account_id
            where m.conversation = $1 and {Here} order by (m.role = 'owner') desc, lower(p.name)
            """, connection), conversation), row => new Member(row.GetGuid(0), row.GetString(1), row.GetString(2)), cancellationToken);

    /// <summary>
    /// Asks people into a room. Anyone in an open room may; in a room by
    /// invitation, only an owner. Someone already in it, or who has blocked
    /// the person asking, is passed over without a word.
    /// </summary>
    public async Task<Outcome> InviteAsync(Guid me, Guid conversation, Guid[] people, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var reader = await Command(new NpgsqlCommand(
            """
            select c.open, m.role from members m join conversations c on c.id = m.conversation
            where m.account_id = $1 and c.id = $2 and c.kind = 'room'
            """, connection), me, conversation).ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                return Outcome.NotFound;
            }
            if (!reader.GetBoolean(0) && reader.GetString(1) != Owner)
            {
                return Outcome.Refused;
            }
        }
        await Invite(connection, me, conversation, people, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Outcome.Done;
    }

    private static async Task Invite(NpgsqlConnection connection, Guid me, Guid conversation, Guid[] people, CancellationToken cancellationToken)
    {
        if (people.Length == 0)
        {
            return;
        }
        var invited = await Rows(Command(new NpgsqlCommand(
            $"""
            insert into invitations (conversation, account_id, invited_by)
            select $2, p.account_id, $1 from accounts p
            where p.account_id = any($3) and p.account_id <> $1 and {Here}
              and not exists (select 1 from members m where m.conversation = $2 and m.account_id = p.account_id)
              and not exists (select 1 from blocks b where b.blocker = p.account_id and b.blocked = $1)
            on conflict do nothing
            returning account_id
            """, connection), me, conversation, people), row => row.GetGuid(0), cancellationToken);
        foreach (var person in invited)
        {
            await Announcements.InvitedAsync(connection, conversation, person, cancellationToken);
            await Announce(connection, person, cancellationToken, toPerson: true);
        }
    }

    /// <summary>The direct conversation between two people, started if there is none. Null when there is nobody to start it with.</summary>
    public async Task<Guid?> DirectAsync(Guid me, Guid other, CancellationToken cancellationToken)
    {
        if (me == other)
        {
            return null;
        }
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (await Scalar(connection, $"select 1 from accounts p where account_id = $1 and {Here}", cancellationToken, other) is null)
        {
            return null;
        }
        var key = me.CompareTo(other) < 0 ? $"{me}:{other}" : $"{other}:{me}";
        await Run(connection,
            "insert into conversations (kind, direct_key, created_by) values ('direct', $2, $1) on conflict (direct_key) do nothing", cancellationToken, me, key);
        var id = (Guid)(await Scalar(connection, "select id from conversations where direct_key = $1", cancellationToken, key))!;
        await Run(connection,
            "insert into members (conversation, account_id) values ($1, $2), ($1, $3) on conflict do nothing", cancellationToken, id, me, other);
        await transaction.CommitAsync(cancellationToken);
        return id;
    }

    /// <summary>
    /// Joins a room: an open one, or one the person has been asked into. The
    /// room is told. To anyone else a room by invitation is not there.
    /// </summary>
    public async Task<Outcome> JoinAsync(Guid me, Guid conversation, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (await Scalar(connection, "select open from conversations where id = $1 and kind = 'room' for update", cancellationToken, conversation) is not bool open)
        {
            return Outcome.NotFound;
        }
        if (await Scalar(connection, "select 1 from members where account_id = $1 and conversation = $2", cancellationToken, me, conversation) is not null)
        {
            return Outcome.Done;
        }
        var invitedBy = await Scalar(connection,
            "delete from invitations where account_id = $1 and conversation = $2 returning invited_by", cancellationToken, me, conversation) as Guid?;
        if (!open && invitedBy is null)
        {
            return Outcome.NotFound;
        }
        await Announcements.AnsweredAsync(connection, conversation, me, cancellationToken);
        // Someone asked into a room by invitation reads only what is said from here on.
        await Run(connection,
            """
            insert into members (conversation, account_id, sees_from)
            values ($2, $1, case when $3 then 0 else (select coalesce(max(id), 0) from messages where conversation = $2) end)
            """, cancellationToken, me, conversation, open);
        // A room by invitation is told who asked them in.
        if (open)
        {
            await Run(connection, "insert into messages (conversation, kind, author) values ($2, 'joined', $1)", cancellationToken, me, conversation);
        }
        else
        {
            await Run(connection,
                "insert into messages (conversation, kind, author, other) values ($2, 'joined', $1, $3)", cancellationToken, me, conversation, invitedBy!.Value);
        }
        await Announce(connection, conversation, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Outcome.Done;
    }

    public async Task<Outcome> DeclineAsync(Guid me, Guid conversation, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await Announcements.AnsweredAsync(connection, conversation, me, cancellationToken);
        return await Scalar(connection, "delete from invitations where account_id = $1 and conversation = $2 returning 1", cancellationToken, me, conversation) is null
            ? Outcome.NotFound
            : Outcome.Done;
    }

    /// <summary>Leaves a room, without a word to it. A room nobody is left in is removed; one left without an owner passes to whoever has been in it longest. A room the site keeps stays as it is.</summary>
    public async Task<Outcome> LeaveAsync(Guid me, Guid conversation, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (await Scalar(connection,
            """
            delete from members m using conversations c
            where c.id = m.conversation and c.kind = 'room' and m.account_id = $1 and m.conversation = $2 returning 1
            """, cancellationToken, me, conversation) is null)
        {
            return Outcome.NotFound;
        }
        await PhoneStore.DropNoticesAsync(connection, "n.account_id = $1 and x.conversation = $2", cancellationToken, me, conversation);
        await Settle(connection, conversation, cancellationToken);
        await Announce(connection, conversation, cancellationToken);
        await Announce(connection, me, cancellationToken, toPerson: true);
        await transaction.CommitAsync(cancellationToken);
        return Outcome.Done;
    }

    /// <summary>After someone has gone from a room: removes it if it is empty, and sees that it has an owner if not.</summary>
    private static async Task Settle(NpgsqlConnection connection, Guid room, CancellationToken cancellationToken)
    {
        if (await Scalar(connection, "select standing from conversations where id = $1", cancellationToken, room) is int)
        {
            return;
        }
        await Run(connection,
            "delete from conversations c where c.id = $1 and c.kind = 'room' and not exists (select 1 from members m where m.conversation = c.id)",
            cancellationToken, room);
        await Run(connection,
            """
            update members set role = 'owner'
            where conversation = $1
              and not exists (select 1 from members o where o.conversation = $1 and o.role = 'owner')
              and account_id = (select account_id from members where conversation = $1 order by joined_at, account_id limit 1)
            """, cancellationToken, room);
    }

    /// <summary>
    /// The people and the open rooms that match what was typed: a person by
    /// name, or by how their unit starts. With nothing typed, the open rooms
    /// this person is not in. A room by invitation is never found.
    /// </summary>
    public async Task<Found> FindAsync(Guid me, string typed, bool all, CancellationToken cancellationToken)
    {
        static string Plain(string text) => text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        var like = $"%{Plain(typed)}%";
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        var most = all ? int.MaxValue : 20;
        var people = typed.Length == 0 && !all ? [] : await Rows(Command(new NpgsqlCommand(
            $"""
            select p.account_id, p.name, s.unit from accounts p
            join profiles s on s.account_id = p.account_id
            where p.account_id <> $1 and {Here} and (p.name ilike $2 or s.unit ilike $3)
            order by lower(p.name), p.account_id limit $4
            """, connection), me, like, $"{Plain(UnitAlone(typed))}%", most),
            row => new FoundPerson(row.GetGuid(0), row.GetString(1), row.GetString(2)), cancellationToken);
        var rooms = await Rows(Command(new NpgsqlCommand(
            $"""
            select c.id, c.name, c.purpose, {PeopleCount}
            from conversations c
            where c.kind = 'room' and c.open and (c.name ilike $2 or c.purpose ilike $2)
              and not exists (select 1 from members m where m.conversation = c.id and m.account_id = $1)
            order by c.last_at desc limit $3
            """, connection), me, like, most), AsRoom, cancellationToken);
        return new Found(people, rooms);
    }

    /// <summary>What one person sees of another, or null when there is no such person.</summary>
    public async Task<Card?> CardAsync(Guid me, Guid other, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        var shown = await Rows(Command(new NpgsqlCommand(
            $"""
            select p.name, s.unit, s.email, s.phone, s.about from accounts p
            join profiles s on s.account_id = p.account_id
            where p.account_id = $1 and {Here}
            """, connection), other),
            row => (Name: row.GetString(0), Unit: row.GetString(1), Email: row.GetString(2), Phone: row.GetString(3), About: row.GetString(4)), cancellationToken);
        if (me == other || shown is not [var they])
        {
            return null;
        }
        var blocked = await Scalar(connection, "select 1 from blocks where blocker = $1 and blocked = $2", cancellationToken, me, other) is not null;
        var rooms = await Rows(Command(new NpgsqlCommand(
            $"""
            select c.id, c.name, c.purpose, {PeopleCount}
            from conversations c
            join members a on a.conversation = c.id and a.account_id = $1
            join members b on b.conversation = c.id and b.account_id = $2
            where c.kind = 'room' order by lower(c.name)
            """, connection), me, other), AsRoom, cancellationToken);
        return new Card(other, they.Name, they.Unit, they.Email, they.Phone, they.About, blocked, rooms);
    }

    /// <summary>Blocks someone, or stops blocking them.</summary>
    public async Task<Outcome> BlockAsync(Guid me, Guid other, bool block, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        if (me == other || await Scalar(connection, "select 1 from accounts where account_id = $1", cancellationToken, other) is null)
        {
            return Outcome.NotFound;
        }
        await Run(connection, block
            ? "insert into blocks (blocker, blocked) values ($1, $2) on conflict do nothing"
            : "delete from blocks where blocker = $1 and blocked = $2", cancellationToken, me, other);
        if (block)
        {
            await PhoneStore.DropNoticesAsync(connection, "n.account_id = $1 and x.author = $2", cancellationToken, me, other);
        }
        return Outcome.Done;
    }

    /// <summary>Who is in a conversation: the people to tell when it changes.</summary>
    public async Task<Guid[]> MembersOfAsync(Guid conversation, CancellationToken cancellationToken)
    {
        await using var command = Command(database.CreateCommand($"select p.account_id from members p where p.conversation = $1 and {Here}"), conversation);
        return await Rows(command, row => row.GetGuid(0), cancellationToken);
    }

    /// <summary>
    /// Turns Messages on or off for a member, and tells everyone they talk
    /// with. Nothing of theirs is lost by it: turned on again, they are back
    /// where they were. False for an account that is not a member.
    /// </summary>
    public async Task<bool> TurnAsync(Guid me, bool on, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (await Scalar(connection,
            $"""
            insert into account_settings (account_id, messages)
            select p.account_id, $2 from accounts p where p.account_id = $1 and {AccountStore.Holds("p.account_id", Capabilities.Member)}
            on conflict (account_id) do update set messages = excluded.messages returning 1
            """, cancellationToken, me, on) is null)
        {
            return false;
        }
        if (!on)
        {
            await PhoneStore.DropNoticesAsync(connection, "n.account_id = $1", cancellationToken, me);
        }
        foreach (var conversation in await Rows(Command(new NpgsqlCommand("select conversation from members where account_id = $1", connection), me), row => row.GetGuid(0), cancellationToken))
        {
            await Announce(connection, conversation, cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>How many notices are waiting for someone: messages they have yet to be told of.</summary>
    public async Task<long> WaitingNoticesAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var command = Command(database.CreateCommand("select count(*) from notices where account_id = $1 and told_at is null"), account);
        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>
    /// Forgets an account that has been deleted: what it wrote, the rooms it
    /// was in, and the direct conversations it was one half of.
    /// </summary>
    public async Task ForgetAccountAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var rooms = await Rows(Command(new NpgsqlCommand(
            "select m.conversation from members m join conversations c on c.id = m.conversation where m.account_id = $1 and c.kind = 'room'", connection), account),
            row => row.GetGuid(0), cancellationToken);
        await PhoneStore.DropNoticesAsync(connection, "x.author = $1", cancellationToken, account);
        await Run(connection,
            "delete from conversations c where c.kind = 'direct' and exists (select 1 from members m where m.conversation = c.id and m.account_id = $1)",
            cancellationToken, account);
        await Run(connection, "delete from accounts where account_id = $1", cancellationToken, account);
        foreach (var room in rooms)
        {
            await Settle(connection, room, cancellationToken);
            await Announce(connection, room, cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    private static FoundRoom AsRoom(NpgsqlDataReader row) => new(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetInt64(3));

    /// <summary>Says that a conversation has changed, or that one person's list has, to whoever is listening. It goes out when the transaction commits.</summary>
    private static Task Announce(NpgsqlConnection connection, Guid about, CancellationToken cancellationToken, bool toPerson = false) =>
        Run(connection, "select pg_notify($1, $2)", cancellationToken, Channel, $"{(toPerson ? 'p' : 'c')}:{about}");

    private static NpgsqlCommand Command(NpgsqlCommand command, params object[] values)
    {
        foreach (var value in values)
        {
            command.Parameters.AddWithValue(value);
        }
        return command;
    }

    private static async Task Run(NpgsqlConnection connection, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = Command(new NpgsqlCommand(sql, connection), values);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<object?> Scalar(NpgsqlConnection connection, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = Command(new NpgsqlCommand(sql, connection), values);
        return await command.ExecuteScalarAsync(cancellationToken) is { } value and not DBNull ? value : null;
    }

    private static async Task<T[]> Rows<T>(NpgsqlCommand command, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken)
    {
        await using (command)
        {
            var rows = new List<T>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(read(reader));
            }
            return [.. rows];
        }
    }
}
