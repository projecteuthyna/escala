using System.Net;
using System.Net.Http.Json;
using Escala.Accounts;
using Escala.Membership;
using Escala.Messages;
using Escala.Storage;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Escala.Tests;

/// <summary>
/// What an account may do is what it has been given, wherever it is asked, and
/// who can be found is a matter of their profile. The people are made up. Runs
/// against a real Postgres when ESCALA_TEST_POSTGRES names one, as the build does.
/// </summary>
public sealed class AccountTests(MessageTests.Factory factory) : IClassFixture<MessageTests.Factory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(MessageTests.Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    private MembershipStore Members => factory.Services.GetRequiredService<MembershipStore>();
    private AccountStore Accounts => factory.Services.GetRequiredService<AccountStore>();

    private HttpClient Browser(Guid id, string name = "Whoever")
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(MessageTests.NamedSession.Header, $"{id}|{name}|resident");
        return client;
    }

    private static string Named(string name) => $"{name} {Guid.NewGuid():N}"[..(name.Length + 9)];

    private async Task<Guid> Member(string name, bool confirmed)
    {
        var id = Guid.NewGuid();
        Assert.True(await Members.AddAsync(id, name, "someone@example.com", null, Ct));
        if (confirmed)
        {
            Assert.True(await Members.KeepProfileAsync(id, name, "", "", "", "", Ct));
        }
        return id;
    }

    private async Task<FoundPerson[]> Find(Guid me, string name) =>
        (await Browser(me).GetFromJsonAsync<Found>($"/api/messages/find?q={Uri.EscapeDataString(name)}", Ct))!.People;

    private async Task<long> Count(string sql, Guid account)
    {
        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        command.Parameters.AddWithValue(account);
        return (long)(await command.ExecuteScalarAsync(Ct))!;
    }

    [Fact]
    public async Task A_member_is_found_once_they_have_confirmed_how_they_appear_and_not_by_visiting()
    {
        NeedsPostgres();
        var (graceName, adaName) = (Named("Grace"), Named("Ada"));
        var grace = await Member(graceName, confirmed: true);
        var ada = await Member(adaName, confirmed: false);

        // What every page asks for, for someone who hasn't said who they are yet.
        Assert.Equal(HttpStatusCode.OK, (await Browser(ada).GetAsync("/api/messages/unread", Ct)).StatusCode);
        Assert.Empty(await Find(grace, adaName));

        // They need not have opened Messages.
        Assert.True(await Members.KeepProfileAsync(ada, adaName, "1204", "", "", "", Ct));
        Assert.Equal(new FoundPerson(ada, adaName, "1204"), Assert.Single(await Find(grace, adaName)));
    }

    [Fact]
    public async Task What_members_have_goes_with_the_capability_at_once()
    {
        NeedsPostgres();
        string[] theirs = ["/api/messages", "/api/governance/archive", "/api/membership/profile"];
        var id = Guid.NewGuid();
        async Task All(HttpStatusCode expected)
        {
            foreach (var path in theirs)
            {
                Assert.Equal(expected, (await Browser(id).GetAsync(path, Ct)).StatusCode);
            }
        }

        await All(HttpStatusCode.NotFound);
        await Members.AskAsync(id, "Ada", "ada@example.com", MembershipStore.ByEmail, "Ada, 0000", Ct);
        Assert.Empty((await Accounts.FindAsync(id, Ct))!.Capabilities);
        await All(HttpStatusCode.NotFound);

        var admin = Guid.NewGuid();
        Assert.True(await Members.ConfirmAsync(id, admin, Ct));
        Assert.Equal([Capabilities.Member], (await Accounts.FindAsync(id, Ct))!.Capabilities);
        Assert.Equal(1, await Count("select count(*) from account_capabilities where given_by = $1", admin));
        await All(HttpStatusCode.OK);

        Assert.True(await Members.EndAsync(id, Ct));
        await All(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Ending_a_membership_keeps_only_the_name_on_what_they_wrote()
    {
        NeedsPostgres();
        var quiet = await Member(Named("Linus"), confirmed: true);
        var ada = await Member(Named("Ada"), confirmed: true);
        var grace = await Member(Named("Grace"), confirmed: true);
        var messages = factory.Services.GetRequiredService<MessageStore>();
        var talk = (await messages.DirectAsync(ada, grace, Ct))!.Value;
        await messages.SayAsync(ada, talk, "Hello.", Ct);

        await Members.EndAsync(quiet, Ct);
        await Members.EndAsync(ada, Ct);

        Assert.Null(await Accounts.FindAsync(quiet, Ct));
        var kept = (await Accounts.FindAsync(ada, Ct))!;
        Assert.Equal(kept.Name, (await messages.ReadAsync(grace, talk, 0, Ct))!.With!.Name);
        Assert.Equal(1, await Count("select count(*) from accounts where account_id = $1 and email = ''", ada));
        Assert.Equal(0, await Count("select count(*) from profiles where account_id = $1", ada));
        Assert.Equal(0, await Count("select count(*) from membership_requests where account_id = $1", ada));
    }

    [Fact]
    public async Task What_was_kept_before_there_were_capabilities_is_carried_over()
    {
        NeedsPostgres();
        // A database of its own, stopped at the change before.
        const int before = 13;
        var name = $"escala_{Guid.NewGuid():N}";
        await using var server = NpgsqlDataSource.Create(MessageTests.Factory.Postgres!);
        await using (var create = server.CreateCommand($"create database {name}")) await create.ExecuteNonQueryAsync(Ct);
        try
        {
            await using var database = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(MessageTests.Factory.Postgres) { Database = name, Pooling = false }.ConnectionString);
            await Database.PrepareAsync(database, before, Ct);
            var (ada, grace, linus, joan) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            async Task Run(string sql)
            {
                await using var command = database.CreateCommand(sql);
                await command.ExecuteNonQueryAsync(Ct);
            }
            // Ada is in and has said who she is; Grace was added and has never come; Linus is asking; Joan's membership was ended, and she wrote something.
            await Run($"""
                insert into memberships (account_id, name, email, state, way, wrote, member_at, welcomed_at, unit, shown_email, phone, about) values
                    ('{ada}', 'Ada', 'ada@example.com', 'member', 'invitation', '', '2026-12-01', '2026-12-02', '1204', 'hi@example.com', '555-0100', 'Kites'),
                    ('{grace}', 'Grace', 'grace@example.com', 'member', 'added', '', '2026-12-03', null, '', '', '', '');
                insert into memberships (account_id, name, email, state, way, wrote) values ('{linus}', 'Linus', 'linus@example.com', 'asking', 'desk', 'Linus, 0000');
                insert into people (account_id, name) values ('{ada}', 'Ada'), ('{joan}', 'Joan');
                insert into membership_changes (account_id, what, was, became) values ('{ada}', 'unit', '', '1204');
                with room as (insert into conversations (kind, name, created_by) values ('room', 'Kites', '{joan}') returning id)
                insert into messages (conversation, kind, author, body) select id, 'said', '{joan}', 'Hello.' from room;
                """);

            await Database.PrepareAsync(database, Ct);

            var accounts = new AccountStore(database);
            var members = new MembershipStore(database);
            Assert.Equal([Capabilities.Member], (await accounts.FindAsync(ada, Ct))!.Capabilities);
            Assert.Equal([Capabilities.Member], (await accounts.FindAsync(grace, Ct))!.Capabilities);
            Assert.Empty((await accounts.FindAsync(linus, Ct))!.Capabilities);
            Assert.Equal("Joan", (await accounts.FindAsync(joan, Ct))!.Name);
            Assert.Equal(new Profile(ada, "Ada", "1204", "hi@example.com", "555-0100", "Kites", "ada@example.com"), await members.ProfileAsync(ada, Ct));
            Assert.Equal((true, false), ((await members.MineAsync(ada, Ct)).Welcomed, (await members.MineAsync(grace, Ct)).Welcomed));
            Assert.Equal(("asking", "none"), ((await members.MineAsync(linus, Ct)).State, (await members.MineAsync(joan, Ct)).State));
            var overview = await members.OverviewAsync(Ct);
            Assert.Equal([ada, grace], overview.Members.Select(m => m.Id));
            Assert.Equal(new DateOnly(2026, 12, 1), DateOnly.FromDateTime(overview.Members[0].MemberAt.UtcDateTime));
            Assert.Equal(ada, Assert.Single(overview.Changes).Account);
            Assert.Equal(ada, Assert.Single((await new MessageStore(database).FindAsync(grace, "", true, Ct)).People).Id);
        }
        finally
        {
            await using var drop = server.CreateCommand($"drop database {name} with (force)");
            await drop.ExecuteNonQueryAsync(Ct);
        }
    }
}
