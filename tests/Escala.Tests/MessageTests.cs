using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Escala.Accounts;
using Escala.Messages;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Escala.Tests;

/// <summary>
/// Rooms, direct conversations and what is said in them, as the pages ask for
/// them. The people are made up, and each test has its own. Runs against a
/// real Postgres when ESCALA_TEST_POSTGRES names one, as the build does.
/// </summary>
public sealed class MessageTests(MessageTests.Factory factory) : IClassFixture<MessageTests.Factory>
{
    /// <summary>Signs a request in as whoever its header names: an account, a name, and whether it holds the admin role.</summary>
    internal sealed class NamedSession(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Header = "X-Test-Person";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(Header, out var who) || who.ToString().Split('|') is not [var id, var name, var role])
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }
            var identity = new ClaimsIdentity([new Claim(SignIn.Claims.AccountId, id), new Claim(SignIn.Claims.Name, name)], Scheme.Name);
            if (role == "admin")
            {
                identity.AddClaim(new Claim(SignIn.Claims.Role, Access.Roles.Admin));
            }
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    public sealed class Factory : WebApplicationFactory<Program>
    {
        public static string? Postgres => Environment.GetEnvironmentVariable("ESCALA_TEST_POSTGRES");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("SignIn:ClientSecret", "not-a-secret");
            if (!string.IsNullOrEmpty(Postgres))
            {
                builder.UseSetting("Database:ConnectionString", Postgres);
            }
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IAccountDirectory>(new SignInTests.RecordingDirectory());
                services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, NamedSession>("test", null);
                services.PostConfigure<AuthenticationOptions>(o => o.DefaultAuthenticateScheme = "test");
            });
        }
    }

    /// <summary>Someone made up for one test, and their browser.</summary>
    private sealed class Neighbor(Factory factory, string name, bool admin = true)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public string Name { get; } = $"{name} {Guid.NewGuid():N}"[..(name.Length + 9)];

        public HttpClient Browser
        {
            get
            {
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
                client.DefaultRequestHeaders.Add(NamedSession.Header, $"{Id}|{Name}|{(admin ? "admin" : "resident")}");
                return client;
            }
        }

        private Task? member;

        /// <summary>Messages are for members, so whoever may use them asks to be one, is confirmed, and says who they are to neighbors, once.</summary>
        private Task Member() => member ??= admin ? Become() : Task.CompletedTask;

        private async Task Become()
        {
            await Browser.PostAsJsonAsync("/api/membership/ask", new { way = "desk", wrote = Name }, Ct);
            await Browser.PostAsJsonAsync($"/api/membership/kept/{Id}/confirm", new { }, Ct);
            await Browser.PostAsJsonAsync("/api/membership/profile", new { name = Name, unit = "", email = "", phone = "", about = "" }, Ct);
        }

        public async Task<T> Get<T>(string path)
        {
            await Member();
            return (await Browser.GetFromJsonAsync<T>($"/api/messages{path}", Ct))!;
        }

        public async Task<HttpStatusCode> Status(string path)
        {
            await Member();
            return (await Browser.GetAsync($"/api/messages{path}", Ct)).StatusCode;
        }

        public async Task<HttpStatusCode> Post(string path, object? body = null)
        {
            await Member();
            return (await Browser.PostAsJsonAsync($"/api/messages{path}", body ?? new { }, Ct)).StatusCode;
        }

        public async Task<T> Post<T>(string path, object body)
        {
            await Member();
            return (await (await Browser.PostAsJsonAsync($"/api/messages{path}", body, Ct)).Content.ReadFromJsonAsync<T>(Ct))!;
        }

        /// <summary>Opens messages, having come in first, which is what makes someone findable.</summary>
        public Task<Listing> List() => Get<Listing>("");
        public Task<Conversation> Read(Guid conversation) => Get<Conversation>($"/conversations/{conversation}");
        public async Task<Guid> StartRoom(string name, bool open = true, params Neighbor[] invite) =>
            (await Post<Started>("/rooms", new { name, open, invite = invite.Select(n => n.Id) })).Id;
        public Task<HttpStatusCode> Say(Guid conversation, string text) => Post($"/conversations/{conversation}/messages", new { text });
        public Task<HttpStatusCode> Join(Guid conversation) => Post($"/conversations/{conversation}/join");
    }

    private sealed record Started(Guid Id);
    private sealed record Count([property: System.Text.Json.Serialization.JsonPropertyName("count")] long Value);
    private sealed record Me(string Name, bool Messages);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Neighbor Someone(string name, bool admin = true) => new(factory, name, admin);

    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    private static string[] Texts(Conversation conversation) => [.. conversation.Messages.Where(m => m.Kind == "said").Select(m => m.Text)];

    [Fact]
    public async Task Messages_are_there_only_for_members()
    {
        NeedsPostgres();
        // Signed in, and not a member.
        var resident = Someone("Grace", admin: false);

        Assert.Equal(HttpStatusCode.NotFound, await resident.Status(""));
        Assert.Equal(HttpStatusCode.NotFound, await resident.Post("/rooms", new { name = "Garden" }));
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync("/api/messages", Ct)).StatusCode);
        Assert.True((await resident.Browser.GetFromJsonAsync<Me>("/api/me", Ct))!.Messages);
    }

    [Fact]
    public async Task An_open_room_can_be_found_and_joined_and_shows_what_was_said_before()
    {
        NeedsPostgres();
        var (ada, grace) = (Someone("Ada"), Someone("Grace"));
        var name = $"Garden {Guid.NewGuid():N}";
        var room = await ada.StartRoom(name);
        await ada.Say(room, "Tomatoes go in on Saturday.");
        await grace.List();

        // Not in it yet: found, but not readable.
        Assert.Contains((await grace.Get<Found>($"/find?q={name[..14]}")).Rooms, r => r.Id == room && r.People == 1);
        Assert.Equal(HttpStatusCode.NotFound, await grace.Status($"/conversations/{room}"));

        Assert.Equal(HttpStatusCode.NoContent, await grace.Join(room));

        var read = await grace.Read(room);
        Assert.Equal(["Tomatoes go in on Saturday."], Texts(read));
        var joined = Assert.Single(read.Messages, m => m.Kind == "joined");
        Assert.Equal(grace.Name, joined.ByName);
        Assert.Null(joined.InvitedBy);
        Assert.Equal(["owner", "member"], read.People.Select(p => p.Role));
        Assert.DoesNotContain((await grace.Get<Found>($"/find?q={name[..14]}")).Rooms, r => r.Id == room);
    }

    [Fact]
    public async Task A_room_by_invitation_is_not_found_and_shows_only_what_is_said_after_joining()
    {
        NeedsPostgres();
        var (ada, grace, linus) = (Someone("Ada"), Someone("Grace"), Someone("Linus"));
        await grace.List();
        await linus.List();
        var name = $"Roof {Guid.NewGuid():N}";
        var room = await ada.StartRoom(name, open: false, grace);
        await ada.Say(room, "Said before anyone else came.");

        // To someone not asked in, it is not there.
        Assert.DoesNotContain((await linus.Get<Found>($"/find?q={name[..12]}")).Rooms, r => r.Id == room);
        Assert.Equal(HttpStatusCode.NotFound, await linus.Join(room));

        var invitation = Assert.Single((await grace.List()).Invitations, i => i.Id == room);
        Assert.Equal(ada.Name, invitation.InvitedBy);
        Assert.Equal(HttpStatusCode.NoContent, await grace.Join(room));
        await ada.Say(room, "Said after.");

        var read = await grace.Read(room);
        Assert.Equal(["Said after."], Texts(read));
        Assert.Equal(ada.Name, Assert.Single(read.Messages, m => m.Kind == "joined").InvitedBy);
        Assert.Empty((await grace.List()).Invitations);

        // Only an owner asks people into a room by invitation.
        Assert.Equal(HttpStatusCode.Forbidden, await grace.Post($"/conversations/{room}/invite", new { people = new[] { linus.Id } }));
        Assert.Equal(HttpStatusCode.NoContent, await ada.Post($"/conversations/{room}/invite", new { people = new[] { linus.Id } }));
        Assert.Equal(HttpStatusCode.NoContent, await linus.Post($"/conversations/{room}/decline"));
        Assert.Equal(HttpStatusCode.NotFound, await linus.Join(room));
    }

    [Fact]
    public async Task What_is_new_is_counted_until_it_is_read_and_a_notice_waits_for_each()
    {
        NeedsPostgres();
        var (ada, grace) = (Someone("Ada"), Someone("Grace"));
        var room = await ada.StartRoom($"Dogs {Guid.NewGuid():N}");
        await grace.Join(room);
        await ada.Say(room, "One.");
        await ada.Say(room, "Two.");
        var store = factory.Services.GetRequiredService<MessageStore>();

        var listed = Assert.Single((await grace.List()).Conversations, c => c.Id == room);
        Assert.Equal(2, listed.Unread);
        Assert.Equal("Two.", listed.LastText);
        Assert.False(listed.LastMine);
        Assert.Equal(2, await store.WaitingNoticesAsync(grace.Id, Ct));
        // Someone joining is not news to count, and what you wrote yourself is not new to you.
        Assert.Equal(0, Assert.Single((await ada.List()).Conversations, c => c.Id == room).Unread);
        Assert.Equal(0, await store.WaitingNoticesAsync(ada.Id, Ct));

        var last = (await grace.Read(room)).Messages[^1].Id;
        Assert.Equal(HttpStatusCode.NoContent, await grace.Post($"/conversations/{room}/read", new { to = last }));

        Assert.Equal(0, Assert.Single((await grace.List()).Conversations, c => c.Id == room).Unread);
        Assert.Equal(0, await store.WaitingNoticesAsync(grace.Id, Ct));
        Assert.Equal(last, (await grace.Read(room)).ReadTo);
    }

    [Fact]
    public async Task A_direct_conversation_is_one_between_two_people_whoever_starts_it()
    {
        NeedsPostgres();
        var (ada, grace) = (Someone("Ada"), Someone("Grace"));
        await grace.List();

        var started = (await ada.Post<Started>("/direct", new { person = grace.Id })).Id;

        Assert.Equal(started, (await grace.Post<Started>("/direct", new { person = ada.Id })).Id);
        Assert.Equal(HttpStatusCode.NotFound, await ada.Post("/direct", new { person = ada.Id }));
        Assert.Equal(HttpStatusCode.NotFound, await ada.Post("/direct", new { person = Guid.NewGuid() }));
        // Until something is written, only whoever started it has it in their list.
        Assert.Contains((await ada.List()).Conversations, c => c.Id == started && c.With!.Id == grace.Id);
        Assert.DoesNotContain((await grace.List()).Conversations, c => c.Id == started);

        await ada.Say(started, "Do you have a ladder?");

        var listed = Assert.Single((await grace.List()).Conversations, c => c.Id == started);
        Assert.Equal((ada.Name, 1L, "direct"), (listed.With!.Name, listed.Unread, listed.Kind));
        Assert.Contains((await grace.Get<Found>($"/find?q={ada.Name[4..]}")).People, p => p.Id == ada.Id);
        // Nobody joins or leaves a direct conversation.
        Assert.Equal(HttpStatusCode.NotFound, await grace.Post($"/conversations/{started}/leave"));
    }

    [Fact]
    public async Task What_a_blocked_person_writes_is_not_shown_to_whoever_blocked_them()
    {
        NeedsPostgres();
        var (ada, grace) = (Someone("Ada"), Someone("Grace"));
        var room = await ada.StartRoom($"Books {Guid.NewGuid():N}");
        await grace.Join(room);
        var direct = (await ada.Post<Started>("/direct", new { person = grace.Id })).Id;
        await ada.Say(direct, "Before.");
        var store = factory.Services.GetRequiredService<MessageStore>();

        Assert.Equal(HttpStatusCode.NoContent, await grace.Post($"/people/{ada.Id}/block"));
        Assert.True((await grace.Get<Card>($"/people/{ada.Id}")).Blocked);
        Assert.Equal(HttpStatusCode.OK, (await ada.Browser.PostAsJsonAsync($"/api/messages/conversations/{room}/messages", new { text = "In the room." }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ada.Browser.PostAsJsonAsync($"/api/messages/conversations/{direct}/messages", new { text = "Directly." }, Ct)).StatusCode);

        // Nothing of Ada's reaches Grace: not in the room, not directly, not as a notice.
        Assert.Empty(Texts(await grace.Read(room)));
        var listing = await grace.List();
        Assert.Equal(0, Assert.Single(listing.Conversations, c => c.Id == room).Unread);
        Assert.DoesNotContain(listing.Conversations, c => c.Id == direct);
        Assert.Equal(0, await store.WaitingNoticesAsync(grace.Id, Ct));
        // And nothing tells Ada.
        Assert.Equal(["In the room."], Texts(await ada.Read(room)));
        Assert.Equal(["Before.", "Directly."], Texts(await ada.Read(direct)));

        Assert.Equal(HttpStatusCode.NoContent, await grace.Post($"/people/{ada.Id}/unblock"));
        Assert.Equal(["In the room."], Texts(await grace.Read(room)));
    }

    [Fact]
    public async Task A_rooms_page_says_who_is_in_it_only_to_them_and_is_not_there_for_whoever_may_not_know()
    {
        NeedsPostgres();
        var (ada, grace, linus) = (Someone("Ada"), Someone("Grace"), Someone("Linus"));
        await grace.List();
        var open = await ada.StartRoom($"Dogs {Guid.NewGuid():N}");
        var closed = await ada.StartRoom($"Roof {Guid.NewGuid():N}", open: false, grace);

        var mine = await ada.Get<RoomPage>($"/rooms/{open}");
        Assert.Equal(("owner", 1L, ada.Id), (mine.Role, mine.Count, Assert.Single(mine.People).Id));
        var outside = await grace.Get<RoomPage>($"/rooms/{open}");
        Assert.Equal(("", 1L, null), (outside.Role, outside.Count, outside.InvitedBy));
        Assert.Empty(outside.People);

        var asked = await grace.Get<RoomPage>($"/rooms/{closed}");
        Assert.Equal((ada.Name, false, ""), (asked.InvitedBy, asked.Open, asked.Role));
        Assert.Empty(asked.People);
        Assert.Equal(HttpStatusCode.NotFound, await linus.Status($"/rooms/{closed}"));

        await grace.Post($"/people/{ada.Id}/block");
        Assert.Equal(HttpStatusCode.NotFound, await grace.Status($"/rooms/{closed}"));
        await linus.List();
        var direct = (await ada.Post<Started>("/direct", new { person = linus.Id })).Id;
        Assert.Equal(HttpStatusCode.NotFound, await ada.Status($"/rooms/{direct}"));
    }

    [Fact]
    public async Task Only_a_rooms_owner_changes_its_name_and_what_it_is_for()
    {
        NeedsPostgres();
        var (ada, grace, linus) = (Someone("Ada"), Someone("Grace"), Someone("Linus"));
        var room = await ada.StartRoom($"Wine {Guid.NewGuid():N}");
        await grace.Join(room);
        var name = $"Cellar {Guid.NewGuid():N}";

        Assert.Equal(HttpStatusCode.Forbidden, await grace.Post($"/rooms/{room}", new { name, purpose = "" }));
        Assert.Equal(HttpStatusCode.NotFound, await linus.Post($"/rooms/{room}", new { name, purpose = "" }));
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Post($"/rooms/{room}", new { name = " ", purpose = "" }));
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Post($"/rooms/{room}", new { name, purpose = new string('a', MessageStore.LongestPurpose + 1) }));
        Assert.Equal(HttpStatusCode.NoContent, await ada.Post($"/rooms/{room}", new { name = $" {name} ", purpose = "First Thursdays" }));

        var listed = Assert.Single((await grace.List()).Conversations, c => c.Id == room);
        Assert.Equal((name, "First Thursdays"), (listed.Name, listed.Purpose));

        // Whoever the room passes to may change it in turn.
        await ada.Post($"/conversations/{room}/leave");
        Assert.Equal(HttpStatusCode.NoContent, await grace.Post($"/rooms/{room}", new { name, purpose = "" }));
        Assert.Equal(HttpStatusCode.NotFound, await ada.Post($"/rooms/{room}", new { name, purpose = "" }));
    }

    [Fact]
    public async Task Leaving_a_room_says_nothing_and_the_room_passes_on_or_ends()
    {
        NeedsPostgres();
        var (ada, grace) = (Someone("Ada"), Someone("Grace"));
        var room = await ada.StartRoom($"Wine {Guid.NewGuid():N}");
        await grace.Join(room);
        var before = (await grace.Read(room)).Messages.Length;

        Assert.Equal(HttpStatusCode.NoContent, await ada.Post($"/conversations/{room}/leave"));

        var read = await grace.Read(room);
        Assert.Equal(before, read.Messages.Length);
        Assert.Equal((grace.Id, "owner"), (Assert.Single(read.People).Id, read.Role));
        Assert.Equal(HttpStatusCode.NotFound, await ada.Status($"/conversations/{room}"));

        Assert.Equal(HttpStatusCode.NoContent, await grace.Post($"/conversations/{room}/leave"));
        Assert.Equal(HttpStatusCode.NotFound, await ada.Join(room));
    }

    [Fact]
    public async Task A_room_the_site_keeps_is_named_to_anyone_owned_by_nobody_and_stays_when_empty()
    {
        NeedsPostgres();
        var ada = Someone("Ada");
        var rooms = (await factory.CreateClient().GetFromJsonAsync<StandingRoom[]>("/api/rooms", Ct))!;
        Assert.Equal(["Building matters", "Recommendations"], rooms.Select(r => r.Name));
        var room = rooms[1].Id;

        Assert.Equal(HttpStatusCode.NoContent, await ada.Join(room));
        Assert.True((await ada.Browser.GetFromJsonAsync<StandingRoom[]>("/api/rooms", Ct))![1].In);
        Assert.Equal(("member", true), ((await ada.Get<RoomPage>($"/rooms/{room}")).Role, (await ada.Get<RoomPage>($"/rooms/{room}")).Standing));
        Assert.Equal(HttpStatusCode.Forbidden, await ada.Post($"/rooms/{room}", new { name = "Mine", purpose = "" }));

        Assert.Equal(HttpStatusCode.NoContent, await ada.Post($"/conversations/{room}/leave"));
        Assert.Equal("", (await ada.Get<RoomPage>($"/rooms/{room}")).Role);
    }

    [Fact]
    public async Task What_may_not_be_said_is_refused()
    {
        NeedsPostgres();
        var ada = Someone("Ada");
        var room = await ada.StartRoom($"Rules {Guid.NewGuid():N}");

        Assert.Equal(HttpStatusCode.BadRequest, await ada.Say(room, "   "));
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Say(room, new string('a', MessageStore.LongestText + 1)));
        Assert.Equal(HttpStatusCode.OK, await ada.Say(room, new string('a', MessageStore.LongestText)));
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Post("/rooms", new { name = " " }));
        Assert.Equal(HttpStatusCode.BadRequest, await ada.Post("/rooms", new { name = new string('a', MessageStore.LongestName + 1) }));
        Assert.Equal(HttpStatusCode.NotFound, await ada.Say(Guid.NewGuid(), "To nobody."));
    }

    [Fact]
    public async Task A_deleted_account_is_forgotten_with_what_it_wrote()
    {
        NeedsPostgres();
        var (ada, grace) = (Someone("Ada"), Someone("Grace"));
        var room = await ada.StartRoom($"Gym {Guid.NewGuid():N}");
        await grace.Join(room);
        await ada.Say(room, "Ada's.");
        await grace.Say(room, "Grace's.");
        var direct = (await ada.Post<Started>("/direct", new { person = grace.Id })).Id;
        await ada.Say(direct, "Hello.");

        await factory.Services.GetRequiredService<MessageStore>().ForgetAccountAsync(ada.Id, Ct);

        var read = await grace.Read(room);
        Assert.Equal(["Grace's."], Texts(read));
        Assert.Equal("owner", read.Role);
        Assert.DoesNotContain((await grace.List()).Conversations, c => c.Id == direct);
        Assert.Equal(HttpStatusCode.NotFound, await grace.Status($"/people/{ada.Id}"));
    }

    [Fact]
    public async Task Someone_can_delete_what_they_said_and_nobody_elses()
    {
        NeedsPostgres();
        var (ada, grace) = (Someone("Ada"), Someone("Grace"));
        var room = await ada.StartRoom($"Second thoughts {Guid.NewGuid():N}");
        await grace.Join(room);
        await ada.Say(room, "First.");
        await ada.Say(room, "Second.");
        var messages = (await grace.Read(room)).Messages;
        var second = messages.Single(m => m.Text == "Second.").Id;
        var joined = messages.Last(m => m.Kind == "joined").Id;
        var elsewhere = await ada.StartRoom($"Elsewhere {Guid.NewGuid():N}");

        Assert.Equal(HttpStatusCode.NotFound, await grace.Post($"/conversations/{room}/messages/{second}/delete"));
        Assert.Equal(HttpStatusCode.NotFound, await grace.Post($"/conversations/{room}/messages/{joined}/delete"));
        Assert.Equal(HttpStatusCode.NotFound, await ada.Post($"/conversations/{elsewhere}/messages/{second}/delete"));
        Assert.Equal(["First.", "Second."], Texts(await grace.Read(room)));

        Assert.Equal(HttpStatusCode.NoContent, await ada.Post($"/conversations/{room}/messages/{second}/delete"));

        Assert.Equal(["First."], Texts(await grace.Read(room)));
        Assert.Equal("First.", (await grace.List()).Conversations.Single(c => c.Id == room).LastText);
        Assert.Equal(1, (await grace.Get<Count>("/unread")).Value);
        Assert.Equal(1, await factory.Services.GetRequiredService<MessageStore>().WaitingNoticesAsync(grace.Id, Ct));
        Assert.Equal(HttpStatusCode.NotFound, await ada.Post($"/conversations/{room}/messages/{second}/delete"));
    }

    [Fact]
    public async Task What_is_new_is_counted_until_it_is_read_and_never_from_someone_blocked()
    {
        NeedsPostgres();
        var (ada, grace) = (Someone("Ada"), Someone("Grace"));
        async Task<long> New() => (await grace.Get<Count>("/unread")).Value;
        Assert.Equal(0, await New());

        var direct = (await ada.Post<Started>("/direct", new { person = grace.Id })).Id;
        await ada.Say(direct, "One.");
        await ada.Say(direct, "Two.");
        await ada.StartRoom($"Asked {Guid.NewGuid():N}", open: false, grace);
        Assert.Equal(3, await New());

        await grace.Post($"/people/{ada.Id}/block");
        Assert.Equal(0, await New());
        await grace.Post($"/people/{ada.Id}/unblock");

        var last = (await grace.Read(direct)).Messages[^1].Id;
        await grace.Post($"/conversations/{direct}/read", new { to = last });
        Assert.Equal(1, await New());
        await grace.Say(direct, "Mine is not new to me.");
        Assert.Equal(1, await New());
    }

    [Fact]
    public async Task A_waiting_browser_hears_which_conversation_changed()
    {
        NeedsPostgres();
        var (ada, grace) = (Someone("Ada"), Someone("Grace"));
        var room = await ada.StartRoom($"Live {Guid.NewGuid():N}");
        await grace.Join(room);

        using var waiting = await grace.Browser.GetAsync("/api/messages/events", HttpCompletionOption.ResponseHeadersRead, Ct);
        Assert.Equal("text/event-stream", waiting.Content.Headers.ContentType?.MediaType);
        using var lines = new StreamReader(await waiting.Content.ReadAsStreamAsync(Ct));
        Assert.Equal(": listening", await lines.ReadLineAsync(Ct));

        await ada.Say(room, "Is anyone there?");

        using var patience = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        patience.CancelAfter(TimeSpan.FromSeconds(15));
        string? heard;
        do
        {
            heard = await lines.ReadLineAsync(patience.Token);
        }
        while (heard is not null && !heard.StartsWith("data:", StringComparison.Ordinal));
        Assert.Equal($"data: {room}", heard);
    }
}
