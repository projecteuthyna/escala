using System.Security.Cryptography;
using Npgsql;

namespace Escala.Membership;

/// <summary>Where someone's membership stands, as they see it.</summary>
public sealed record Mine(string State, string? Way, string? Note, string? ExpiresOn, bool Welcomed);

/// <summary>What a member keeps about themselves: their name, and what the directory shows of them.</summary>
public sealed record Profile(Guid Id, string Name, bool Listed, string Unit, string Email, string Phone, string About, string SignedInWith);

/// <summary>A member as the directory lists them.</summary>
public sealed record Entry(Guid Id, string Name, string Unit, string Email, string Phone, string About, bool Mine);

public sealed record Asking(Guid Id, string Name, string Email, string Way, string Wrote, DateTimeOffset AskedAt);
public sealed record Waiting(Guid Id, string Name, string Email, string Way, string Wrote, string Code, string CodeTo, string ExpiresOn, DateTimeOffset? ReadyAt);
public sealed record Joined(Guid Id, string Name, string Email, DateTimeOffset MemberAt, bool Listed, string Unit);
public sealed record Closed(Guid Id, string Name, string Email, string Note, DateTimeOffset ClosedAt);

/// <summary>A name or a unit that a member changed, until whoever keeps the membership has seen it.</summary>
public sealed record Change(long Id, Guid Account, string Name, string What, string Was, string Became, DateTimeOffset At);

/// <summary>Everything whoever keeps the membership works from.</summary>
public sealed record Overview(Asking[] Asking, Waiting[] Waiting, Joined[] Members, Closed[] Closed, Change[] Changes);

public enum Entered { In, Wrong, Spent }

/// <summary>
/// Who is a member, and how they came to be one.
///
/// Someone asks, by email or for a code at the front desk, and writes who
/// they are. Whoever keeps the membership confirms them outright, or makes
/// them a code: sent to an address, or left in an envelope. Entering the code
/// makes them a member. A request can be closed, and a membership ended; the
/// person may ask again.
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
    public const int MostTries = 10;

    // Letters and digits that are not mistaken for one another when read off paper.
    private const string CodeLetters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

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
        var code = new string([.. written.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit)]);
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

    private const string NowAMember = "state = 'member', member_at = now(), code = null, code_to = '', code_expires_on = null, code_ready_at = null, code_tries = 0";

    /// <summary>What a member keeps about themselves, or null for an account that is not one.</summary>
    public async Task<Profile?> ProfileAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var command = Command(database.CreateCommand(
            "select name, listed, unit, shown_email, phone, about, email from memberships where account_id = $1 and state = 'member'"), account);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? new Profile(account, reader.GetString(0), reader.GetBoolean(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetString(6))
            : null;
    }

    /// <summary>
    /// Keeps what a member says about themselves. A changed name or unit is
    /// noted for whoever keeps the membership, and a changed name is the name
    /// their messages carry from then on. False for an account that is not a member.
    /// </summary>
    public async Task<bool> KeepProfileAsync(Guid account, string name, bool listed, string unit, string email, string phone, string about, CancellationToken cancellationToken)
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
            "update memberships set name = $2, listed = $3, unit = $4, shown_email = $5, phone = $6, about = $7, welcomed_at = coalesce(welcomed_at, now()) where account_id = $1",
            cancellationToken, account, name, listed, unit, email, phone, about);
        if (wasName != name)
        {
            await Run(connection, "insert into membership_changes (account_id, what, was, became) values ($1, 'name', $2, $3)", cancellationToken, account, wasName, name);
            await Run(connection, "update people set name = $2 where account_id = $1", cancellationToken, account, name);
        }
        if (wasUnit != unit)
        {
            await Run(connection, "insert into membership_changes (account_id, what, was, became) values ($1, 'unit', $2, $3)", cancellationToken, account, wasUnit, unit);
        }
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>The members who chose to be listed, by name.</summary>
    public async Task<Entry[]> DirectoryAsync(Guid me, CancellationToken cancellationToken)
    {
        await using var command = Command(database.CreateCommand(
            "select account_id, name, unit, shown_email, phone, about from memberships where state = 'member' and listed order by lower(name), account_id"));
        return await Rows(command, row => new Entry(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetString(3), row.GetString(4), row.GetString(5), row.GetGuid(0) == me), cancellationToken);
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
            "select account_id, name, email, member_at, listed, unit from memberships where state = 'member' order by lower(name), account_id", connection),
            row => new Joined(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetFieldValue<DateTimeOffset>(3), row.GetBoolean(4), row.GetString(5)), cancellationToken);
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
        return new Overview(asking, waiting, members, closed, changes);
    }

    /// <summary>Makes someone who is asking, or waiting on a code, a member with no code.</summary>
    public Task<bool> ConfirmAsync(Guid account, CancellationToken cancellationToken) =>
        Changed($"update memberships set {NowAMember} where account_id = $1 and state in ('asking', 'code')", cancellationToken, account);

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

    /// <summary>Ends a membership. The person keeps their account and may ask again.</summary>
    public Task<bool> EndAsync(Guid account, CancellationToken cancellationToken) =>
        Changed("update memberships set state = 'closed', note = 'ended', closed_at = now(), listed = false where account_id = $1 and state = 'member'", cancellationToken, account);

    public Task<bool> SeenAsync(long change, CancellationToken cancellationToken) =>
        Changed("update membership_changes set seen_at = now() where id = $1 and seen_at is null", cancellationToken, change);

    /// <summary>Forgets an account that has been deleted.</summary>
    public Task ForgetAccountAsync(Guid account, CancellationToken cancellationToken) =>
        Changed("delete from memberships where account_id = $1", cancellationToken, account);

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
