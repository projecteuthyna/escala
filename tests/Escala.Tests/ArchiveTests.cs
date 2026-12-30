using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Escala.Accounts;
using Escala.Admin;
using Escala.Archive;
using Escala.Connector;
using Escala.Governance;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol;
using Xunit;

namespace Escala.Tests;

/// <summary>
/// The archive: what is kept of the records, who may see them, and what a
/// search finds. The records are made up, and so is the model: it knows only
/// that a leak and a drip are alike. Most of these need a real Postgres.
/// </summary>
public sealed class ArchiveTests(ArchiveTests.Factory factory) : IClassFixture<ArchiveTests.Factory>
{
    /// <summary>Meaning, for a test: one direction for each subject, so what is alike points the same way.</summary>
    public sealed class MadeUpMeaning : IMeaning
    {
        private static readonly string[][] Subjects = [["leak", "drip", "moisture"], ["kite"], ["dog", "pet"], ["paint"], ["piano"]];
        public bool Down { get; set; }
        public int Asked { get; private set; }

        public Task<float[][]> OfAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
        {
            Asked += texts.Count;
            return Down ? throw new HttpRequestException("down") : Task.FromResult(texts.Select(text =>
            {
                var meaning = new float[IMeaning.Size];
                meaning[^1] = 0.1f;
                for (var at = 0; at < Subjects.Length; at++)
                {
                    meaning[at] = Subjects[at].Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase)) ? 1 : 0;
                }
                return meaning;
            }).ToArray());
        }
    }

    public sealed class Factory : WebApplicationFactory<Program>
    {
        public GovernanceTests.KeptDocuments Documents { get; } = Records();
        public MadeUpMeaning Meaning { get; } = new();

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
                services.AddSingleton<IDocuments>(Documents);
                services.AddSingleton<IMeaning>(Meaning);
                services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, MessageTests.NamedSession>("test", null);
                services.PostConfigure<AuthenticationOptions>(o => o.DefaultAuthenticateScheme = "test");
            });
        }
    }

    private sealed record Made(string Code);
    private sealed record Paper(string Id, string Title, string? Date, string Kind, bool Blocked);
    private sealed record Hit(string Document, string Title, string? Date, string Kind, string? Href, int? Page, string? Heading, string Body);
    private sealed record Answer(Hit[] Found, bool Words);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Index(params (string Id, string Mark)[] entries) => JsonSerializer.Serialize(new
    {
        documents = entries.Select(e => new { id = e.Id, title = e.Id.EndsWith("agenda", StringComparison.Ordinal) ? "Agenda" : "Minutes", date = e.Id[..10], kind = e.Id.Contains("budget", StringComparison.Ordinal) ? "budget" : "board", mark = e.Mark }),
    });

    private static readonly (string, string)[] All = [("2031-04-01-board-agenda", "a"), ("2031-04-01-board-minutes", "a"), ("2031-05-06-board-minutes", "a"), ("2031-05-06-budget-minutes", "a")];

    private static GovernanceTests.KeptDocuments Records()
    {
        var records = new GovernanceTests.KeptDocuments();
        records.Kept["archive/index.json"] = Index(All);
        records.Kept["archive/text/2031-04-01-board-agenda.json"] = """[{"number":1,"text":"The Board will talk about kites in the attic and nothing else."}]""";
        records.Kept["archive/text/2031-04-01-board-minutes.json"] = """[{"number":1,"text":"The meeting was called to order in the attic by the stairs."},{"number":2,"text":"A made-up owner asked who would fix the drip above the attic stairs."}]""";
        records.Kept["archive/text/2031-05-06-board-minutes.json"] = """[{"number":3,"text":"The Board chose blue paint for the attic, at a cost of forty made-up dollars."}]""";
        records.Kept["archive/text/2031-05-06-budget-minutes.json"] = """[{"number":null,"text":"100.00 200.00 300.00 400.00 500.00 600.00 total 2100.00"}]""";
        records.Kept["archive/files/2031-04-01-board-minutes.pdf"] = "%PDF made-up minutes";
        records.Kept["site/declaration.html"] = """
            <article data-title="Made-up Declaration"><section data-kind="article" data-num="4" id="a4"><h2><span class="num">Article 4.</span> Upkeep</h2>
            <section data-kind="provision" data-num="4.1" id="s4.1"><h3><span class="num">4.1</span> Pets</h3><p>Every made-up dog has to be on a leash in the attic.</p>
            <section data-kind="item" data-num="a" id="s4.1.a"><p><span class="num">a)</span> A made-up cat doesn&rsquo;t need a leash anywhere.</p></section></section></section></article>
            """;
        return records;
    }

    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(MessageTests.Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    private Task Keep() => new ArchiveKeeper(factory.Services.GetRequiredService<ArchiveStore>(), factory.Documents, factory.Services.GetRequiredService<JobLog>(), NullLogger<ArchiveKeeper>.Instance, factory.Meaning).KeepAsync(Ct);

    private HttpClient SignedIn(bool admin = false)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(MessageTests.NamedSession.Header, $"{Guid.NewGuid()}|Ada {Guid.NewGuid():N}|{(admin ? "admin" : "resident")}");
        return client;
    }

    private async Task<HttpClient> Member()
    {
        NeedsPostgres();
        factory.Meaning.Down = false;
        factory.Documents.Kept["archive/index.json"] = Index(All);
        await Keep();
        var made = await (await SignedIn(admin: true).PostAsJsonAsync("/api/membership/kept/invitations", new { max = 1, note = "" }, Ct)).Content.ReadFromJsonAsync<Made>(Ct);
        var client = SignedIn();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/membership/invitation", new { code = made!.Code }, Ct)).StatusCode);
        return client;
    }

    private static async Task<Answer> Search(HttpClient client, string asked) =>
        (await client.GetFromJsonAsync<Answer>($"/api/governance/archive/search?q={Uri.EscapeDataString(asked)}", Ct))!;

    [Theory]
    [InlineData("")]
    [InlineData("/search?q=kites")]
    [InlineData("/files/2031-04-01-board-minutes")]
    public async Task Only_a_member_finds_the_archive(string path)
    {
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync($"/api/governance/archive{path}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SignedIn().GetAsync($"/api/governance/archive{path}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await Member()).GetAsync($"/api/governance/archive{path}", Ct)).StatusCode);
    }

    [Fact]
    public async Task The_meetings_documents_come_newest_first_and_open_as_they_are()
    {
        var member = await Member();
        var papers = (await member.GetFromJsonAsync<Paper[]>("/api/governance/archive", Ct))!;

        Assert.Equal(["2031-05-06-board-minutes", "2031-05-06-budget-minutes", "2031-04-01-board-agenda", "2031-04-01-board-minutes"], papers.Select(p => p.Id));
        var file = await member.GetAsync("/api/governance/archive/files/2031-04-01-board-minutes", Ct);
        Assert.Equal("application/pdf", file.Content.Headers.ContentType?.MediaType);
        Assert.Equal("%PDF made-up minutes", await file.Content.ReadAsStringAsync(Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync("/api/governance/archive/files/declaration", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync("/api/governance/archive/files/..%2Fsite%2Fdeclaration", Ct)).StatusCode);
    }

    [Fact]
    public async Task A_search_finds_what_means_the_same_in_other_words()
    {
        var answer = await Search(await Member(), "Who is looking into the leak?");

        Assert.False(answer.Words);
        Assert.Equal(("2031-04-01-board-minutes", 2), (answer.Found[0].Document, answer.Found[0].Page));
        Assert.Contains("drip", answer.Found[0].Body);
    }

    [Fact]
    public async Task A_governing_document_is_found_by_its_part_and_its_items_read_with_it()
    {
        var found = (await Search(await Member(), "dog")).Found[0];

        Assert.Equal(("declaration", "/governance/declaration#s4.1", "Section 4.1: Pets"), (found.Document, found.Href, found.Heading));
        Assert.Contains("A made-up cat doesn’t need a leash", found.Body);
    }

    [Fact]
    public async Task What_the_records_never_speak_of_is_not_found() =>
        Assert.Empty((await Search(await Member(), "piano")).Found);

    [Fact]
    public async Task With_no_model_the_words_are_looked_for()
    {
        var member = await Member();
        factory.Meaning.Down = true;
        var answer = await Search(member, "What color of paint was chosen?");
        factory.Meaning.Down = false;

        Assert.True(answer.Words);
        Assert.Equal("2031-05-06-board-minutes", answer.Found[0].Document);
    }

    [Theory]
    [InlineData("%20")]
    [InlineData("")]
    public async Task Nothing_asked_is_refused(string asked) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await (await Member()).GetAsync($"/api/governance/archive/search?q={asked}", Ct)).StatusCode);

    [Fact]
    public async Task Too_much_asked_is_refused() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await (await Member()).GetAsync($"/api/governance/archive/search?q={new string('a', 301)}", Ct)).StatusCode);

    [Fact]
    public async Task Only_what_has_changed_is_read_again_and_what_is_gone_goes()
    {
        var member = await Member();
        var before = factory.Meaning.Asked;
        await Keep();
        Assert.Equal(before, factory.Meaning.Asked);

        factory.Documents.Kept["archive/index.json"] = Index(All[1..]);
        await Keep();
        Assert.DoesNotContain("2031-04-01-board-agenda", (await member.GetFromJsonAsync<Paper[]>("/api/governance/archive", Ct))!.Select(p => p.Id));

        // A list that can't be read takes nothing away.
        factory.Documents.Kept.Remove("archive/index.json");
        await Keep();
        Assert.Equal(3, (await member.GetFromJsonAsync<Paper[]>("/api/governance/archive", Ct))!.Length);
    }

    [Fact]
    public async Task A_blocked_document_is_listed_and_neither_opens_nor_is_found()
    {
        const string minutes = "2031-04-01-board-minutes";
        var member = await Member();
        var tools = ActivatorUtilities.CreateInstance<ArchiveTools>(factory.Services);
        async Task<HttpStatusCode> Opened() => (await member.GetAsync($"/api/governance/archive/files/{minutes}", Ct)).StatusCode;
        try
        {
            // One wrong name, and nothing is changed.
            await Assert.ThrowsAsync<McpException>(() => tools.BlockAsync([minutes, "2031-04-01-board-kites"], Ct));
            await Assert.ThrowsAsync<McpException>(() => tools.BlockAsync([], Ct));
            Assert.Equal(HttpStatusCode.OK, await Opened());

            await tools.BlockAsync([minutes, minutes], Ct);
            Assert.Equal(HttpStatusCode.NotFound, await Opened());
            Assert.Equal([minutes], (await member.GetFromJsonAsync<Paper[]>("/api/governance/archive", Ct))!.Where(p => p.Blocked).Select(p => p.Id));
            Assert.Equal([minutes], (await tools.RecordsAsync(2031, true, Ct)).Select(r => r.Id));
            Assert.DoesNotContain((await Search(member, "Who is looking into the leak?")).Found, f => f.Document == minutes);
            factory.Meaning.Down = true;
            Assert.DoesNotContain((await Search(member, "drip")).Found, f => f.Document == minutes);
            factory.Meaning.Down = false;

            // It stays blocked when the document leaves the list and comes back.
            factory.Documents.Kept["archive/index.json"] = Index([.. All.Where(e => e.Item1 != minutes)]);
            await Keep();
            factory.Documents.Kept["archive/index.json"] = Index(All);
            await Keep();
            Assert.Equal(HttpStatusCode.NotFound, await Opened());
        }
        finally
        {
            factory.Meaning.Down = false;
            await tools.UnblockAsync([minutes], Ct);
        }
        Assert.Equal(HttpStatusCode.OK, await Opened());
        Assert.Equal(minutes, (await Search(member, "Who is looking into the leak?")).Found[0].Document);
    }

    [Fact]
    public void Figures_are_not_passages_and_lines_are_put_back_together()
    {
        Assert.Empty(Passages.OfPage(1, "100.00 200.00 300.00 400.00 500.00\nTotal 1,500.00"));
        Assert.Empty(Passages.OfPage(1, "E L EV A T OR\nN E W S\nATTIC\nW O R K IS\nST AIR"));
        var passage = Assert.Single(Passages.OfPage(4, "The made-up Board talked for a long time about the attic, its stairs and everything that\nis kept there.\n• Kites are kept by the window."));
        Assert.Equal("The made-up Board talked for a long time about the attic, its stairs and everything that is kept there.\n• Kites are kept by the window.", passage.Body);
        Assert.Equal(4, passage.Page);
    }

    [Fact]
    public void A_long_page_is_cut_between_sentences()
    {
        var sentence = "The made-up Board talked about the attic and its many stairs again. ";
        var passages = Passages.OfPage(1, string.Concat(Enumerable.Repeat(sentence, 40))).ToArray();

        Assert.True(passages.Length > 3);
        Assert.All(passages, p => Assert.EndsWith("again.", p.Body));
        Assert.All(passages, p => Assert.True(p.Body.Split(' ').Length <= 110));
    }
}
