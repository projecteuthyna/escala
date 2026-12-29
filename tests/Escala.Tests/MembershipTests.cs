using System.Net;
using System.Net.Http.Json;
using Escala.Admin;
using Escala.Membership;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Escala.Tests;

/// <summary>
/// Becoming a member, and what a member keeps about themselves, as the pages
/// ask for them. The people are made up, and each test has its own. Runs
/// against a real Postgres when ESCALA_TEST_POSTGRES names one, as the build does.
/// </summary>
public sealed class MembershipTests(MessageTests.Factory factory) : IClassFixture<MessageTests.Factory>
{
    /// <summary>Someone made up for one test, and their browser. An admin keeps the membership; anyone signed in may ask.</summary>
    private sealed class Neighbor(MessageTests.Factory factory, string name, bool admin = true)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public string Name { get; } = $"{name} {Guid.NewGuid():N}"[..(name.Length + 9)];

        public HttpClient Browser
        {
            get
            {
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
                client.DefaultRequestHeaders.Add(MessageTests.NamedSession.Header, $"{Id}|{Name}|{(admin ? "admin" : "resident")}");
                return client;
            }
        }

        public async Task<T> Get<T>(string path) => (await Browser.GetFromJsonAsync<T>($"/api/membership{path}", Ct))!;
        public async Task<HttpStatusCode> Status(string path) => (await Browser.GetAsync($"/api/membership{path}", Ct)).StatusCode;
        public async Task<HttpStatusCode> Post(string path, object? body = null) => (await Browser.PostAsJsonAsync($"/api/membership{path}", body ?? new { }, Ct)).StatusCode;

        public Task<Mine> Mine() => Get<Mine>("");
        public Task<HttpStatusCode> Invited(string code) => Post("/invitation", new { code });
        public async Task<string> Invite(int max, string note = "") =>
            (await (await Browser.PostAsJsonAsync("/api/membership/kept/invitations", new { max, note }, Ct)).Content.ReadFromJsonAsync<Made>(Ct))!.Code;
        public Task<HttpStatusCode> Ask(string way) => Post("/ask", new { way, wrote = $"{Name}, 0000" });
        public Task<Overview> Kept() => Get<Overview>("/kept");
        public Task<HttpStatusCode> Keep(string name, string unit = "", string email = "", string phone = "", string about = "") =>
            Post("/profile", new { name, unit, email, phone, about });
        public Task<HttpStatusCode> TurnMessages(bool on) => Post("/messages", new { on });
    }

    private sealed record Me(string Name, bool Member, bool Messages, bool Admin);
    private sealed record Made(string Code);
    private sealed record Stands(string Standing, string? By);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Neighbor Someone(string name, bool admin = true) => new(factory, name, admin);

    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(MessageTests.Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    [Fact]
    public async Task Anyone_signed_in_may_ask_and_only_an_admin_keeps_the_membership()
    {
        NeedsPostgres();
        var resident = Someone("Grace", admin: false);

        Assert.Equal("none", (await resident.Mine()).State);
        Assert.Equal(HttpStatusCode.NoContent, await resident.Ask("desk"));
        Assert.Equal(HttpStatusCode.NotFound, await resident.Status("/kept"));
        Assert.Equal(HttpStatusCode.NotFound, await resident.Post($"/kept/{resident.Id}/confirm"));
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync("/api/membership", Ct)).StatusCode);
        var me = (await resident.Browser.GetFromJsonAsync<Me>("/api/me", Ct))!;
        Assert.False(me.Admin || me.Member || me.Messages);
        Assert.Equal(HttpStatusCode.NotFound, await resident.TurnMessages(true));
    }

    [Fact]
    public async Task Someone_whose_address_is_known_is_confirmed_with_no_code()
    {
        NeedsPostgres();
        var (ada, keeper) = (Someone("Ada"), Someone("Keeper"));
        Assert.Equal("none", (await ada.Mine()).State);
        Assert.Equal(HttpStatusCode.NotFound, (await ada.Browser.GetAsync("/api/messages/find?all=true", Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, await ada.Ask("email"));
        var mine = await ada.Mine();
        Assert.Equal(("asking", "email"), (mine.State, mine.Way));
        var asked = Assert.Single((await keeper.Kept()).Asking, a => a.Id == ada.Id);
        Assert.Equal(($"{ada.Name}, 0000", "email"), (asked.Wrote, asked.Way));

        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/{ada.Id}/confirm"));
        mine = await ada.Mine();
        Assert.Equal("member", mine.State);
        var me = (await ada.Browser.GetFromJsonAsync<Me>("/api/me", Ct))!;
        Assert.Equal((true, false), (me.Member, me.Messages));
        await ada.TurnMessages(true);
        Assert.True((await ada.Browser.GetFromJsonAsync<Me>("/api/me", Ct))!.Messages);
        Assert.Equal(HttpStatusCode.Conflict, await ada.Ask("desk"));
    }

    [Fact]
    public async Task A_code_sent_to_an_address_makes_a_member_of_whoever_enters_it()
    {
        NeedsPostgres();
        var (ada, keeper) = (Someone("Ada"), Someone("Keeper"));
        await ada.Ask("email");

        // A code by email needs the address it goes to.
        Assert.Equal(HttpStatusCode.NotFound, await keeper.Post($"/kept/{ada.Id}/code", new { to = "" }));
        Assert.Equal(HttpStatusCode.BadRequest, await keeper.Post($"/kept/{ada.Id}/code", new { to = "not an address" }));
        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/{ada.Id}/code", new { to = "ada@example.com" }));
        var waiting = Assert.Single((await keeper.Kept()).Waiting, w => w.Id == ada.Id);
        Assert.Equal("ada@example.com", waiting.CodeTo);
        Assert.Equal("code", (await ada.Mine()).State);

        Assert.Equal(HttpStatusCode.BadRequest, await ada.Post("/code", new { code = "WRONG123" }));
        // Typed as people type: in lower case, with a space in the middle.
        Assert.Equal(HttpStatusCode.NoContent, await ada.Post("/code", new { code = $"{waiting.Code[..4].ToLowerInvariant()} {waiting.Code[4..]}" }));
        Assert.Equal("member", (await ada.Mine()).State);
        Assert.Equal(HttpStatusCode.Gone, await ada.Post("/code", new { code = waiting.Code }));
    }

    [Fact]
    public async Task A_code_for_the_desk_waits_until_the_envelope_is_left()
    {
        NeedsPostgres();
        var (ada, keeper) = (Someone("Ada"), Someone("Keeper"));
        await ada.Ask("desk");

        Assert.Equal(HttpStatusCode.NotFound, await keeper.Post($"/kept/{ada.Id}/code", new { to = "ada@example.com" }));
        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/{ada.Id}/code", new { to = "" }));
        var waiting = Assert.Single((await keeper.Kept()).Waiting, w => w.Id == ada.Id);
        Assert.Null(waiting.ReadyAt);

        // Until it is at the desk, she is still waiting, and the code opens nothing.
        Assert.Equal("asking", (await ada.Mine()).State);
        Assert.Equal(HttpStatusCode.Gone, await ada.Post("/code", new { code = waiting.Code }));

        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/{ada.Id}/left"));
        Assert.Equal(("code", "desk"), ((await ada.Mine()).State, (await ada.Mine()).Way));
        Assert.Equal(HttpStatusCode.NoContent, await ada.Post("/code", new { code = waiting.Code }));
        Assert.Equal("member", (await ada.Mine()).State);
    }

    [Fact]
    public async Task A_code_is_spent_after_too_many_wrong_tries()
    {
        NeedsPostgres();
        var (ada, keeper) = (Someone("Ada"), Someone("Keeper"));
        await ada.Ask("email");
        await keeper.Post($"/kept/{ada.Id}/code", new { to = "ada@example.com" });
        var code = (await keeper.Kept()).Waiting.Single(w => w.Id == ada.Id).Code;

        for (var tries = 0; tries < MembershipStore.MostTries; tries++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, await ada.Post("/code", new { code = "WRONG123" }));
        }
        Assert.Equal(HttpStatusCode.Gone, await ada.Post("/code", new { code }));
        Assert.Equal("code", (await ada.Mine()).State);
    }

    [Fact]
    public async Task An_invitation_code_makes_a_member_of_whoever_enters_it_until_it_is_full()
    {
        NeedsPostgres();
        var (ada, grace, hedy, keeper) = (Someone("Ada"), Someone("Grace"), Someone("Hedy"), Someone("Keeper"));
        Assert.Equal(HttpStatusCode.NotFound, await Someone("Resident", admin: false).Post("/kept/invitations", new { max = 1, note = "" }));
        Assert.Equal(HttpStatusCode.BadRequest, await keeper.Post("/kept/invitations", new { max = 0, note = "" }));

        var code = await keeper.Invite(2, "For two made-up people");
        Assert.Equal(8, code.Length);
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Invited("NOSUCH22"));

        // The code goes in as it is read: in fours, in any case. Someone with a request open comes in all the same.
        await ada.Ask("desk");
        Assert.Equal(HttpStatusCode.NoContent, await ada.Invited($"{code[..4].ToLowerInvariant()} {code[4..]}"));
        Assert.Equal(new Mine("member", null, null, null), await ada.Mine());
        Assert.Equal(HttpStatusCode.Conflict, await ada.Invited(code));

        var kept = await keeper.Kept();
        Assert.Equal(code, kept.Members.Single(m => m.Id == ada.Id).Invitation);
        Assert.DoesNotContain(kept.Asking, a => a.Id == ada.Id);
        var made = kept.Invitations.Single(i => i.Code == code);
        Assert.Equal(("For two made-up people", 2, ""), (made.Note, made.Max, made.Over));
        Assert.Equal(ada.Name, Assert.Single(made.Used).Name);

        Assert.Equal(HttpStatusCode.NoContent, await grace.Invited(code));
        Assert.Equal("full", (await keeper.Kept()).Invitations.Single(i => i.Code == code).Over);
        Assert.Equal(HttpStatusCode.Gone, await hedy.Invited(code));
        Assert.Equal("none", (await hedy.Mine()).State);
    }

    [Fact]
    public async Task A_canceled_invitation_code_lets_nobody_else_in()
    {
        NeedsPostgres();
        var (ada, grace, keeper) = (Someone("Ada"), Someone("Grace"), Someone("Keeper"));
        var code = await keeper.Invite(5);
        await ada.Invited(code);

        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/invitations/{code}/cancel"));
        Assert.Equal(HttpStatusCode.NotFound, await keeper.Post($"/kept/invitations/{code}/cancel"));
        Assert.Equal("canceled", (await keeper.Kept()).Invitations.Single(i => i.Code == code).Over);
        Assert.Equal(HttpStatusCode.Gone, await grace.Invited(code));
        Assert.Equal("member", (await ada.Mine()).State);
    }

    [Fact]
    public async Task Wrong_tries_at_invitation_codes_stop_the_account_and_never_the_code()
    {
        NeedsPostgres();
        var (ada, grace, keeper) = (Someone("Ada"), Someone("Grace"), Someone("Keeper"));
        var code = await keeper.Invite(3);

        for (var tries = 0; tries < MembershipStore.MostTries; tries++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, await ada.Invited("WRONG123"));
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, await ada.Invited(code));
        Assert.Equal(HttpStatusCode.NoContent, await grace.Invited(code));
        // The other ways in stay open.
        Assert.Equal(HttpStatusCode.NoContent, await ada.Ask("email"));
    }

    [Fact]
    public async Task A_request_can_be_taken_back_sent_back_or_declined_and_made_again()
    {
        NeedsPostgres();
        var (ada, keeper) = (Someone("Ada"), Someone("Keeper"));

        await ada.Ask("email");
        Assert.Equal(HttpStatusCode.NoContent, await ada.Post("/start-over"));
        Assert.Equal("none", (await ada.Mine()).State);
        Assert.DoesNotContain((await keeper.Kept()).Asking, a => a.Id == ada.Id);

        await ada.Ask("email");
        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/{ada.Id}/send-back"));
        var mine = await ada.Mine();
        Assert.Equal(("none", "no-email"), (mine.State, mine.Note));

        Assert.Equal(HttpStatusCode.NoContent, await ada.Ask("desk"));
        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/{ada.Id}/decline"));
        mine = await ada.Mine();
        Assert.Equal(("none", "declined"), (mine.State, mine.Note));
        Assert.Contains((await keeper.Kept()).Closed, c => c.Id == ada.Id && c.Note == "declined");
    }

    [Fact]
    public async Task A_member_chooses_what_neighbors_see_and_a_changed_name_or_unit_is_noted()
    {
        NeedsPostgres();
        var (ada, grace, keeper) = (Someone("Ada"), Someone("Grace"), Someone("Keeper"));
        foreach (var person in new[] { ada, grace })
        {
            await person.Ask("desk");
            await keeper.Post($"/kept/{person.Id}/confirm");
            await person.TurnMessages(true);
        }

        // Every member with Messages on is there by name, and nothing else is until they say so.
        async Task<Messages.Card> Seen()
        {
            var all = (await grace.Browser.GetFromJsonAsync<Messages.Found>("/api/messages/find?all=true", Ct))!;
            Assert.Single(all.People, p => p.Id == ada.Id);
            Assert.DoesNotContain(all.People, p => p.Id == grace.Id);
            return (await grace.Browser.GetFromJsonAsync<Messages.Card>($"/api/messages/people/{ada.Id}", Ct))!;
        }
        var before = await Seen();
        Assert.Equal((ada.Name, "", "", "", ""), (before.Name, before.Unit, before.Email, before.Phone, before.About));
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Keep(""));
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Keep(ada.Name, email: "not an address"));

        var renamed = $"{ada.Name} Lovelace";
        Assert.Equal(HttpStatusCode.NoContent, await ada.Keep(renamed, unit: "Unit 1204", email: "ada@example.com", phone: "206 555 0142", about: "Walks a made-up dog"));
        var entry = await Seen();
        Assert.Equal((renamed, "1204", "ada@example.com"), (entry.Name, entry.Unit, entry.Email));
        Assert.Equal(("206 555 0142", "Walks a made-up dog"), (entry.Phone, entry.About));
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Keep(renamed, about: new string('a', 81)));
        Assert.Equal(renamed, (await ada.Browser.GetFromJsonAsync<Me>("/api/me", Ct))!.Name);

        var changes = (await keeper.Kept()).Changes.Where(c => c.Account == ada.Id).ToArray();
        Assert.Contains(changes, c => c is { What: "name" } && c.Was == ada.Name && c.Became == renamed);
        var unit = Assert.Single(changes, c => c.What == "unit");
        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/changes/{unit.Id}/seen"));
        Assert.DoesNotContain((await keeper.Kept()).Changes, c => c.Id == unit.Id);

        // Messages carry the name the app keeps.
        var listing = await ada.Browser.GetFromJsonAsync<Messages.Listing>("/api/messages", Ct);
        Assert.Equal(renamed, listing!.Me.Name);
    }

    [Fact]
    public async Task Messages_are_for_members_and_an_ended_membership_is_out_of_them()
    {
        NeedsPostgres();
        var (ada, keeper) = (Someone("Ada"), Someone("Keeper"));
        Assert.Equal(HttpStatusCode.NotFound, (await ada.Browser.GetAsync("/api/messages", Ct)).StatusCode);

        await ada.Ask("desk");
        await keeper.Post($"/kept/{ada.Id}/confirm");
        await ada.TurnMessages(true);
        Assert.Equal(HttpStatusCode.OK, (await ada.Browser.GetAsync("/api/messages", Ct)).StatusCode);

        // A neighbor finds her, by name or unit, and sees what she chose to show.
        var grace = Someone("Grace");
        await grace.Ask("desk");
        await keeper.Post($"/kept/{grace.Id}/confirm");
        await grace.TurnMessages(true);
        var unit = $"9{Random.Shared.Next(100000, 999999)}";
        await ada.Keep(ada.Name, unit: unit, about: "Walks a made-up dog");
        async Task<bool> Finds(string typed) => (await grace.Browser.GetFromJsonAsync<Messages.Found>($"/api/messages/find?q={Uri.EscapeDataString(typed)}", Ct))!
            .People.Any(p => p.Id == ada.Id && p.Unit == unit);
        Assert.True(await Finds(ada.Name) && await Finds(unit) && await Finds($"Unit {unit[..5]}"));
        Assert.False(await Finds(unit[1..]));
        var card = (await grace.Browser.GetFromJsonAsync<Messages.Card>($"/api/messages/people/{ada.Id}", Ct))!;
        Assert.Equal((ada.Name, unit, "", "Walks a made-up dog"), (card.Name, card.Unit, card.Email, card.About));

        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/{ada.Id}/end"));
        Assert.False(await Finds(ada.Name) || await Finds(unit));
        Assert.Equal(HttpStatusCode.NotFound, (await grace.Browser.GetAsync($"/api/messages/people/{ada.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await grace.Browser.PostAsJsonAsync("/api/messages/direct", new { person = ada.Id }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ada.Browser.GetAsync("/api/messages", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ada.Browser.GetAsync("/api/messages/find?all=true", Ct)).StatusCode);
        var mine = await ada.Mine();
        Assert.Equal(("none", null), (mine.State, mine.Note));
    }

    [Fact]
    public async Task Ending_a_membership_keeps_nothing_of_it_and_an_invitation_lets_them_back_in()
    {
        NeedsPostgres();
        var (ada, keeper) = (Someone("Ada"), Someone("Keeper"));
        var code = await keeper.Invite(5);
        await ada.Invited(code);
        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/{ada.Id}/end"));

        var kept = await keeper.Kept();
        Assert.DoesNotContain(kept.Members, m => m.Id == ada.Id);
        Assert.DoesNotContain(kept.Closed, c => c.Id == ada.Id);
        Assert.Equal("", Assert.Single(kept.Invitations.Single(i => i.Code == code).Used).Name);
        var mine = await ada.Mine();
        Assert.Equal(("none", null), (mine.State, mine.Note));

        Assert.Equal(HttpStatusCode.NoContent, await ada.Invited(code));
        Assert.Equal("member", (await ada.Mine()).State);
    }

    private static async Task<SignUpLink> Link(HttpClient browser) => (await browser.GetFromJsonAsync<SignUpLink>("/api/membership/link", Ct))!;

    [Fact]
    public async Task A_member_has_one_link_for_as_many_neighbors_as_they_like()
    {
        NeedsPostgres();
        var (ada, keeper) = (Someone("Ada", admin: false), Someone("Keeper"));
        Assert.Equal(HttpStatusCode.NotFound, (await ada.Browser.GetAsync("/api/membership/link", Ct)).StatusCode);
        await ada.Invited(await keeper.Invite(1));

        var link = await Link(ada.Browser);
        Assert.Equal((ada.Name, true, 0), (link.Name, link.Named, link.Joined));
        const int many = AdminStore.UsualInADay + 1;
        for (var n = 0; n < many; n++)
        {
            Assert.Equal(HttpStatusCode.NoContent, await Someone("Neighbor", admin: false).Invited(link.Code));
        }
        Assert.Equal(link with { Joined = many }, await Link(ada.Browser));
        var kept = Assert.Single((await keeper.Kept()).Invitations, i => i.Code == link.Code);
        Assert.Equal((ada.Name, null, null, ""), (kept.By, kept.Max, kept.ExpiresOn, kept.Over));

        // Nothing is stopped, and an admin hears of it while the link still works.
        async Task<BusyLink[]> Busy() => [.. (await keeper.Browser.GetFromJsonAsync<SiteStanding>("/api/admin/site", Ct))!.BusyLinks.Where(b => b.By == ada.Name)];
        Assert.Equal(new BusyLink(ada.Name, many), Assert.Single(await Busy()));
        await keeper.Post($"/kept/invitations/{link.Code}/cancel");
        Assert.Empty(await Busy());
        Assert.Equal(HttpStatusCode.Gone, await Someone("Grace", admin: false).Invited(link.Code));
    }

    [Fact]
    public async Task A_new_link_stops_the_one_before_and_both_end_with_the_membership()
    {
        NeedsPostgres();
        var (ada, keeper) = (Someone("Ada", admin: false), Someone("Keeper"));
        Assert.Equal(HttpStatusCode.NotFound, await ada.Post("/link/new"));
        await ada.Invited(await keeper.Invite(1));
        var first = await Link(ada.Browser);
        await Someone("Grace", admin: false).Invited(first.Code);
        Assert.Equal(HttpStatusCode.NoContent, await ada.Post("/link/named", new { on = false }));

        Assert.Equal(HttpStatusCode.OK, await ada.Post("/link/new"));
        var second = await Link(ada.Browser);
        Assert.NotEqual(first.Code, second.Code);
        // It says who it is from only if the last one did, and still counts who came in by that.
        Assert.Equal((false, 1), (second.Named, second.Joined));
        Assert.Equal(HttpStatusCode.Gone, await Someone("Linus", admin: false).Invited(first.Code));
        Assert.Equal(HttpStatusCode.NoContent, await Someone("Linus", admin: false).Invited(second.Code));

        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/{ada.Id}/end"));
        Assert.Equal(HttpStatusCode.NotFound, (await ada.Browser.GetAsync("/api/membership/link", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await ada.Post("/link/named", new { on = true }));
        Assert.Equal(HttpStatusCode.Gone, await Someone("Joan", admin: false).Invited(second.Code));
    }

    [Fact]
    public async Task An_invitation_says_who_it_is_from_only_while_they_let_it()
    {
        NeedsPostgres();
        var (ada, keeper) = (Someone("Ada", admin: false), Someone("Keeper"));
        var fromKeeper = await keeper.Invite(2);
        await ada.Invited(fromKeeper);
        var nobody = factory.CreateClient();
        async Task<string?> By(string code) => (await nobody.GetFromJsonAsync<Stands>($"/api/invitations/{code}", Ct))!.By;
        var link = await Link(ada.Browser);

        Assert.Equal(ada.Name, await By(link.Code));
        Assert.Null(await By(fromKeeper));
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Post("/link/named", new { }));
        await ada.Post("/link/named", new { on = false });
        Assert.Null(await By(link.Code));
        await ada.Post("/link/named", new { on = true });
        Assert.Equal(ada.Name, await By(link.Code));

        // An account that came with no name goes by its email, which isn't shown.
        await using (var database = Npgsql.NpgsqlDataSource.Create(MessageTests.Factory.Postgres!))
        await using (var rename = database.CreateCommand($"update accounts set name = 'ada@example.com' where account_id = '{ada.Id}'"))
        {
            await rename.ExecuteNonQueryAsync(Ct);
        }
        Assert.Null(await By(link.Code));

        await ada.Post("/link/new");
        Assert.Null(await By(link.Code));
    }

    [Fact]
    public async Task Anyone_with_an_invitation_can_ask_whether_it_is_still_good()
    {
        NeedsPostgres();
        var (ada, keeper) = (Someone("Ada"), Someone("Keeper"));
        var nobody = factory.CreateClient();
        async Task<string> Standing(string of) => (await nobody.GetFromJsonAsync<Stands>($"/api/invitations/{of}", Ct))!.Standing;
        var code = await keeper.Invite(1);

        Assert.Equal("none", await Standing("NOSUCH22"));
        Assert.Equal("good", await Standing(code));
        Assert.Equal("good", await Standing(code.ToLowerInvariant()));
        // Asking uses nothing up.
        Assert.Equal(HttpStatusCode.NoContent, await ada.Invited(code));
        Assert.Equal("over", await Standing(code));
    }
}
