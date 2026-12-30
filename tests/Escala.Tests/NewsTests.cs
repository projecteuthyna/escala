using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Escala.Accounts;
using Escala.Connector;
using Escala.Governance;
using Escala.News;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using Npgsql;
using Xunit;

namespace Escala.Tests;

/// <summary>
/// The stories in News: what the connector keeps, and who is shown it. The
/// stories and the people are made up. These need a real Postgres, which
/// ESCALA_TEST_POSTGRES names, as the build does.
/// </summary>
public sealed class NewsTests(NewsTests.Factory factory) : IClassFixture<NewsTests.Factory>
{
    private const string Paper = "mail/2031/2031-05-06 A made-up message/The Kite Gazette (2).pdf";

    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("SignIn:ClientSecret", "not-a-secret");
            if (!string.IsNullOrEmpty(MessageTests.Factory.Postgres))
            {
                builder.UseSetting("Database:ConnectionString", MessageTests.Factory.Postgres);
            }
            var record = new GovernanceTests.KeptDocuments();
            record.Kept[Paper] = "%PDF a made-up newsletter";
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IAccountDirectory>(new SignInTests.RecordingDirectory());
                services.AddKeyedSingleton<IDocuments>(DocumentOptions.Record, record);
                services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, MessageTests.NamedSession>("test", null);
                services.PostConfigure<AuthenticationOptions>(o => o.DefaultAuthenticateScheme = "test");
            });
        }
    }

    private sealed record Made(string Code);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(MessageTests.Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    private NewsTools Tools() => ActivatorUtilities.CreateInstance<NewsTools>(factory.Services);

    private static string Name() => $"kites-{Guid.NewGuid():N}";

    private static readonly Piece[] Words = [new("text", "Kites", ["Kites are allowed on the roof.", "Bring your own string."])];

    private HttpClient SignedIn(bool admin = false)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(MessageTests.NamedSession.Header, $"{Guid.NewGuid()}|Ada {Guid.NewGuid():N}|{(admin ? "admin" : "resident")}");
        return client;
    }

    private async Task<HttpClient> Member(bool admin = false)
    {
        var made = await (await SignedIn(admin: true).PostAsJsonAsync("/api/membership/kept/invitations", new { max = 1, note = "" }, Ct)).Content.ReadFromJsonAsync<Made>(Ct);
        var client = SignedIn(admin);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/membership/invitation", new { code = made!.Code }, Ct)).StatusCode);
        return client;
    }

    private static async Task<HttpStatusCode> Status(HttpClient client, string path) => (await client.GetAsync($"/api/news{path}", Ct)).StatusCode;

    private static async Task<bool> Lists(HttpClient client, string slug) =>
        (await client.GetFromJsonAsync<JsonElement[]>("/api/news", Ct))!.Any(s => s.GetProperty("slug").GetString() == slug);

    [Fact]
    public async Task A_new_story_is_a_draft_that_only_an_admin_sees_until_it_is_published()
    {
        NeedsPostgres();
        var (slug, tools) = (Name(), Tools());
        var (member, admin) = (await Member(), await Member(admin: true));

        var saved = await tools.SaveStoryAsync(slug, "2031-05-06", "Fly a kite.", pieces: Words, documents: [new("The Kite Gazette", Paper)], cancellationToken: Ct);
        Assert.False(saved.Live);
        Assert.Equal($"https://insideescala.com/news/{slug}", saved.Page);
        Assert.False(await Lists(member, slug));
        Assert.Equal(HttpStatusCode.NotFound, await Status(member, $"/{slug}"));
        Assert.Equal(HttpStatusCode.NotFound, await Status(member, $"/{slug}/documents/0"));
        Assert.True(await Lists(admin, slug));
        Assert.True((await admin.GetFromJsonAsync<JsonElement>($"/api/news/{slug}", Ct)).GetProperty("draft").GetBoolean());

        await tools.PublishStoryAsync(slug, Ct);
        Assert.True(await Lists(member, slug));
        var read = await member.GetFromJsonAsync<JsonElement>($"/api/news/{slug}", Ct);
        Assert.Equal(("Fly a kite.", "2031-05-06", false), (read.GetProperty("headline").GetString(), read.GetProperty("day").GetString(), read.GetProperty("draft").GetBoolean()));
        Assert.Equal("Bring your own string.", read.GetProperty("pieces")[0].GetProperty("words")[1].GetString());
        Assert.Equal("The Kite Gazette", read.GetProperty("documents")[0].GetString());
        // Where a document is kept is nobody's business but ours.
        Assert.DoesNotContain("mail/", read.GetRawText());
        Assert.Equal("%PDF a made-up newsletter", await member.GetStringAsync($"/api/news/{slug}/documents/0", Ct));
        Assert.Equal(HttpStatusCode.NotFound, await Status(member, $"/{slug}/documents/1"));

        await tools.UnpublishStoryAsync(slug, Ct);
        Assert.Equal(HttpStatusCode.NotFound, await Status(member, $"/{slug}"));
    }

    [Fact]
    public async Task News_is_for_members()
    {
        NeedsPostgres();
        var slug = Name();
        await Tools().SaveStoryAsync(slug, "2031-05-06", "Fly a kite.", pieces: Words, documents: [new("The Kite Gazette", Paper)], cancellationToken: Ct);
        await Tools().PublishStoryAsync(slug, Ct);

        foreach (var client in new[] { factory.CreateClient(), SignedIn(), SignedIn(admin: true) })
        {
            Assert.Equal(HttpStatusCode.NotFound, await Status(client, ""));
            Assert.Equal(HttpStatusCode.NotFound, await Status(client, $"/{slug}"));
            Assert.Equal(HttpStatusCode.NotFound, await Status(client, $"/{slug}/documents/0"));
        }
    }

    [Fact]
    public async Task Saving_changes_only_what_is_given_and_keeps_what_there_was()
    {
        NeedsPostgres();
        var (slug, tools) = (Name(), Tools());
        await tools.SaveStoryAsync(slug, "2031-05-06", "Fly a kite.", "From the roof.", "bell", Words, origin: "mail/2031/a-made-up-message", cancellationToken: Ct);
        await tools.PublishStoryAsync(slug, Ct);

        var changed = await tools.SaveStoryAsync(slug, headline: " Fly two kites. ", line: "", cancellationToken: Ct);
        Assert.Equal(("Fly two kites.", null, "bell", "2031-05-06", true), (changed.Headline, changed.Line, changed.Glyph, changed.Day, changed.Live));
        var kept = await tools.StoryAsync(slug, Ct);
        Assert.Equal(Words[0].Words!, kept.Pieces[0].Words!);
        Assert.Contains(await tools.StoriesAsync(Ct), s => s.Slug == slug && s.Origin == "mail/2031/a-made-up-message");

        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("select story->>'headline' || ' ' || (story->>'live') from story_versions where slug = $1 order by id");
        command.Parameters.AddWithValue(slug);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        var before = new List<string>();
        while (await reader.ReadAsync(Ct))
        {
            before.Add(reader.GetString(0));
        }
        Assert.Equal(["Fly a kite. false", "Fly a kite. true"], before);
    }

    [Fact]
    public async Task A_newsletter_and_a_letter_are_kept_as_they_were_written()
    {
        NeedsPostgres();
        var (slug, tools) = (Name(), Tools());
        var day = new DateOnly(2031, 5, 6);
        await tools.SaveStoryAsync(slug, "2031-05-06", "The kite newsletter", pieces:
        [
            new("text", "Hello", ["Write to us."], Contacts: [new("Ada", "Kites", "ada@example.com")]),
            new("dates", "Coming up", Dates: [new(day, "Kite day", Time: "3 to 5 PM", Place: "The Attic", Page: "/governance/meetings/2031-05-06"), new(day, "Kite week", Until: day.AddDays(6))]),
            new("schedule", "At the desk", Days: [new(day, ["Ada", "Grace"])]),
            new("contacts", "Call us", Contacts: [new("The desk", Phone: "206.555.0100")]),
        ], cancellationToken: Ct);
        var kept = (await tools.StoryAsync(slug, Ct)).Pieces;
        Assert.Equal(["text", "dates", "schedule", "contacts"], kept.Select(p => p.Kind));
        Assert.Equal((day.AddDays(6), "3 to 5 PM"), (kept[1].Dates![1].Until, kept[1].Dates![0].Time));
        Assert.Equal(["Ada", "Grace"], kept[2].Days![0].Names);

        await tools.SaveStoryAsync(slug, pieces: [new("letter", Words: ["Dear neighbors,", " Where ", "Kites are here."], Signed: ["Sincerely,", "Ada"], Headings: ["Where"])], cancellationToken: Ct);
        var letter = Assert.Single((await tools.StoryAsync(slug, Ct)).Pieces);
        Assert.Equal(["Sincerely,", "Ada"], letter.Signed!);
        Assert.Equal(["Where"], letter.Headings!);
        Assert.Equal("Where", letter.Words![1]);
    }

    [Fact]
    public async Task What_a_story_cannot_be_is_refused_and_nothing_is_kept()
    {
        NeedsPostgres();
        var tools = Tools();
        var slug = Name();
        async Task Refused(Piece[]? pieces = null, string? day = "2031-05-06", string? headline = "Fly a kite.", string? glyph = null, Attached[]? documents = null, string? called = null) =>
            await Assert.ThrowsAsync<McpException>(() => tools.SaveStoryAsync(called ?? slug, day, headline, glyph: glyph, pieces: pieces ?? Words, documents: documents, cancellationToken: Ct));

        await Refused(called: "Not A Slug");
        await Refused(day: null);
        await Refused(day: "May 6");
        await Refused(headline: " ");
        await Refused(glyph: "kite");
        await Refused(pieces: []);
        await Refused(pieces: [new("poem", Words: ["Kites."])]);
        await Refused(pieces: [new("text", "No words")]);
        await Refused(pieces: [new("text", Words: [" "])]);
        await Refused(pieces: [new("text", Words: ["Kites."], Signed: ["Ada"])]);
        await Refused(pieces: [new("letter", Words: ["Kites."], Headings: ["Strings"])]);
        await Refused(pieces: [new("text", Words: ["Kites."], Headings: ["Kites."])]);
        await Refused(pieces: [new("letter", Words: ["One."]), new("letter", Words: ["Two."])]);
        await Refused(pieces: [new("dates", "Backwards", Dates: [new(new(2031, 5, 6), "Kites", Until: new(2031, 5, 5))])]);
        await Refused(pieces: [new("dates", "Elsewhere", Dates: [new(new(2031, 5, 6), "Kites", Page: "https://example.com")])]);
        await Refused(pieces: [new("dates", "Elsewhere", Dates: [new(new(2031, 5, 6), "Kites", Page: "//example.com")])]);
        await Refused(pieces: [new("schedule", "Twice", Days: [new(new(2031, 5, 6), ["Ada"]), new(new(2031, 5, 6), ["Grace"])])]);
        await Refused(pieces: [new("contacts", "Call us", Contacts: [new("Ada", Email: "not an address")])]);
        await Refused(documents: [new("Nowhere", "mail/2031/nothing-here.pdf")]);
        await Refused(documents: [new("Up", "mail/../documents/kites.pdf")]);
        await Refused(documents: [new("Not a PDF", "mail/2031/message.html")]);
        await Assert.ThrowsAsync<McpException>(() => tools.StoryAsync(slug, Ct));
        await Assert.ThrowsAsync<McpException>(() => tools.PublishStoryAsync(slug, Ct));
    }

    private static async Task<bool> Dot(HttpClient client) => (await client.GetFromJsonAsync<JsonElement>("/api/me", Ct)).GetProperty("news").GetBoolean();

    private static async Task<bool> New(HttpClient client, string slug) =>
        (await client.GetFromJsonAsync<JsonElement[]>("/api/news", Ct))!.Single(s => s.GetProperty("slug").GetString() == slug).GetProperty("new").GetBoolean();

    private static async Task Open(HttpClient client) => Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/news/opened", null, Ct)).StatusCode);

    [Fact]
    public async Task A_member_is_told_of_what_came_out_since_they_last_opened_the_news()
    {
        NeedsPostgres();
        var (first, second, tools) = (Name(), Name(), Tools());
        var (member, other) = (await Member(), await Member());
        await tools.SaveStoryAsync(first, "2031-05-06", "Fly a kite.", pieces: Words, cancellationToken: Ct);
        await tools.PublishStoryAsync(first, Ct);

        // Someone who has never opened it is told there is some, and not that each of them is new.
        Assert.True(await Dot(member));
        Assert.False(await New(member, first));
        await Open(member);
        Assert.False(await Dot(member));

        // A draft is not out, and one that is out counts from when it came out, whatever its day.
        await tools.SaveStoryAsync(second, "2030-01-01", "An old kite.", pieces: Words, cancellationToken: Ct);
        Assert.False(await Dot(member));
        await tools.PublishStoryAsync(second, Ct);
        Assert.True(await Dot(member));
        Assert.Equal((true, false), (await New(member, second), await New(member, first)));
        await Open(member);
        Assert.Equal((false, false), (await Dot(member), await New(member, second)));

        // Neither a change nor taking it down and putting it back makes it new again.
        await tools.SaveStoryAsync(second, line: "Still flying.", cancellationToken: Ct);
        await tools.UnpublishStoryAsync(second, Ct);
        await tools.PublishStoryAsync(second, Ct);
        Assert.False(await Dot(member));
        // What one has opened says nothing of another.
        Assert.True(await Dot(other));
    }

    [Fact]
    public async Task Only_a_member_is_told_or_can_say_they_opened_it()
    {
        NeedsPostgres();
        var slug = Name();
        await Tools().SaveStoryAsync(slug, "2031-05-06", "Fly a kite.", pieces: Words, cancellationToken: Ct);
        await Tools().PublishStoryAsync(slug, Ct);
        Assert.False(await Dot(SignedIn()));
        foreach (var client in new[] { factory.CreateClient(), SignedIn() })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/news/opened", null, Ct)).StatusCode);
        }
    }
}
