using Escala.Accounts;
using Npgsql;

namespace Escala.Admin;

/// <summary>
/// What the app keeps of an account's membership. State is "asking", "code",
/// "member" or "closed". Way is how they came in or asked to: "email", "desk",
/// "invitation" or "added". Invitation is the code they used and InvitedBy the
/// member who passed it on, where one did. Messages is whether they have it on.
/// </summary>
public sealed record KeptMembership(Guid Id, string Name, string Email, string State, string Way, string Unit, DateTimeOffset AskedAt, DateTimeOffset? MemberAt, DateTimeOffset? ClosedAt, string Note, string Invitation, string InvitedBy, bool Messages);

/// <summary>What waits for an admin: requests with nothing done about them, codes out, changed names or units not yet seen, and reported messages nobody has looked at.</summary>
public sealed record Pending(long Asking, long Waiting, long Changes, long Reports);

/// <summary>A message someone in its conversation asked us to look at. Room is null for a private one.</summary>
public sealed record Reported(long Message, string Text, DateTimeOffset At, Guid By, string ByName, string? Room, string[] ReportedBy, DateTimeOffset ReportedAt);

/// <summary>A member's link that brought in more people in one day than neighbors usually would: whose it is, and the most it brought in a day.</summary>
public sealed record BusyLink(string By, long Joined);

/// <summary>The app's own part of what the admin pages show.</summary>
public sealed class AdminStore(NpgsqlDataSource database)
{
    /// <summary>What is kept of every account that has a membership or asked for one, or of the one account named.</summary>
    public Task<KeptMembership[]> MembershipsAsync(Guid? account, CancellationToken cancellationToken) => Rows(
        $"""
        select a.account_id, a.name, a.email, case when c.given_at is null then r.state else 'member' end, coalesce(r.way, 'added'), coalesce(p.unit, ''),
               coalesce(r.asked_at, c.given_at), c.given_at, r.closed_at, coalesce(r.note, ''), coalesce(r.invitation, ''), coalesce(b.name, ''),
               {AccountStore.InMessages("a.account_id")}
        from accounts a
        left join account_capabilities c on c.account_id = a.account_id and c.capability = '{Capabilities.Member}'
        left join membership_requests r on r.account_id = a.account_id
        left join profiles p on p.account_id = a.account_id
        left join membership_invitations i on i.code = r.invitation
        left join accounts b on b.account_id = i.made_by and {AccountStore.Holds("b.account_id", Capabilities.Member)}
        where ($1::uuid is null or a.account_id = $1) and (c.given_at is not null or r.state in ('asking', 'code', 'closed'))
        """,
        row => new KeptMembership(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetString(3), row.GetString(4), row.GetString(5), row.GetFieldValue<DateTimeOffset>(6),
            row.IsDBNull(7) ? null : row.GetFieldValue<DateTimeOffset>(7), row.IsDBNull(8) ? null : row.GetFieldValue<DateTimeOffset>(8), row.GetString(9), row.GetString(10), row.GetString(11), row.GetBoolean(12)),
        cancellationToken, account);

    public async Task<Pending> PendingAsync(CancellationToken cancellationToken) => (await Rows(
        """
        select (select count(*) from membership_requests where state = 'asking'), (select count(*) from membership_requests where state = 'code'),
               (select count(*) from membership_changes where seen_at is null), (select count(distinct message) from reports where done_at is null)
        """,
        row => new Pending(row.GetInt64(0), row.GetInt64(1), row.GetInt64(2), row.GetInt64(3)), cancellationToken))[0];

    /// <summary>The reported messages still to be looked at, the first reported first. Only what was reported, and nothing said around it.</summary>
    public Task<Reported[]> ReportsAsync(CancellationToken cancellationToken) => Rows(
        """
        select x.id, x.body, x.at, x.author, a.name, case when c.kind = 'room' then c.name end, array_agg(b.name order by r.at), min(r.at)
        from reports r join messages x on x.id = r.message join accounts a on a.account_id = x.author
        join conversations c on c.id = x.conversation join accounts b on b.account_id = r.account_id
        where r.done_at is null group by x.id, a.name, c.kind, c.name order by min(r.at)
        """,
        row => new Reported(row.GetInt64(0), row.GetString(1), row.GetFieldValue<DateTimeOffset>(2), row.GetGuid(3), row.GetString(4),
            row.IsDBNull(5) ? null : row.GetString(5), row.GetFieldValue<string[]>(6), row.GetFieldValue<DateTimeOffset>(7)), cancellationToken);

    /// <summary>Leaves a reported message as it is. False where nothing was waiting on it.</summary>
    public async Task<bool> KeepReportedAsync(long message, CancellationToken cancellationToken) =>
        (await Rows("update reports set done_at = now() where message = $1 and done_at is null returning 1", row => row.GetInt32(0), cancellationToken, message)).Length > 0;

    /// <summary>How many people a member's link can bring in within a day before an admin hears of it.</summary>
    public const int UsualInADay = 10;

    /// <summary>The members' links still in use that brought in more than that within a day, in the last week.</summary>
    public Task<BusyLink[]> BusyLinksAsync(CancellationToken cancellationToken) => Rows(
        """
        select coalesce(a.name, ''), max(d.joined) from membership_invitations i
        join lateral (
            select count(*) over (order by u.used_at range between interval '1 day' preceding and current row) as joined, u.used_at
            from membership_invitation_uses u where u.code = i.code
        ) d on d.used_at > now() - interval '7 days' and d.joined > $1
        left join accounts a on a.account_id = i.made_by
        where i.made_by is not null and i.canceled_at is null
        group by i.code, a.name order by 2 desc, 1
        """,
        row => new BusyLink(row.GetString(0), row.GetInt64(1)), cancellationToken, UsualInADay);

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
