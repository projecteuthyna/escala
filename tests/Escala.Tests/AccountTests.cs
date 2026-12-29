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
/// whether they are in Messages is what they have chosen. The people are made up. Runs
/// against a real Postgres when ESCALA_TEST_POSTGRES names one, as the build does.
/// </summary>
public sealed class AccountTests(MessageTests.Factory factory) : IClassFixture<MessageTests.Factory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(MessageTests.Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    private MembershipStore Members => factory.Services.GetRequiredService<MembershipStore>();
    private MessageStore Messages => factory.Services.GetRequiredService<MessageStore>();
    private AccountStore Accounts => factory.Services.GetRequiredService<AccountStore>();

    private HttpClient Browser(Guid id, string name = "Whoever")
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(MessageTests.NamedSession.Header, $"{id}|{name}|resident");
        return client;
    }

    private static string Named(string name) => $"{name} {Guid.NewGuid():N}"[..(name.Length + 9)];

    private async Task<Guid> Member(string name, bool messages)
    {
        var id = Guid.NewGuid();
        Assert.True(await Members.AddAsync(id, name, "someone@example.com", null, Ct));
        if (messages)
        {
            Assert.True(await Messages.TurnAsync(id, true, Ct));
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
    public async Task A_member_is_found_once_they_turn_Messages_on_and_not_by_visiting_or_filling_in_a_profile()
    {
        NeedsPostgres();
        var (graceName, adaName) = (Named("Grace"), Named("Ada"));
        var grace = await Member(graceName, messages: true);
        var ada = await Member(adaName, messages: false);

        // To someone who hasn't turned it on there is nothing in Messages, and to everyone in it there is nobody by that name.
        foreach (var path in new[] { "", "/unread", "/find?all=true", "/events", $"/people/{grace}" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Browser(ada).GetAsync($"/api/messages{path}", Ct)).StatusCode);
        }
        Assert.True(await Members.KeepProfileAsync(ada, adaName, "1204", "", "", "", Ct));
        Assert.Empty(await Find(grace, adaName));
        Assert.Null(await Messages.CardAsync(grace, ada, Ct));
        Assert.Null(await Messages.DirectAsync(grace, ada, Ct));

        Assert.Equal(HttpStatusCode.BadRequest, (await Browser(ada).PostAsJsonAsync("/api/membership/messages", new { }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Browser(ada).PostAsJsonAsync("/api/membership/messages", new { on = true }, Ct)).StatusCode);
        Assert.Equal(new FoundPerson(ada, adaName, "1204"), Assert.Single(await Find(grace, adaName)));
        Assert.NotNull(await Messages.CardAsync(grace, ada, Ct));
    }

    [Fact]
    public async Task Turning_Messages_off_takes_someone_out_of_sight_and_turning_it_on_puts_them_back()
    {
        NeedsPostgres();
        var ada = await Member(Named("Ada"), messages: true);
        var grace = await Member(Named("Grace"), messages: true);
        var linus = await Member(Named("Linus"), messages: true);
        var talk = (await Messages.DirectAsync(ada, grace, Ct))!.Value;
        await Messages.SayAsync(ada, talk, "Hello.", Ct);
        var room = await Messages.StartRoomAsync(grace, Named("Kites"), "", true, [], Ct);
        foreach (var person in new[] { ada, linus })
        {
            await Messages.JoinAsync(person, room, Ct);
        }
        await Messages.SayAsync(ada, room, "Windy today.", Ct);
        await Messages.SayAsync(grace, room, "It is.", Ct);
        Assert.Equal(1, await Messages.WaitingNoticesAsync(ada, Ct));

        async Task<(long Listed, int Shown, long Page, long Found)> People()
        {
            var listed = (await Messages.ListAsync(new Person(grace, "Grace"), Ct)).Conversations.Single(c => c.Id == room).People;
            var shown = (await Messages.ReadAsync(grace, room, 0, Ct))!.People.Length;
            var page = (await Messages.RoomAsync(linus, room, Ct))!;
            Assert.Equal(page.Count, page.People.Length);
            var other = await Member(Named("Joan"), messages: true);
            return (listed, shown, page.Count, (await Messages.FindAsync(other, "", true, Ct)).Rooms.Single(r => r.Id == room).People);
        }
        Assert.Equal((3L, 3, 3L, 3L), await People());

        Assert.True(await Messages.TurnAsync(ada, false, Ct));
        Assert.Equal((2L, 2, 2L, 2L), await People());
        Assert.Equal(0, await Messages.WaitingNoticesAsync(ada, Ct));
        Assert.DoesNotContain(ada, await Messages.MembersOfAsync(room, Ct));

        // What she wrote is still there, under her name, and nobody can answer her or ask her in.
        Assert.Contains((await Messages.ReadAsync(grace, room, 0, Ct))!.Messages, m => m.By == ada && m.Text == "Windy today.");
        var read = (await Messages.ReadAsync(grace, talk, 0, Ct))!;
        Assert.Equal((ada, true, "Hello."), (read.With!.Id, read.Away, Assert.Single(read.Messages).Text));
        Assert.Null(await Messages.SayAsync(grace, talk, "Are you there?", Ct));
        var another = await Messages.StartRoomAsync(grace, Named("Boats"), "", false, [ada], Ct);
        Assert.NotNull(await Messages.SayAsync(grace, room, "Still windy.", Ct));
        Assert.Equal(0, await Messages.WaitingNoticesAsync(ada, Ct));

        Assert.True(await Messages.TurnAsync(ada, true, Ct));
        Assert.Equal((3L, 3, 3L, 3L), await People());
        var back = await Messages.ListAsync(new Person(ada, "Ada"), Ct);
        Assert.Equal(new[] { room, talk }.Order(), back.Conversations.Select(c => c.Id).Order());
        Assert.DoesNotContain(back.Invitations, i => i.Id == another);
        Assert.False((await Messages.ReadAsync(grace, talk, 0, Ct))!.Away);
        Assert.NotNull(await Messages.SayAsync(grace, talk, "There you are.", Ct));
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
        Assert.False(await Messages.TurnAsync(id, true, Ct));
        await Members.AskAsync(id, "Ada", "ada@example.com", MembershipStore.ByEmail, "Ada, 0000", Ct);
        Assert.Empty((await Accounts.FindAsync(id, Ct))!.Capabilities);
        await All(HttpStatusCode.NotFound);

        var admin = Guid.NewGuid();
        Assert.True(await Members.ConfirmAsync(id, admin, Ct));
        Assert.Equal([Capabilities.Member], (await Accounts.FindAsync(id, Ct))!.Capabilities);
        Assert.Equal(1, await Count("select count(*) from account_capabilities where given_by = $1", admin));
        // Messages is theirs to turn on, and the rest is there at once.
        Assert.Equal(HttpStatusCode.NotFound, (await Browser(id).GetAsync("/api/messages", Ct)).StatusCode);
        Assert.True(await Messages.TurnAsync(id, true, Ct));
        await All(HttpStatusCode.OK);

        Assert.True(await Members.EndAsync(id, Ct));
        await All(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Ending_a_membership_keeps_only_the_name_on_what_they_wrote()
    {
        NeedsPostgres();
        var quiet = await Member(Named("Linus"), messages: true);
        var ada = await Member(Named("Ada"), messages: true);
        var grace = await Member(Named("Grace"), messages: true);
        var talk = (await Messages.DirectAsync(ada, grace, Ct))!.Value;
        await Messages.SayAsync(ada, talk, "Hello.", Ct);

        await Members.EndAsync(quiet, Ct);
        await Members.EndAsync(ada, Ct);

        Assert.Null(await Accounts.FindAsync(quiet, Ct));
        var kept = (await Accounts.FindAsync(ada, Ct))!;
        Assert.Equal(kept.Name, (await Messages.ReadAsync(grace, talk, 0, Ct))!.With!.Name);
        Assert.Equal(1, await Count("select count(*) from accounts where account_id = $1 and email = ''", ada));
        Assert.Equal(0, await Count("select count(*) from profiles where account_id = $1", ada));
        Assert.Equal(0, await Count("select count(*) from account_settings where account_id = $1", ada));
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
                insert into membership_invitations (code, max_uses, expires_on, made_by) values ('ADASLINK', 1, '2026-12-05', '{ada}'), ('KEEPERS2', 1, '2026-12-05', null);
                insert into membership_invitation_uses (code, name) values ('ADASLINK', 'Grace');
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
            Assert.Equal(("asking", "none"), ((await members.MineAsync(linus, Ct)).State, (await members.MineAsync(joan, Ct)).State));
            var overview = await members.OverviewAsync(Ct);
            Assert.Equal([ada, grace], overview.Members.Select(m => m.Id));
            Assert.Equal(new DateOnly(2026, 12, 1), DateOnly.FromDateTime(overview.Members[0].MemberAt.UtcDateTime));
            Assert.Equal(ada, Assert.Single(overview.Changes).Account);
            // The link Ada passes on has no end now, and doesn't start saying it is hers. One an admin made keeps its own.
            Assert.Equal(new Standing(true, ""), await members.InvitationStandsAsync("ADASLINK", Ct));
            Assert.Equal(new SignUpLink("ADASLINK", "Ada", false, 1), await members.SignUpLinkAsync(ada, false, Ct));
            Assert.Equal(new Standing(false, ""), await members.InvitationStandsAsync("KEEPERS2", Ct));
            // Nobody has turned Messages on yet, whatever they said of themselves before, and turning it on is all it takes.
            var messages = new MessageStore(database);
            Assert.False((await accounts.FindAsync(ada, Ct))!.Messages);
            Assert.Empty((await messages.FindAsync(grace, "", true, Ct)).People);
            Assert.True(await messages.TurnAsync(ada, true, Ct));
            Assert.Equal(new FoundPerson(ada, "Ada", "1204"), Assert.Single((await messages.FindAsync(grace, "", true, Ct)).People));
        }
        finally
        {
            await using var drop = server.CreateCommand($"drop database {name} with (force)");
            await drop.ExecuteNonQueryAsync(Ct);
        }
    }
}
