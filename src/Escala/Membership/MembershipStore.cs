using System.Security.Cryptography;
using Npgsql;

namespace Escala.Membership;

/// <summary>Where someone's membership stands, as they see it.</summary>
public sealed record Mine(string State, string? Way, string? Note, string? ExpiresOn, bool Welcomed);

/// <summary>What a member keeps about themselves: their name, and what neighbors see of them.</summary>
public sealed record Profile(Guid Id, string Name, string Unit, string Email, string Phone, string About, string SignedInWith);

public sealed record Asking(Guid Id, string Name, string Email, string Way, string Wrote, DateTimeOffset AskedAt);
public sealed record Waiting(Guid Id, string Name, string Email, string Way, string Wrote, string Code, string CodeTo, string ExpiresOn, DateTimeOffset? ReadyAt);
public sealed record Joined(Guid Id, string Name, string Email, DateTimeOffset MemberAt, string Unit, string Invitation);
public sealed record Closed(Guid Id, string Name, string Email, string Note, DateTimeOffset ClosedAt);

/// <summary>A name or a unit that a member changed, until whoever keeps the membership has seen it.</summary>
public sealed record Change(long Id, Guid Account, string Name, string What, string Was, string Became, DateTimeOffset At);

/// <summary>Someone who came in by an invitation code. The name is empty once their membership or their account is gone.</summary>
public sealed record Use(string Name, DateTimeOffset At);

/// <summary>An invitation code, and who has used it. By is the member who made it to pass on, and empty for one made by whoever keeps the membership. Over says why it can no longer be used: full, expired or canceled.</summary>
public sealed record Invitation(string Code, string Note, string By, int Max, DateTimeOffset MadeAt, string ExpiresOn, string Over, Use[] Used);

/// <summary>Everything whoever keeps the membership works from.</summary>
public sealed record Overview(Asking[] Asking, Waiting[] Waiting, Joined[] Members, Closed[] Closed, Change[] Changes, Invitation[] Invitations);

/// <summary>A member's own invitation, for neighbors: its code, the last day it can be used, and how many more people it lets in.</summary>
public sealed record SignUpLink(string Code, string ExpiresOn, int Left);

public enum Entered { In, Wrong, Spent }

/// <summary>How entering an invitation code went: in, no such code, a code that can no longer be used, too many wrong tries, or a member already.</summary>
public enum Invited { In, Wrong, Over, Stopped, Already }

/// <summary>
/// Who is a member, and how they came to be one.
///
/// Someone asks, by email or for a code at the front desk, and writes who
/// they are. Whoever keeps the membership confirms them outright, or makes
/// them a code: sent to an address, or left in an envelope. Entering the code
/// makes them a member. A request can be closed, and the person may ask again.
/// Ending a membership keeps nothing of it, so an invitation lets the person
/// back in as it would anyone.
///
/// Whoever keeps the membership can also add any account to it, asked or not.
///
/// An invitation code needs no request: whoever enters one is a member at
/// once, until the code has been used by as many people as it was made for.
///
/// The app keeps a member's name itself. It starts as the name they signed
/// up with and is theirs to change.
/// </summary>
public sealed class MembershipStore(NpgsqlDataSource database)
{
    public const string ByEmail = "email";
    public const string AtTheDesk = "desk";

    public const int LongestWritten = 120;
    public const int LongestName = 80;
    public const int LongestUnit = 20;
    public const int LongestPhone = 30;
    public const int LongestAbout = 80;
    public const int LongestEmail = 254;

    /// <summary>How long a code can be entered, and how many wrong tries it takes.</summary>
    public const int DaysACodeLasts = 30;
    public const int MostTries = 100;

    public const int LongestNote = 80;
    public const int MostPeopleOnACode = 10000;

    /// <summary>How many neighbors a member's own link lets in, and how many links they can have made in the days one lasts.</summary>
    public const int PeopleOnALink = 6;
    public const int MostLinks = 5;

    /// <summary>A link with fewer days left than this is not given out again: a new one is made.</summary>
    private const int DaysWorthPassingOn = 21;

    // Letters and digits that are not mistaken for one another when read off paper.
    private const string CodeLetters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    private const string CanBeUsed =
        "canceled_at is null and expires_on >= current_date and (select count(*) from membership_invitation_uses u where u.code = i.code) < max_uses";

    /// <summary>A code as it is kept, however it was written: in fours, in any case.</summary>
    private static string AsKept(string written) => new([.. written.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit)]);

    /// <summary>Where an account's membership stands. Someone who has not asked has none.</summary>
    public async Task<Mine> MineAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var command = Command(database.CreateCommand(
            """
            select state, way, note, code_ready_at is not null, to_char(code_expires_on, 'YYYY-MM-DD'), welcomed_at is not null
            from memberships where account_id = $1
            """), account);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new Mine("none", null, null, null, false);
        }
        var (state, way, note) = (reader.GetString(0), reader.GetString(1), reader.GetString(2));
        return state switch
        {
            // A code that is made but not yet left at the desk is still a request to the person waiting for it.
            "code" when reader.GetBoolean(3) => new Mine("code", way, null, reader.GetString(4), false),
            "code" or "asking" => new Mine("asking", way, null, null, false),
            "member" => new Mine("member", null, null, null, reader.GetBoolean(5)),
            _ => new Mine("none", null, note.Length > 0 ? note : null, null, false),
        };
    }

    /// <summary>A member's name, or null for an account that is not one.</summary>
    public async Task<string?> NameOfMemberAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var command = Command(database.CreateCommand("select name from memberships where account_id = $1 and state = 'member'"), account);
        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    /// <summary>Asks to become a member. Asking again replaces what was asked before. False for someone who already is one.</summary>
    public async Task<bool> AskAsync(Guid account, string name, string email, string way, string wrote, CancellationToken cancellationToken)
    {
        await using var command = Command(database.CreateCommand(
            """
            insert into memberships (account_id, name, email, state, way, wrote) values ($1, $2, $3, 'asking', $4, $5)
            on conflict (account_id) do update set
                name = excluded.name, email = excluded.email, state = 'asking', way = excluded.way, wrote = excluded.wrote, note = '',
                code = null, code_to = '', code_expires_on = null, code_ready_at = null, code_tries = 0,
                asked_at = now(), closed_at = null
            where memberships.state <> 'member'
            """), account, name, email, way, wrote);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    /// <summary>Takes back a request, so the person can make another.</summary>
    public async Task StartOverAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var command = Command(database.CreateCommand("delete from memberships where account_id = $1 and state <> 'member'"), account);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Tries a code. The right one makes its account a member. A wrong one is
    /// counted, and a code that has run out of days or of tries is spent.
    /// </summary>
    public async Task<Entered> EnterAsync(Guid account, string written, CancellationToken cancellationToken)
    {
        var code = AsKept(written);
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var read = Command(new NpgsqlCommand(
            """
            select code, code_tries < $2 and code_expires_on >= current_date from memberships
            where account_id = $1 and state = 'code' and code_ready_at is not null for update
            """, connection), account, MostTries))
        await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken) || !reader.GetBoolean(1))
            {
                return Entered.Spent;
            }
            if (!CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(reader.GetString(0)), System.Text.Encoding.ASCII.GetBytes(code)))
            {
                await reader.CloseAsync();
                await Run(connection, "update memberships set code_tries = code_tries + 1 where account_id = $1", cancellationToken, account);
                await transaction.CommitAsync(cancellationToken);
                return Entered.Wrong;
            }
        }
        await Run(connection, $"update memberships set {NowAMember} where account_id = $1", cancellationToken, account);
        await transaction.CommitAsync(cancellationToken);
        return Entered.In;
    }

    /// <summary>
    /// Tries an invitation code. One that can still be used makes the account
    /// a member at once, whatever request it had open. A code that does not
    /// exist is a wrong try, counted against the account and never against a code.
    /// </summary>
    public async Task<Invited> UseInvitationAsync(Guid account, string name, string email, string written, CancellationToken cancellationToken)
    {
        var code = AsKept(written);
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (await Scalar(connection, "select state from memberships where account_id = $1 for update", cancellationToken, account) is "member")
        {
            return Invited.Already;
        }
        if (await Scalar(connection, "select tries from membership_invitation_tries where account_id = $1", cancellationToken, account) is int tries && tries >= MostTries)
        {
            return Invited.Stopped;
        }
        bool? open;
        await using (var read = Command(new NpgsqlCommand(
            $"select {CanBeUsed} from membership_invitations i where code = $1 for update", connection), code))
        await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
        {
            open = await reader.ReadAsync(cancellationToken) ? reader.GetBoolean(0) : null;
        }
        if (open is null)
        {
            await Run(connection,
                "insert into membership_invitation_tries (account_id, tries) values ($1, 1) on conflict (account_id) do update set tries = membership_invitation_tries.tries + 1",
                cancellationToken, account);
            await transaction.CommitAsync(cancellationToken);
            return Invited.Wrong;
        }
        if (open is false)
        {
            return Invited.Over;
        }
        await Run(connection,
            """
            insert into memberships (account_id, name, email, state, way, wrote, member_at, invitation) values ($1, $2, $3, 'member', 'invitation', '', now(), $4)
            on conflict (account_id) do update set
                name = excluded.name, email = excluded.email, state = 'member', way = 'invitation', wrote = '', note = '',
                code = null, code_to = '', code_expires_on = null, code_ready_at = null, code_tries = 0,
                member_at = now(), closed_at = null, invitation = excluded.invitation
            """, cancellationToken, account, name, email, code);
        await Run(connection, "insert into membership_invitation_uses (code, account_id, name) values ($1, $2, $3)", cancellationToken, code, account, name);
        await transaction.CommitAsync(cancellationToken);
        return Invited.In;
    }

    /// <summary>Whether an invitation code can still be used, or null when there is no such code.</summary>
    public async Task<bool?> InvitationStandsAsync(string written, CancellationToken cancellationToken)
    {
        await using var command = Command(database.CreateCommand($"select {CanBeUsed} from membership_invitations i where code = $1"), AsKept(written));
        return await command.ExecuteScalarAsync(cancellationToken) as bool?;
    }

    /// <summary>Makes an invitation code that so many people can use. Returns the code.</summary>
    public async Task<string> MakeInvitationAsync(int max, string note, CancellationToken cancellationToken)
    {
        var code = RandomNumberGenerator.GetString(CodeLetters, 8);
        await Changed($"insert into membership_invitations (code, note, max_uses, expires_on) values ($1, $2, $3, current_date + {DaysACodeLasts})", cancellationToken, code, note, max);
        return code;
    }

    /// <summary>
    /// The link a member passes to a neighbor: the one they already have while
    /// it has days and people left on it, and a new one otherwise. Null for an
    /// account that is not a member, or one that has made as many as it may.
    /// </summary>
    public async Task<SignUpLink?> SignUpLinkAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        // Held, so pressing twice makes one link.
        if (await Scalar(connection, "select 1 from memberships where account_id = $1 and state = 'member' for update", cancellationToken, account) is null)
        {
            return null;
        }
        async Task<SignUpLink?> Best(int days)
        {
            await using var read = Command(new NpgsqlCommand(
                $"""
                select code, to_char(expires_on, 'YYYY-MM-DD'), max_uses - (select count(*) from membership_invitation_uses u where u.code = i.code)::int
                from membership_invitations i where made_by = $1 and {CanBeUsed} and expires_on >= current_date + $2
                order by expires_on desc, made_at desc limit 1
                """, connection), account, days);
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            return await reader.ReadAsync(cancellationToken) ? new SignUpLink(reader.GetString(0), reader.GetString(1), reader.GetInt32(2)) : null;
        }
        if (await Best(DaysWorthPassingOn) is { } had)
        {
            return had;
        }
        if (await Scalar(connection, $"select count(*) from membership_invitations where made_by = $1 and made_at > now() - interval '{DaysACodeLasts} days'", cancellationToken, account) is >= (long)MostLinks)
        {
            return await Best(0);
        }
        await Run(connection, $"insert into membership_invitations (code, max_uses, expires_on, made_by) values ($1, $2, current_date + {DaysACodeLasts}, $3)",
            cancellationToken, RandomNumberGenerator.GetString(CodeLetters, 8), PeopleOnALink, account);
        var made = await Best(0);
        await transaction.CommitAsync(cancellationToken);
        return made;
    }

    /// <summary>Stops an invitation code from being used again. Whoever came in by it stays.</summary>
    public Task<bool> CancelInvitationAsync(string code, CancellationToken cancellationToken) =>
        Changed("update membership_invitations set canceled_at = now() where code = $1 and canceled_at is null", cancellationToken, code);

    private const string NowAMember = "state = 'member', member_at = now(), code = null, code_to = '', code_expires_on = null, code_ready_at = null, code_tries = 0";

    /// <summary>What a member keeps about themselves, or null for an account that is not one.</summary>
    public async Task<Profile?> ProfileAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var command = Command(database.CreateCommand(
            "select name, unit, shown_email, phone, about, email from memberships where account_id = $1 and state = 'member'"), account);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? new Profile(account, reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5))
            : null;
    }

    /// <summary>
    /// Keeps what a member says about themselves. A changed name or unit is
    /// noted for whoever keeps the membership, and a changed name is the name
    /// their messages carry from then on. False for an account that is not a member.
    /// </summary>
    public async Task<bool> KeepProfileAsync(Guid account, string name, string unit, string email, string phone, string about, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        string wasName, wasUnit;
        await using (var read = Command(new NpgsqlCommand("select name, unit from memberships where account_id = $1 and state = 'member' for update", connection), account))
        await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                return false;
            }
            (wasName, wasUnit) = (reader.GetString(0), reader.GetString(1));
        }
        await Run(connection,
            "update memberships set name = $2, unit = $3, shown_email = $4, phone = $5, about = $6, welcomed_at = coalesce(welcomed_at, now()) where account_id = $1",
            cancellationToken, account, name, unit, email, phone, about);
        if (wasName != name)
        {
            await Run(connection, "insert into membership_changes (account_id, what, was, became) values ($1, 'name', $2, $3)", cancellationToken, account, wasName, name);
        }
        // Neighbors can find them from now on, whether or not they have opened messages.
        await Run(connection, "insert into people (account_id, name) values ($1, $2) on conflict (account_id) do update set name = excluded.name", cancellationToken, account, name);
        if (wasUnit != unit)
        {
            await Run(connection, "insert into membership_changes (account_id, what, was, became) values ($1, 'unit', $2, $3)", cancellationToken, account, wasUnit, unit);
        }
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<Overview> OverviewAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        var asking = await Rows(new NpgsqlCommand(
            "select account_id, name, email, way, wrote, asked_at from memberships where state = 'asking' order by asked_at desc", connection),
            row => new Asking(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetString(3), row.GetString(4), row.GetFieldValue<DateTimeOffset>(5)), cancellationToken);
        var waiting = await Rows(new NpgsqlCommand(
            """
            select account_id, name, email, way, wrote, code, code_to, to_char(code_expires_on, 'YYYY-MM-DD'), code_ready_at
            from memberships where state = 'code' order by asked_at desc
            """, connection),
            row => new Waiting(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetString(3), row.GetString(4), row.GetString(5), row.GetString(6), row.GetString(7),
                row.IsDBNull(8) ? null : row.GetFieldValue<DateTimeOffset>(8)), cancellationToken);
        var members = await Rows(new NpgsqlCommand(
            "select account_id, name, email, member_at, unit, invitation from memberships where state = 'member' order by lower(name), account_id", connection),
            row => new Joined(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetFieldValue<DateTimeOffset>(3), row.GetString(4), row.GetString(5)), cancellationToken);
        var closed = await Rows(new NpgsqlCommand(
            "select account_id, name, email, note, closed_at from memberships where state = 'closed' order by closed_at desc", connection),
            row => new Closed(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetString(3), row.GetFieldValue<DateTimeOffset>(4)), cancellationToken);
        var changes = await Rows(new NpgsqlCommand(
            """
            select c.id, c.account_id, m.name, c.what, c.was, c.became, c.at
            from membership_changes c join memberships m on m.account_id = c.account_id
            where c.seen_at is null order by c.id desc
            """, connection),
            row => new Change(row.GetInt64(0), row.GetGuid(1), row.GetString(2), row.GetString(3), row.GetString(4), row.GetString(5), row.GetFieldValue<DateTimeOffset>(6)), cancellationToken);
        var uses = (await Rows(new NpgsqlCommand("select code, name, used_at from membership_invitation_uses order by id", connection),
            row => (Code: row.GetString(0), Use: new Use(row.GetString(1), row.GetFieldValue<DateTimeOffset>(2))), cancellationToken)).ToLookup(use => use.Code, use => use.Use);
        var invitations = await Rows(new NpgsqlCommand(
            """
            select i.code, i.note, i.max_uses, i.made_at, to_char(i.expires_on, 'YYYY-MM-DD'), i.canceled_at is not null, i.expires_on < current_date, coalesce(m.name, '')
            from membership_invitations i left join memberships m on m.account_id = i.made_by order by i.made_at desc, i.code
            """, connection),
            row =>
            {
                var used = uses[row.GetString(0)].ToArray();
                var over = row.GetBoolean(5) ? "canceled" : used.Length >= row.GetInt32(2) ? "full" : row.GetBoolean(6) ? "expired" : "";
                return new Invitation(row.GetString(0), row.GetString(1), row.GetString(7), row.GetInt32(2), row.GetFieldValue<DateTimeOffset>(3), row.GetString(4), over, used);
            }, cancellationToken);
        return new Overview(asking, waiting, members, closed, changes, invitations);
    }

    /// <summary>Makes someone who is asking, or waiting on a code, a member with no code.</summary>
    public Task<bool> ConfirmAsync(Guid account, CancellationToken cancellationToken) =>
        Changed($"update memberships set {NowAMember} where account_id = $1 and state in ('asking', 'code')", cancellationToken, account);

    /// <summary>
    /// Makes a member of an account, whatever it has or hasn't asked for. The
    /// name and the email are the account's own. False for someone who already is one.
    /// </summary>
    public Task<bool> AddAsync(Guid account, string name, string email, CancellationToken cancellationToken) =>
        Changed(
            """
            insert into memberships (account_id, name, email, state, way, wrote, member_at) values ($1, $2, $3, 'member', 'added', '', now())
            on conflict (account_id) do update set
                name = excluded.name, email = excluded.email, state = 'member', way = 'added', wrote = '', note = '',
                code = null, code_to = '', code_expires_on = null, code_ready_at = null, code_tries = 0,
                member_at = now(), closed_at = null, invitation = ''
            where memberships.state <> 'member'
            """, cancellationToken, account, name, email);

    /// <summary>
    /// Makes a code for someone who is asking. One that goes by email, to the
    /// address given, can be entered at once; one for the desk, once it has been left there.
    /// </summary>
    public Task<bool> MakeCodeAsync(Guid account, string to, CancellationToken cancellationToken) =>
        Changed(
            $"""
            update memberships set state = 'code', code = $2, code_to = $3, code_tries = 0, code_expires_on = current_date + {DaysACodeLasts},
                   code_ready_at = case when way = 'email' then now() end
            where account_id = $1 and state = 'asking' and (way = 'desk') = ($3 = '')
            """, cancellationToken, account, RandomNumberGenerator.GetString(CodeLetters, 8), to);

    /// <summary>Notes that the envelope with someone's code is at the desk, which is when the code can be entered.</summary>
    public Task<bool> LeftAtDeskAsync(Guid account, CancellationToken cancellationToken) =>
        Changed("update memberships set code_ready_at = now() where account_id = $1 and state = 'code' and way = 'desk' and code_ready_at is null", cancellationToken, account);

    /// <summary>Closes a request: declined, or sent back because no email is shared for them.</summary>
    public Task<bool> CloseAsync(Guid account, string note, CancellationToken cancellationToken) =>
        Changed(
            """
            update memberships set state = 'closed', note = $2, closed_at = now(), code = null, code_to = '', code_expires_on = null, code_ready_at = null
            where account_id = $1 and state in ('asking', 'code')
            """, cancellationToken, account, note);

    /// <summary>Ends a membership, and keeps nothing of it: not their name, their email or their profile. The person keeps their account and what they wrote, and the links they passed on stop working.</summary>
    public async Task<bool> EndAsync(Guid account, CancellationToken cancellationToken)
    {
        if (!await Changed("delete from memberships where account_id = $1 and state = 'member'", cancellationToken, account))
        {
            return false;
        }
        await Changed("update membership_invitation_uses set account_id = null, name = '' where account_id = $1", cancellationToken, account);
        await Changed("update membership_invitations set canceled_at = now() where made_by = $1 and canceled_at is null", cancellationToken, account);
        return true;
    }

    public Task<bool> SeenAsync(long change, CancellationToken cancellationToken) =>
        Changed("update membership_changes set seen_at = now() where id = $1 and seen_at is null", cancellationToken, change);

    /// <summary>Forgets an account that has been deleted.</summary>
    public async Task ForgetAccountAsync(Guid account, CancellationToken cancellationToken)
    {
        await Changed("delete from memberships where account_id = $1", cancellationToken, account);
        // A use of an invitation still counts, with nothing left to say whose it was.
        await Changed("update membership_invitation_uses set account_id = null, name = '' where account_id = $1", cancellationToken, account);
        await Changed("delete from membership_invitation_tries where account_id = $1", cancellationToken, account);
        await Changed("update membership_invitations set made_by = null, canceled_at = coalesce(canceled_at, now()) where made_by = $1", cancellationToken, account);
    }

    private async Task<bool> Changed(string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = Command(database.CreateCommand(sql), values);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private static NpgsqlCommand Command(NpgsqlCommand command, params object[] values)
    {
        foreach (var value in values)
        {
            command.Parameters.AddWithValue(value);
        }
        return command;
    }

    private static async Task<object?> Scalar(NpgsqlConnection connection, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = Command(new NpgsqlCommand(sql, connection), values);
        return await command.ExecuteScalarAsync(cancellationToken);
    }

    private static async Task Run(NpgsqlConnection connection, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = Command(new NpgsqlCommand(sql, connection), values);
        await command.ExecuteNonQueryAsync(cancellationToken);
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
