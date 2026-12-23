using System.Net;
using System.Net.Http.Json;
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
    /// <summary>Someone made up for one test, and their browser. While membership is being tried out, only an admin may ask.</summary>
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
        public Task<HttpStatusCode> Ask(string way) => Post("/ask", new { way, wrote = $"{Name}, 0000" });
        public Task<Overview> Kept() => Get<Overview>("/kept");
        public Task<HttpStatusCode> Keep(string name, bool listed = false, string unit = "", string email = "", string phone = "", string about = "") =>
            Post("/profile", new { name, listed, unit, email, phone, about });
    }

    private sealed record Me(string Name, bool Member, bool Directory, bool Membership);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Neighbor Someone(string name, bool admin = true) => new(factory, name, admin);

    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(MessageTests.Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    [Fact]
    public async Task Membership_is_there_only_for_the_accounts_trying_it_out()
    {
        var resident = Someone("Grace", admin: false);

        Assert.Equal(HttpStatusCode.NotFound, await resident.Status(""));
        Assert.Equal(HttpStatusCode.NotFound, await resident.Ask("desk"));
        Assert.Equal(HttpStatusCode.NotFound, await resident.Status("/kept"));
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync("/api/membership", Ct)).StatusCode);
        var me = (await resident.Browser.GetFromJsonAsync<Me>("/api/me", Ct))!;
        Assert.False(me.Directory || me.Membership || me.Member);
    }

    [Fact]
    public async Task Someone_whose_address_is_known_is_confirmed_with_no_code()
    {
        NeedsPostgres();
        var (ada, keeper) = (Someone("Ada"), Someone("Keeper"));
        Assert.Equal("none", (await ada.Mine()).State);
        Assert.Equal(HttpStatusCode.NotFound, await ada.Status("/directory"));

        Assert.Equal(HttpStatusCode.NoContent, await ada.Ask("email"));
        var mine = await ada.Mine();
        Assert.Equal(("asking", "email"), (mine.State, mine.Way));
        var asked = Assert.Single((await keeper.Kept()).Asking, a => a.Id == ada.Id);
        Assert.Equal(($"{ada.Name}, 0000", "email"), (asked.Wrote, asked.Way));

        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/{ada.Id}/confirm"));
        mine = await ada.Mine();
        Assert.Equal(("member", false), (mine.State, mine.Welcomed));
        Assert.True((await ada.Browser.GetFromJsonAsync<Me>("/api/me", Ct))!.Member);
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
    public async Task A_member_chooses_what_the_directory_shows_and_a_changed_name_or_unit_is_noted()
    {
        NeedsPostgres();
        var (ada, grace, keeper) = (Someone("Ada"), Someone("Grace"), Someone("Keeper"));
        foreach (var person in new[] { ada, grace })
        {
            await person.Ask("desk");
            await keeper.Post($"/kept/{person.Id}/confirm");
        }

        // Nobody is listed until they say so.
        Assert.DoesNotContain(await grace.Get<Entry[]>("/directory"), e => e.Id == ada.Id);
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Keep(""));
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Keep(ada.Name, email: "not an address"));

        var renamed = $"{ada.Name} Lovelace";
        Assert.Equal(HttpStatusCode.NoContent, await ada.Keep(renamed, listed: true, unit: "1204", email: "ada@example.com", phone: "206 555 0142", about: "Walks a made-up dog"));
        var entry = Assert.Single(await grace.Get<Entry[]>("/directory"), e => e.Id == ada.Id);
        Assert.Equal((renamed, "1204", "ada@example.com", false), (entry.Name, entry.Unit, entry.Email, entry.Mine));
        Assert.Equal(("206 555 0142", "Walks a made-up dog"), (entry.Phone, entry.About));
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Keep(renamed, about: new string('a', 81)));
        Assert.True((await ada.Mine()).Welcomed);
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
        Assert.Equal(HttpStatusCode.OK, (await ada.Browser.GetAsync("/api/messages", Ct)).StatusCode);
        await ada.Keep(ada.Name, listed: true);

        Assert.Equal(HttpStatusCode.NoContent, await keeper.Post($"/kept/{ada.Id}/end"));
        Assert.Equal(HttpStatusCode.NotFound, (await ada.Browser.GetAsync("/api/messages", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await ada.Status("/directory"));
        var mine = await ada.Mine();
        Assert.Equal(("none", "ended"), (mine.State, mine.Note));
    }
}
