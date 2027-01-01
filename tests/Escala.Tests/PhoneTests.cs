using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Escala.Accounts;
using Escala.Messages;
using Escala.Phones;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Xunit;

namespace Escala.Tests;

/// <summary>
/// What phones are told, and when. The people, their phones and the companies
/// that reach them are made up. Those with a database run against a real
/// Postgres when ESCALA_TEST_POSTGRES names one.
/// </summary>
public sealed class PhoneTests(PhoneTests.Factory factory) : IClassFixture<PhoneTests.Factory>
{
    /// <summary>Remembers what it was handed, and answers as it is told to.</summary>
    public sealed class MadeUpCarrier : ICarrier
    {
        public ConcurrentQueue<(Telling Telling, long New)> Got { get; } = new();
        public ConcurrentDictionary<string, Handed> Answers { get; } = new();
        public string System => Systems.Apple;

        public Task<(Handed Handed, string Why)> HandAsync(Telling telling, long @new, CancellationToken cancellationToken)
        {
            Got.Enqueue((telling, @new));
            return Task.FromResult((Answers.GetValueOrDefault(telling.Token, Handed.Taken), "made up"));
        }

        public (Telling Telling, long New)[] For(string token) => [.. Got.Where(each => each.Telling.Token == token)];
    }

    public sealed class Factory : WebApplicationFactory<Program>
    {
        public MadeUpCarrier Carrier { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("SignIn:ClientSecret", "not-a-secret");
            if (!string.IsNullOrEmpty(MessageTests.Factory.Postgres))
            {
                builder.UseSetting("Database:ConnectionString", MessageTests.Factory.Postgres);
            }
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IAccountDirectory>(new SignInTests.RecordingDirectory());
                services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, MessageTests.NamedSession>("test", null);
                services.PostConfigure<AuthenticationOptions>(o => o.DefaultAuthenticateScheme = "test");
                services.AddSingleton<ICarrier>(Carrier);
                // Not started here, so each test sends when it is ready to.
                services.AddSingleton<PhoneSender>();
            });
        }
    }

    private sealed class Neighbor(Factory factory, string name)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public string Name => name;
        public string Phone { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        private HttpClient Browser
        {
            get
            {
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
                client.DefaultRequestHeaders.Add(MessageTests.NamedSession.Header, $"{Id}|{name}|admin");
                return client;
            }
        }

        public async Task<Neighbor> Come(bool withPhone = true)
        {
            await Post("/membership/ask", new { way = "desk", wrote = name });
            await Post($"/membership/kept/{Id}/confirm");
            await Post("/membership/messages", new { on = true });
            if (withPhone)
            {
                Assert.Equal(HttpStatusCode.NoContent, await Post("/phones", new { system = "ios", token = Phone }));
            }
            return this;
        }

        public async Task<HttpStatusCode> Post(string path, object? body = null) => (await Browser.PostAsJsonAsync($"/api{path}", body ?? new { }, Ct)).StatusCode;
        public async Task<JsonNode> Get(string path) => (await Browser.GetFromJsonAsync<JsonNode>($"/api{path}", Ct))!;
        public async Task<HttpStatusCode> Status(string path) => (await Browser.GetAsync($"/api{path}", Ct)).StatusCode;

        public async Task<JsonNode> Ask(string path, object body) => (await (await Browser.PostAsJsonAsync($"/api{path}", body, Ct)).Content.ReadFromJsonAsync<JsonNode>(Ct))!;

        public async Task<Guid> Direct(Neighbor other) =>
            (await (await Browser.PostAsJsonAsync("/api/messages/direct", new { person = other.Id }, Ct)).Content.ReadFromJsonAsync<JsonNode>(Ct))!["id"]!.GetValue<Guid>();

        public async Task<long> Say(Guid conversation, string text) =>
            (await (await Browser.PostAsJsonAsync($"/api/messages/conversations/{conversation}/messages", new { text }, Ct)).Content.ReadFromJsonAsync<JsonNode>(Ct))!["id"]!.GetValue<long>();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(MessageTests.Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    private async Task<(Neighbor Ada, Neighbor Grace, Guid Direct)> Two()
    {
        var ada = await new Neighbor(factory, "Ada Made-Up").Come(withPhone: false);
        var grace = await new Neighbor(factory, "Grace Made-Up").Come();
        return (ada, grace, await ada.Direct(grace));
    }

    private async Task Sql(string sql, params object[] values)
    {
        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        foreach (var value in values)
        {
            command.Parameters.AddWithValue(value);
        }
        await command.ExecuteNonQueryAsync(Ct);
    }

    /// <summary>Makes what this account's phones are to be told due now, and sends it.</summary>
    private async Task Send(Neighbor to)
    {
        await Sql("update tellings set due_at = now() - interval '1 second' where phone in (select id from phones where account_id = $1)", to.Id);
        var sender = factory.Services.GetRequiredService<PhoneSender>();
        while (await sender.SendDueAsync(Ct) > 0)
        {
        }
    }

    [Fact]
    public async Task A_message_is_told_once_to_the_phones_of_whoever_it_is_for()
    {
        NeedsPostgres();
        var (ada, grace, direct) = await Two();

        var said = await ada.Say(direct, "Do you have a ladder?");
        await Send(grace);
        await Send(grace);

        var (telling, count) = Assert.Single(factory.Carrier.For(grace.Phone));
        Assert.Equal((said, direct, 1L), (telling.Message, telling.Conversation, count));
        // The phone asks for the words, which are only for whoever has the notice.
        var noticed = await grace.Get($"/messages/notices/{said}");
        Assert.Equal(("Do you have a ladder?", "Ada Made-Up", "direct"),
            (noticed["text"]!.GetValue<string>(), noticed["byName"]!.GetValue<string>(), noticed["kind"]!.GetValue<string>()));
        Assert.Equal(HttpStatusCode.NotFound, await ada.Status($"/messages/notices/{said}"));
    }

    [Fact]
    public async Task What_is_read_before_it_is_told_is_not_told()
    {
        NeedsPostgres();
        var (ada, grace, direct) = await Two();
        var said = await ada.Say(direct, "Never mind.");

        await grace.Post($"/messages/conversations/{direct}/read", new { to = said });
        await Send(grace);

        Assert.Empty(factory.Carrier.For(grace.Phone));
    }

    [Theory]
    [InlineData("read")]
    [InlineData("deleted")]
    [InlineData("blocked")]
    [InlineData("muted")]
    [InlineData("off")]
    public async Task What_a_phone_shows_is_cleared_when_the_message_is_no_longer_news(string how)
    {
        NeedsPostgres();
        var (ada, grace, direct) = await Two();
        var said = await ada.Say(direct, "One.");
        await Send(grace);
        Assert.Single((await grace.Get("/messages/notices")).AsArray());

        Assert.Equal(HttpStatusCode.NoContent, how switch
        {
            "read" => await grace.Post($"/messages/conversations/{direct}/read", new { to = said }),
            "deleted" => await ada.Post($"/messages/conversations/{direct}/messages/{said}/delete"),
            "blocked" => await grace.Post($"/messages/people/{ada.Id}/block"),
            "muted" => await grace.Post($"/messages/conversations/{direct}/mute", new { on = true }),
            _ => await grace.Post("/membership/messages", new { on = false }) is var status && (int)status < 300 ? HttpStatusCode.NoContent : status,
        });
        await Send(grace);

        var last = factory.Carrier.For(grace.Phone);
        Assert.Equal(2, last.Length);
        Assert.Equal((null, direct), (last[1].Telling.Message, last[1].Telling.Conversation));
        if (how != "off")
        {
            Assert.Empty((await grace.Get("/messages/notices")).AsArray());
        }
    }

    [Fact]
    public async Task A_muted_conversation_tells_nothing_until_it_is_not_muted()
    {
        NeedsPostgres();
        var (ada, grace, direct) = await Two();
        await grace.Post($"/messages/conversations/{direct}/mute", new { on = true });

        await ada.Say(direct, "Quietly.");
        await Send(grace);
        Assert.Empty(factory.Carrier.For(grace.Phone));
        // It is still there to read, and still new.
        var listed = Assert.Single((await grace.Get("/messages"))["conversations"]!.AsArray())!;
        Assert.Equal((true, 1L), (listed["muted"]!.GetValue<bool>(), listed["unread"]!.GetValue<long>()));

        await grace.Post($"/messages/conversations/{direct}/mute", new { on = false });
        var said = await ada.Say(direct, "Aloud.");
        await Send(grace);
        Assert.Equal(said, Assert.Single(factory.Carrier.For(grace.Phone)).Telling.Message);
        Assert.Equal(HttpStatusCode.NotFound, await grace.Post($"/messages/conversations/{Guid.NewGuid()}/mute", new { on = true }));
        Assert.Equal(HttpStatusCode.BadRequest, await grace.Post($"/messages/conversations/{direct}/mute"));
    }

    [Fact]
    public async Task Someone_can_have_no_messages_told_to_their_phones()
    {
        NeedsPostgres();
        var (ada, grace, direct) = await Two();
        Assert.True((await grace.Get("/messages/notify"))["on"]!.GetValue<bool>());
        await ada.Say(direct, "Before.");

        await grace.Post("/messages/notify", new { on = false });
        await ada.Say(direct, "After.");
        await Send(grace);

        Assert.False((await grace.Get("/messages/notify"))["on"]!.GetValue<bool>());
        Assert.Empty(factory.Carrier.For(grace.Phone));
    }

    [Fact]
    public async Task An_invitation_is_told_to_whoever_was_asked_and_not_once_it_is_answered()
    {
        NeedsPostgres();
        var (ada, grace, _) = await Two();
        async Task<Guid> Room(string name) => (await ada.Ask("/messages/rooms", new { name, open = false, invite = new[] { grace.Id } }))["id"]!.GetValue<Guid>();

        var room = await Room("Made-up walkers");
        await Send(grace);
        var told = Assert.Single(factory.Carrier.For(grace.Phone)).Telling;
        Assert.Equal((null, null), (told.Message, told.Conversation));
        var says = await grace.Get($"/phones/announcements/{told.Announcement}");
        Assert.Equal(("Made-up walkers", "Ada Made-Up invited you.", $"/rooms/{room}"),
            (says["title"]!.GetValue<string>(), says["text"]!.GetValue<string>(), says["path"]!.GetValue<string>()));
        Assert.Equal(HttpStatusCode.NotFound, await ada.Status($"/phones/announcements/{told.Announcement}"));

        // Declining ends it, and being asked again is told again.
        await grace.Post($"/messages/conversations/{room}/decline");
        Assert.Equal(HttpStatusCode.NotFound, await grace.Status($"/phones/announcements/{told.Announcement}"));
        await ada.Post($"/messages/conversations/{room}/invite", new { people = new[] { grace.Id } });
        await Send(grace);
        Assert.Equal(2, factory.Carrier.For(grace.Phone).Length);

        // One answered before the phone is told is not told.
        await grace.Post($"/messages/conversations/{await Room("Made-up readers")}/join");
        await Send(grace);
        Assert.Equal(2, factory.Carrier.For(grace.Phone).Length);
    }

    [Fact]
    public async Task What_is_new_in_News_and_Governance_is_told_once_by_day_to_whoever_wants_it()
    {
        NeedsPostgres();
        var grace = await new Neighbor(factory, "Grace Made-Up").Come();
        var linus = await new Neighbor(factory, "Linus Made-Up").Come();
        Assert.Equal("{\"messages\":true,\"news\":true,\"governance\":true}", (await linus.Get("/phones/wants")).ToJsonString());
        await linus.Post("/phones/wants", new { news = false });
        Assert.Equal("{\"messages\":true,\"news\":false,\"governance\":true}", (await linus.Get("/phones/wants")).ToJsonString());

        // Noon in Seattle, on a day of its own so no other test has anything on it.
        var noon = new DateTimeOffset(2041, 1, 14, 20, 0, 0, TimeSpan.Zero);
        var slug = $"made-up-{Guid.NewGuid():N}";
        await Sql("insert into stories (slug, day, source, glyph, headline, pieces, live, published_at) values ($1, '2041-01-14', 'management', 'mail', 'A made-up story.', '[]', true, $2)", slug, noon.UtcDateTime);
        await Sql("insert into meetings (held_on, kind, starts) values ('2041-01-15', 'board', '17:00') on conflict (held_on) do nothing");
        await Sql("delete from announcements where about = '2041-01-15'");
        await Sql("insert into meetings (held_on, kind, decided, changed_at) values ('2041-01-12', 'annual', '[]', $1) on conflict (held_on) do update set changed_at = excluded.changed_at", noon.UtcDateTime);
        await Sql("delete from announcements where about = '2041-01-12'");
        var look = factory.Services.GetRequiredService<Announcements>();
        async Task<string[]> Heard(Neighbor who)
        {
            await Send(who);
            var said = new List<string>();
            foreach (var (telling, _) in factory.Carrier.For(who.Phone))
            {
                var one = await who.Get($"/phones/announcements/{telling.Announcement}");
                said.Add($"{one["title"]}: {one["text"]} {one["path"]}");
            }
            return [.. said.Order()];
        }

        // At once it could still be taken back, and at night it waits.
        await look.LookAsync(noon.AddMinutes(1), Ct);
        await look.LookAsync(noon.AddHours(12), Ct);
        Assert.DoesNotContain(await Heard(grace), each => each.StartsWith("News", StringComparison.Ordinal));
        await look.LookAsync(noon.AddMinutes(10), Ct);
        await look.LookAsync(noon.AddMinutes(11), Ct);

        string[] governance = ["Annual meeting: The minutes from January 12 are in. /governance/meetings/2041-01-12", "Board meeting: Tomorrow at 5:00 PM. /governance/meetings/2041-01-15"];
        var (hers, his) = (await Heard(grace), await Heard(linus));
        Assert.Equal([.. governance, $"News: A made-up story. /news/{slug}"], hers);
        Assert.Equal(governance, his);
    }

    [Fact]
    public async Task A_phone_added_later_is_told_nothing_of_what_was_said_before()
    {
        NeedsPostgres();
        var ada = await new Neighbor(factory, "Ada Made-Up").Come(withPhone: false);
        var grace = await new Neighbor(factory, "Grace Made-Up").Come(withPhone: false);
        await ada.Say(await ada.Direct(grace), "Long ago.");

        await grace.Post("/phones", new { system = "ios", token = grace.Phone });
        await Send(grace);

        Assert.Empty(factory.Carrier.For(grace.Phone));
    }

    [Fact]
    public async Task A_phone_is_whoevers_signed_in_on_it_last_and_nobodys_once_they_sign_out()
    {
        NeedsPostgres();
        var (ada, grace, direct) = await Two();
        await ada.Say(direct, "For Grace.");
        var linus = await new Neighbor(factory, "Linus Made-Up").Come(withPhone: false);

        await linus.Post("/phones", new { system = "ios", token = grace.Phone });
        await Send(grace);
        await Send(linus);
        Assert.Empty(factory.Carrier.For(grace.Phone));

        // Only whoever's phone it is can have it forgotten.
        await grace.Post("/phones/forget", new { token = grace.Phone });
        await ada.Say(await ada.Direct(linus), "For Linus.");
        await Send(linus);
        Assert.Single(factory.Carrier.For(grace.Phone));
        await linus.Post("/phones/forget", new { token = grace.Phone });
        await ada.Say(await ada.Direct(linus), "Once more.");
        await Send(linus);
        Assert.Single(factory.Carrier.For(grace.Phone));
    }

    [Fact]
    public async Task A_reported_message_waits_for_an_admin_who_leaves_it_or_deletes_it()
    {
        NeedsPostgres();
        var (ada, grace, direct) = await Two();
        var (rude, fine) = (await ada.Say(direct, "Something unkind."), await ada.Say(direct, "Something else."));
        string Of(long message) => $"/messages/conversations/{direct}/messages/{message}/report";
        async Task<JsonNode?> Waiting(long message) => (await ada.Get("/admin/reports")).AsArray().FirstOrDefault(each => each!["message"]!.GetValue<long>() == message);
        var linus = await new Neighbor(factory, "Linus Made-Up").Come();

        // Only someone who can read it, and not whoever wrote it.
        Assert.Equal(HttpStatusCode.NotFound, await linus.Post(Of(rude)));
        Assert.Equal(HttpStatusCode.NotFound, await ada.Post(Of(rude)));
        Assert.Equal(HttpStatusCode.NotFound, await ada.Post($"/admin/reports/{rude}/delete"));
        Assert.Equal(HttpStatusCode.NoContent, await grace.Post(Of(rude)));
        Assert.Equal(HttpStatusCode.NoContent, await grace.Post(Of(rude)));
        Assert.Equal(HttpStatusCode.NoContent, await grace.Post(Of(fine)));

        var report = (await Waiting(rude))!;
        Assert.Equal(("Something unkind.", "Ada Made-Up", null, "[\"Grace Made-Up\"]"),
            (report["text"]!.GetValue<string>(), report["byName"]!.GetValue<string>(), report["room"]?.GetValue<string>(), report["reportedBy"]!.ToJsonString()));

        Assert.Equal(HttpStatusCode.NoContent, await ada.Post($"/admin/reports/{fine}/keep"));
        Assert.Equal(HttpStatusCode.NoContent, await ada.Post($"/admin/reports/{rude}/delete"));
        Assert.Null(await Waiting(fine));
        Assert.Null(await Waiting(rude));
        var left = await grace.Get($"/messages/conversations/{direct}");
        Assert.Equal("Something else.", Assert.Single(left["messages"]!.AsArray())!["text"]!.GetValue<string>());
    }

    [Fact]
    public async Task Ending_a_membership_forgets_its_phones()
    {
        NeedsPostgres();
        var (_, grace, _) = await Two();

        Assert.True(await factory.Services.GetRequiredService<Escala.Membership.MembershipStore>().EndAsync(grace.Id, Ct));

        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("select count(*) from phones where token = $1");
        command.Parameters.AddWithValue(grace.Phone);
        Assert.Equal(0L, await command.ExecuteScalarAsync(Ct));
    }

    [Fact]
    public async Task What_a_company_could_not_take_is_tried_again_and_a_phone_that_is_gone_is_forgotten()
    {
        NeedsPostgres();
        var (ada, grace, direct) = await Two();
        factory.Carrier.Answers[grace.Phone] = Handed.Later;
        await ada.Say(direct, "One.");
        // Sending makes it due and hands it over once; it then waits.
        await Send(grace);
        Assert.Single(factory.Carrier.For(grace.Phone));

        factory.Carrier.Answers[grace.Phone] = Handed.Gone;
        await Send(grace);
        Assert.Equal(2, factory.Carrier.For(grace.Phone).Length);
        await ada.Say(direct, "Two.");
        await Send(grace);
        Assert.Equal(2, factory.Carrier.For(grace.Phone).Length);
    }

    [Fact]
    public async Task Two_copies_of_the_service_never_have_the_same_telling()
    {
        NeedsPostgres();
        var (ada, grace, direct) = await Two();
        for (var i = 0; i < 20; i++)
        {
            await ada.Say(direct, $"Message {i}.");
        }
        await Sql("update tellings set due_at = now() - interval '1 second' where phone in (select id from phones where account_id = $1)", grace.Id);
        var store = factory.Services.GetRequiredService<PhoneStore>();

        var taken = (await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => store.TakeAsync(7, Ct)))).SelectMany(each => each).Where(each => each.Account == grace.Id).ToArray();

        Assert.NotEmpty(taken);
        Assert.Equal(taken.Length, taken.Select(each => each.Id).Distinct().Count());
        foreach (var telling in taken)
        {
            await store.DoneAsync(telling, Ct);
        }
    }

    [Fact]
    public async Task Taking_what_is_due_never_waits_for_someone_who_is_reading()
    {
        NeedsPostgres();
        var (ada, grace, direct) = await Two();
        await ada.Say(direct, "Being read.");
        await Sql("update tellings set due_at = now() - interval '1 second' where phone in (select id from phones where account_id = $1)", grace.Id);
        await using (var connection = await factory.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync(Ct))
        await using (await connection.BeginTransactionAsync(Ct))
        {
            await using var reading = new NpgsqlCommand("select 1 from notices where account_id = $1 for update", connection);
            reading.Parameters.AddWithValue(grace.Id);
            await reading.ExecuteNonQueryAsync(Ct);

            var taken = await factory.Services.GetRequiredService<PhoneStore>().TakeAsync(50, Ct).WaitAsync(TimeSpan.FromSeconds(5), Ct);

            Assert.DoesNotContain(taken, each => each.Account == grace.Id);
        }
        await Send(grace);
        Assert.Single(factory.Carrier.For(grace.Phone));
    }

    [Fact]
    public void Nothing_is_sent_until_a_company_is_set_up()
    {
        NeedsPostgres();
        using var off = new MessageTests.Factory();
        Assert.Empty(off.Services.GetServices<ICarrier>());
        Assert.DoesNotContain(off.Services.GetServices<IHostedService>(), each => each is PhoneSender);

        using var on = new MessageTests.Factory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Phones:Apple:App", "com.example.app");
            builder.UseSetting("Phones:Apple:Team", "TEAM");
            builder.UseSetting("Phones:Apple:KeyId", "KEY");
            builder.UseSetting("Phones:Apple:VaultKey", "https://made-up.vault.azure.net/keys/made-up");
        });
        Assert.Equal(Systems.Apple, Assert.Single(on.Services.GetServices<ICarrier>()).System);
        Assert.Contains(on.Services.GetServices<IHostedService>(), each => each is PhoneSender);
    }

    [Fact]
    public async Task The_sender_hears_of_a_message_and_tells_the_phone_by_itself()
    {
        NeedsPostgres();
        var (ada, grace, direct) = await Two();
        var sender = factory.Services.GetRequiredService<PhoneSender>();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        await sender.StartAsync(stop.Token);
        try
        {
            var said = await ada.Say(direct, "Hello.");
            // It looks for what else there is to tell too, which other tests may have left.
            bool Told() => factory.Carrier.For(grace.Phone).Any(each => each.Telling.Message == said);
            for (var i = 0; i < 100 && !Told(); i++)
            {
                await Task.Delay(100, Ct);
            }
            Assert.True(Told());
        }
        finally
        {
            await sender.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task With_nothing_to_tell_nothing_is_due()
    {
        NeedsPostgres();
        var store = factory.Services.GetRequiredService<PhoneStore>();
        await Sql("delete from tellings");

        Assert.Null(await store.NextAsync(Ct));

        var (ada, grace, direct) = await Two();
        await ada.Say(direct, "Hello.");
        Assert.InRange(Assert.NotNull(await store.NextAsync(Ct)), TimeSpan.FromTicks(1), PhoneStore.Grace);

        await Sql("update tellings set due_at = now() - interval '1 second'");
        Assert.Equal(TimeSpan.Zero, await store.NextAsync(Ct));
        await Send(grace);
    }

    [Fact]
    public async Task A_phone_is_kept_only_for_a_member_and_only_when_its_kind_is_set_up()
    {
        NeedsPostgres();
        var grace = await new Neighbor(factory, "Grace Made-Up").Come();
        var stranger = new Neighbor(factory, "Nobody Yet");

        Assert.Equal(HttpStatusCode.NotFound, await stranger.Post("/phones", new { system = "ios", token = stranger.Phone }));
        Assert.Equal(HttpStatusCode.BadRequest, await grace.Post("/phones", new { system = "ios", token = "../../elsewhere" }));
        Assert.Equal(HttpStatusCode.BadRequest, await grace.Post("/phones", new { system = "pager", token = grace.Phone }));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await grace.Post("/phones", new { system = "android", token = "a-made-up-token-for-android" }));
    }

    /// <summary>Stands in for a company's server: keeps what it was sent, and gives the answers it was given.</summary>
    private sealed class Server(params (HttpStatusCode Status, string Body)[] answers) : HttpMessageHandler
    {
        private readonly Queue<(HttpStatusCode Status, string Body)> answers = new(answers);
        public List<(HttpRequestMessage Request, JsonNode Body)> Got { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Got.Add((request, JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!));
            var (status, body) = answers.Dequeue();
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }

    private static Telling Of(string system, long? message) => new(1, Guid.NewGuid(), system, "abc123", false, Guid.NewGuid(), Guid.NewGuid(), message, 1);

    private static AppleCarrier Apple(Server server, ECDsa key) => new(new HttpClient(server),
        new AppleOptions { App = "com.example.app", Team = "TEAM", KeyId = "KEY" },
        (data, _) => Task.FromResult(key.SignData(data, HashAlgorithmName.SHA256)));

    [Fact]
    public async Task Apple_is_told_that_there_is_a_message_and_not_whose_or_what()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var server = new Server((HttpStatusCode.OK, ""), (HttpStatusCode.OK, ""));
        var carrier = Apple(server, key);
        var telling = Of(Systems.Apple, 7);

        Assert.Equal(Handed.Taken, (await carrier.HandAsync(telling, 3, Ct)).Handed);
        Assert.Equal(Handed.Taken, (await carrier.HandAsync(telling with { Message = null, Sandbox = true }, 0, Ct)).Handed);

        var (request, body) = server.Got[0];
        Assert.Equal("https://api.push.apple.com/3/device/abc123", request.RequestUri!.ToString());
        Assert.Equal(HttpVersion.Version20, request.Version);
        Assert.Equal(["alert"], request.Headers.GetValues("apns-push-type"));
        Assert.Equal(["com.example.app"], request.Headers.GetValues("apns-topic"));
        var expected = JsonNode.Parse($$$"""
            {"aps":{"alert":{"title":"Inside Escala","body":"You have a new message."},"badge":3,"sound":"default","thread-id":"{{{telling.Conversation}}}","mutable-content":1},
             "conversation":"{{{telling.Conversation}}}","message":7}
            """);
        Assert.True(JsonNode.DeepEquals(expected, body), body.ToJsonString());
        var token = request.Headers.Authorization!.Parameter!;
        var parts = token.Split('.');
        Assert.True(key.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), Base64UrlEncoder.DecodeBytes(parts[2]), HashAlgorithmName.SHA256));
        Assert.Contains("\"iss\":\"TEAM\"", Base64UrlEncoder.Decode(parts[1]));

        // Looking again is quiet, goes where a phone in development is reached, and uses the same token.
        var (quiet, again) = server.Got[1];
        Assert.Equal("api.sandbox.push.apple.com", quiet.RequestUri!.Host);
        Assert.Equal(["background"], quiet.Headers.GetValues("apns-push-type"));
        Assert.Equal(["5"], quiet.Headers.GetValues("apns-priority"));
        Assert.Equal("{\"content-available\":1}", again["aps"]!.ToJsonString());
        Assert.Equal(token, quiet.Headers.Authorization!.Parameter);
    }

    [Fact]
    public async Task The_companies_are_given_only_the_id_of_an_announcement()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var (apple, google) = (new Server((HttpStatusCode.OK, "")), new Server((HttpStatusCode.OK, "{}")));
        var telling = Of(Systems.Apple, null) with { Conversation = null, Announcement = Guid.NewGuid() };

        await Apple(apple, key).HandAsync(telling, 0, Ct);
        await Google(google).HandAsync(telling, 0, Ct);

        Assert.Equal(["alert"], apple.Got[0].Request.Headers.GetValues("apns-push-type"));
        var expected = JsonNode.Parse($$$"""
            {"aps":{"alert":{"title":"Inside Escala","body":"There’s something new."},"sound":"default","mutable-content":1},"announcement":"{{{telling.Announcement}}}"}
            """);
        Assert.True(JsonNode.DeepEquals(expected, apple.Got[0].Body), apple.Got[0].Body.ToJsonString());
        Assert.Equal($"{{\"announcement\":\"{telling.Announcement}\"}}", google.Got[0].Body["message"]!["data"]!.ToJsonString());
        Assert.Equal("HIGH", google.Got[0].Body["message"]!["android"]!["priority"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(HttpStatusCode.Gone, "Unregistered", Handed.Gone)]
    [InlineData(HttpStatusCode.BadRequest, "BadDeviceToken", Handed.Gone)]
    [InlineData(HttpStatusCode.Forbidden, "ExpiredProviderToken", Handed.Later)]
    [InlineData(HttpStatusCode.TooManyRequests, "TooManyRequests", Handed.Later)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "Shutdown", Handed.Later)]
    [InlineData(HttpStatusCode.BadRequest, "BadTopic", Handed.Refused)]
    public async Task What_Apple_answers_says_what_becomes_of_the_telling(HttpStatusCode status, string reason, Handed handed)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        Assert.Equal((handed, reason), await Apple(new Server((status, $"{{\"reason\":\"{reason}\"}}")), key).HandAsync(Of(Systems.Apple, 7), 1, Ct));
    }

    private static GoogleCarrier Google(Server server) => new(new HttpClient(server), new GoogleOptions { Project = "made-up" },
        new KeptToken(_ => Task.FromResult(("google-token", DateTimeOffset.UtcNow.AddHours(1)))));

    [Fact]
    public async Task Google_is_told_that_there_is_a_message_and_not_whose_or_what()
    {
        var server = new Server((HttpStatusCode.OK, "{}"));
        var telling = Of(Systems.Android, 7);

        Assert.Equal(Handed.Taken, (await Google(server).HandAsync(telling, 3, Ct)).Handed);

        var (request, body) = Assert.Single(server.Got);
        Assert.Equal("https://fcm.googleapis.com/v1/projects/made-up/messages:send", request.RequestUri!.ToString());
        Assert.Equal("Bearer google-token", request.Headers.Authorization!.ToString());
        var expected = JsonNode.Parse($$$$"""
            {"message":{"token":"abc123","data":{"conversation":"{{{{telling.Conversation}}}}","message":"7","new":"3"},"android":{"priority":"HIGH","ttl":"86400s"}}}
            """);
        Assert.True(JsonNode.DeepEquals(expected, body), body.ToJsonString());
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "NOT_FOUND", "UNREGISTERED", Handed.Gone)]
    [InlineData(HttpStatusCode.Forbidden, "PERMISSION_DENIED", "SENDER_ID_MISMATCH", Handed.Gone)]
    [InlineData(HttpStatusCode.TooManyRequests, "RESOURCE_EXHAUSTED", "QUOTA_EXCEEDED", Handed.Later)]
    [InlineData(HttpStatusCode.Unauthorized, "UNAUTHENTICATED", "THIRD_PARTY_AUTH_ERROR", Handed.Later)]
    [InlineData(HttpStatusCode.BadRequest, "INVALID_ARGUMENT", "INVALID_ARGUMENT", Handed.Refused)]
    public async Task What_Google_answers_says_what_becomes_of_the_telling(HttpStatusCode status, string general, string code, Handed handed)
    {
        var answer = $"{{\"error\":{{\"status\":\"{general}\",\"details\":[{{\"@type\":\"made-up\",\"errorCode\":\"{code}\"}}]}}}}";

        Assert.Equal((handed, code), await Google(new Server((status, answer))).HandAsync(Of(Systems.Android, 7), 1, Ct));
    }

    [Fact]
    public async Task Googles_token_is_got_with_the_services_own_identity()
    {
        var server = new Server(
            (HttpStatusCode.OK, "{\"access_token\":\"federated\"}"),
            (HttpStatusCode.OK, "{\"accessToken\":\"may-send\",\"expireTime\":\"2999-01-01T00:00:00Z\"}"));
        var options = new GoogleOptions { Project = "made-up", ServiceAccount = "sender@made-up.example", Provider = "//iam.googleapis.com/made-up", Scope = "api://made-up/.default" };
        var token = GoogleCarrier.TokenFor(new HttpClient(server), options, new Ours());

        Assert.Equal("may-send", await token.GetAsync(Ct));
        Assert.Equal("may-send", await token.GetAsync(Ct));

        Assert.Equal(2, server.Got.Count);
        Assert.Equal(("ours for api://made-up/.default", "//iam.googleapis.com/made-up"),
            (server.Got[0].Body["subjectToken"]!.GetValue<string>(), server.Got[0].Body["audience"]!.GetValue<string>()));
        Assert.Equal("Bearer federated", server.Got[1].Request.Headers.Authorization!.ToString());
        Assert.EndsWith("/sender@made-up.example:generateAccessToken", server.Got[1].Request.RequestUri!.ToString());
    }

    private sealed class Ours : Azure.Core.TokenCredential
    {
        public override Azure.Core.AccessToken GetToken(Azure.Core.TokenRequestContext asked, CancellationToken cancellationToken) =>
            new($"ours for {asked.Scopes[0]}", DateTimeOffset.UtcNow.AddHours(1));
        public override ValueTask<Azure.Core.AccessToken> GetTokenAsync(Azure.Core.TokenRequestContext asked, CancellationToken cancellationToken) =>
            new(GetToken(asked, cancellationToken));
    }
}
