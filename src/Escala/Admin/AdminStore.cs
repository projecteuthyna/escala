using Npgsql;

namespace Escala.Admin;

/// <summary>
/// What the app keeps of an account's membership. State is "asking", "code",
/// "member" or "closed". Way is how they came in or asked to: "email", "desk",
/// "invitation" or "added". Invitation is the code they used and InvitedBy the
/// member who passed it on, where one did.
/// </summary>
public sealed record KeptMembership(Guid Id, string Name, string Email, string State, string Way, string Unit, DateTimeOffset AskedAt, DateTimeOffset? MemberAt, DateTimeOffset? ClosedAt, string Note, string Invitation, string InvitedBy);

/// <summary>What waits for an admin: requests with nothing done about them, codes out, and changed names or units not yet seen.</summary>
public sealed record Pending(long Asking, long Waiting, long Changes);

/// <summary>The app's own part of what the admin pages show.</summary>
public sealed class AdminStore(NpgsqlDataSource database)
{
    /// <summary>What is kept of every account that has a membership or asked for one, or of the one account named.</summary>
    public Task<KeptMembership[]> MembershipsAsync(Guid? account, CancellationToken cancellationToken) => Rows(
        """
        select m.account_id, m.name, m.email, m.state, m.way, m.unit, m.asked_at, m.member_at, m.closed_at, m.note, m.invitation, coalesce(b.name, '')
        from memberships m
        left join membership_invitations i on i.code = m.invitation
        left join memberships b on b.account_id = i.made_by
        where $1::uuid is null or m.account_id = $1
        """,
        row => new KeptMembership(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetString(3), row.GetString(4), row.GetString(5), row.GetFieldValue<DateTimeOffset>(6),
            row.IsDBNull(7) ? null : row.GetFieldValue<DateTimeOffset>(7), row.IsDBNull(8) ? null : row.GetFieldValue<DateTimeOffset>(8), row.GetString(9), row.GetString(10), row.GetString(11)),
        cancellationToken, account);

    public async Task<Pending> PendingAsync(CancellationToken cancellationToken) => (await Rows(
        """
        select (select count(*) from memberships where state = 'asking'), (select count(*) from memberships where state = 'code'),
               (select count(*) from membership_changes where seen_at is null)
        """,
        row => new Pending(row.GetInt64(0), row.GetInt64(1), row.GetInt64(2)), cancellationToken))[0];

    /// <summary>The accounts that wrote something in Messages since then. Only who, and nothing of what or where.</summary>
    public Task<Guid[]> WroteSinceAsync(DateTimeOffset since, CancellationToken cancellationToken) =>
        Rows("select distinct author from messages where kind = 'said' and at > $1", row => row.GetGuid(0), cancellationToken, since);

    private async Task<T[]> Rows<T>(string sql, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken, params object?[] values)
    {
        await using var command = database.CreateCommand(sql);
        foreach (var value in values)
        {
            command.Parameters.AddWithValue(value ?? DBNull.Value);
        }
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<T>();
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(read(reader));
        }
        return [.. rows];
    }
}
