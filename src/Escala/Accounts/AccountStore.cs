using Npgsql;

namespace Escala.Accounts;

/// <summary>What an account may be given beyond signing in. Each is a word in `account_capabilities`; what it allows is said in <see cref="Access"/>.</summary>
public static class Capabilities
{
    /// <summary>Someone who has been let in: what the people inside have.</summary>
    public const string Member = "member";
}

/// <summary>An account as the app keeps it: the name it goes by, what it has been given, and whether the person has turned Messages on.</summary>
public sealed record AccountStanding(Guid Id, string Name, IReadOnlySet<string> Capabilities, bool Messages);

/// <summary>
/// The accounts the app knows, what each may do, and what each has chosen. This
/// is the one place the app keeps who may do what as someone who uses the site.
/// A capability is given to someone; a setting is theirs to change. Who runs
/// the site is a role in the tenant, and is not kept here.
/// </summary>
public sealed class AccountStore(NpgsqlDataSource database)
{
    /// <summary>In a query, whether the account in a column has been given a capability.</summary>
    public static string Holds(string account, string capability) =>
        $"exists (select 1 from account_capabilities held where held.account_id = {account} and held.capability = '{capability}')";

    /// <summary>
    /// In a query, whether the account in a column is in Messages: a member who
    /// has turned it on. Only someone who is can be found, seen in a room or written to.
    /// </summary>
    public static string InMessages(string account) =>
        $"({Holds(account, Capabilities.Member)} and exists (select 1 from account_settings chosen where chosen.account_id = {account} and chosen.messages))";

    /// <summary>What the app keeps of an account, or null for one it does not know.</summary>
    public async Task<AccountStanding?> FindAsync(Guid account, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(
            """
            select a.name, array(select capability from account_capabilities c where c.account_id = a.account_id), coalesce(s.messages, false)
            from accounts a left join account_settings s on s.account_id = a.account_id where a.account_id = $1
            """);
        command.Parameters.AddWithValue(account);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? new AccountStanding(account, reader.GetString(0), reader.GetFieldValue<string[]>(1).ToHashSet(), reader.GetBoolean(2))
            : null;
    }

    /// <summary>
    /// Gives an account a capability. False for one that has it already. By is
    /// the admin who gave it, and null where an invitation or a code did.
    /// </summary>
    internal static async Task<bool> GiveAsync(NpgsqlConnection connection, Guid account, string capability, Guid? by, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            "insert into account_capabilities (account_id, capability, given_by) values ($1, $2, $3) on conflict do nothing", connection);
        command.Parameters.AddWithValue(account);
        command.Parameters.AddWithValue(capability);
        command.Parameters.Add(new NpgsqlParameter { Value = (object?)by ?? DBNull.Value, NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Uuid });
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
}
