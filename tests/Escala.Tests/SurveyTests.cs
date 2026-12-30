using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Escala.Accounts;
using Escala.Admin;
using Escala.Surveys;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace Escala.Tests;

/// <summary>What a survey may ask, what it accepts, and who may see the results: the rules that need no database.</summary>
public sealed class SurveyRulesTests
{
    /// <summary>The first survey, as the site asks it.</summary>
    internal static readonly string FirstSurveyJson = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "surveys", "resident-app.json"));
    internal static readonly SurveyDefinition FirstSurvey = SurveyRules.Read(FirstSurveyJson)!;

    private static JsonObject? Check(object given) => SurveyRules.Check(FirstSurvey, JsonSerializer.SerializeToElement(given));

    private static object With(string wants = "", string[]? picked = null, string other = "", string most = "") =>
        new Dictionary<string, object> { ["wants"] = wants, ["uses"] = new { picked = picked ?? [], other }, ["most"] = most };

    [Fact]
    public void The_first_survey_is_one_the_site_can_ask()
    {
        Assert.Equal("An app for Escala residents?", FirstSurvey.Title);
        Assert.Equal(["wants", "uses", "most", "in-the-way", "else"], FirstSurvey.Questions.Select(q => q.Id));
        Assert.Equal(4, FirstSurvey.Steps.Length);
        // Written out and read back, it asks the same.
        Assert.Equal(SurveyRules.Write(FirstSurvey), SurveyRules.Write(SurveyRules.Read(SurveyRules.Write(FirstSurvey))!));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"title":"","steps":[{"questions":[{"id":"a","kind":"written","ask":"A?"}]}]}""")]
    [InlineData("""{"title":"T","steps":[]}""")]
    [InlineData("""{"title":"T","steps":[{"questions":[{"id":"a","kind":"essay","ask":"A?"}]}]}""")]
    [InlineData("""{"title":"T","steps":[{"questions":[{"id":"A b","kind":"written","ask":"A?"}]}]}""")]
    [InlineData("""{"title":"T","steps":[{"questions":[{"id":"a","kind":"written","ask":"A?"},{"id":"a","kind":"written","ask":"B?"}]}]}""")]
    [InlineData("""{"title":"T","steps":[{"questions":[{"id":"a","kind":"choose-any","ask":"A?"}]}]}""")]
    [InlineData("""{"title":"T","steps":[{"questions":[{"id":"a","kind":"choose-any","ask":"A?","options":[{"id":"none","label":"N"}]}]}]}""")]
    [InlineData("""{"title":"T","steps":[{"questions":[{"id":"a","kind":"choose-one","ask":"A?","from":"later"}]}]}""")]
    [InlineData("""{"title":"T","steps":[{"questions":[{"id":"a","kind":"written","ask":"A?"},{"id":"b","kind":"choose-one","ask":"B?","from":"a"}]}]}""")]
    public void A_definition_the_site_could_not_ask_is_refused(string json)
    {
        Assert.Null(SurveyRules.Read(json));
    }

    [Fact]
    public void Answers_the_page_could_send_are_kept_trimmed_one_entry_for_each_question()
    {
        var kept = Check(With("  A walking group. ", ["events", "board"], " A book swap ", "board"))!;

        Assert.Equal("A walking group.", kept["wants"]!.GetValue<string>());
        Assert.Equal("A book swap", kept["uses"]!["other"]!.GetValue<string>());
        Assert.Equal(["events", "board"], kept["uses"]!["picked"]!.AsArray().Select(p => p!.GetValue<string>()));
        Assert.Equal("board", kept["most"]!.GetValue<string>());
        Assert.Equal("", kept["in-the-way"]!.GetValue<string>());
        Assert.Equal(5, kept.Count);
    }

    [Fact]
    public void Nothing_answered_is_still_a_survey_the_page_could_send()
    {
        var kept = Check(new { });

        Assert.NotNull(kept);
        Assert.False(SurveyRules.Any(kept));
        Assert.True(SurveyRules.Any(Check(With(other: "A book swap"))!));
    }

    [Fact]
    public void Answers_the_page_could_not_send_are_refused()
    {
        Assert.Null(SurveyRules.Check(FirstSurvey, JsonSerializer.SerializeToElement("answers")));
        Assert.Null(Check(new { parking = "free" }));
        Assert.Null(Check(new { wants = 7 }));
        Assert.Null(Check(With(picked: ["free-parking"])));
        Assert.Null(Check(With(picked: ["none", "events"])));
        Assert.Null(Check(With(picked: ["none"], other: "A book swap")));
        Assert.Null(Check(With(picked: ["events"], most: "board")));
        Assert.Null(Check(With(picked: ["events"], most: "written")));
        Assert.Null(Check(With(picked: ["none"], most: "none")));
        Assert.Null(Check(With(most: "other")));
        Assert.Null(Check(With(wants: new string('a', SurveyRules.LongText + 1))));
        Assert.Null(Check(With(other: new string('a', SurveyRules.ShortText + 1))));
    }

    [Fact]
    public void What_was_written_in_and_what_was_written_first_can_matter_most()
    {
        Assert.NotNull(Check(With(other: "A book swap", most: "other")));
        Assert.NotNull(Check(With(wants: "A walking group.", picked: ["events"], most: "written")));
    }

    [Fact]
    public void An_address_is_named_by_its_network()
    {
        Assert.Equal(SourceNamer.Network(IPAddress.Parse("2001:db8:1:2::1")), SourceNamer.Network(IPAddress.Parse("2001:db8:1:2:ffff::9")));
        Assert.NotEqual(SourceNamer.Network(IPAddress.Parse("2001:db8:1:2::1")), SourceNamer.Network(IPAddress.Parse("2001:db8:1:3::1")));
        Assert.Equal(SourceNamer.Network(IPAddress.Parse("203.0.113.7")), SourceNamer.Network(IPAddress.Parse("::ffff:203.0.113.7")));
        Assert.NotEqual(SourceNamer.Network(IPAddress.Parse("203.0.113.7")), SourceNamer.Network(IPAddress.Parse("203.0.113.8")));
    }

    [Fact]
    public void Results_are_for_admins_and_no_others()
    {
        static ClaimsPrincipal Person(string[] roles, bool signedIn = true) => new(new ClaimsIdentity(
            roles.Select(role => new Claim(SignIn.Claims.Role, role)), signedIn ? "test" : null));

        Assert.True(Access.MayAdminister(Person(["Admin"])));
        Assert.True(Access.MayAdminister(Person(["Resident", "Admin"])));
        Assert.False(Access.MayAdminister(Person(["Resident"])));
        Assert.False(Access.MayAdminister(Person(["admin"])));
        Assert.False(Access.MayAdminister(Person([])));
        Assert.False(Access.MayAdminister(Person(["Admin"], signedIn: false)));
    }
}

/// <summary>
/// The survey, the suggestion box and the results, end to end. Runs against a
/// real Postgres when ESCALA_TEST_POSTGRES names one, as the build does.
/// </summary>
public sealed class SurveyTests(SurveyTests.Factory factory) : IClassFixture<SurveyTests.Factory>
{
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
                services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, SignInTests.HeaderSession>("test", null);
                services.PostConfigure<AuthenticationOptions>(o => o.DefaultAuthenticateScheme = "test");
            });
        }

        /// <summary>The surveys the tests take: the first one, open; one that has closed; and a draft.</summary>
        public async Task KeepSurveysAsync(CancellationToken cancellationToken)
        {
            var store = Services.GetRequiredService<SurveyStore>();
            foreach (var (slug, state) in new[] { (Open, SurveyStore.Open), (Closed, SurveyStore.Closed), (Draft, SurveyStore.Draft) })
            {
                await store.KeepSurveyAsync(slug, SurveyRulesTests.FirstSurvey, cancellationToken);
                await store.SetStateAsync(slug, state, cancellationToken);
            }
        }
    }

    private const string Open = SurveyEndpoints.FirstSurvey;
    private const string Closed = "test-closed";
    private const string Draft = "test-draft";
    private const string Send = $"/api/surveys/{Open}/answers";

    private sealed record Asked(string Slug, string State, bool Taken);
    private sealed record Listed(string Slug, string Title, string State, bool Taken);
    private sealed record Me(string Name, string Email, bool Admin);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static int nextAddress;

    /// <summary>A browser at an address of its own, so one test's sending doesn't count against another's.</summary>
    private HttpClient Browser(string? signedInAs = null, string? address = null)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        var n = Interlocked.Increment(ref nextAddress);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", address ?? $"198.51.{Random.Shared.Next(256)}.{n % 256}");
        if (signedInAs is not null)
        {
            client.DefaultRequestHeaders.Add("X-Test-Signed-In", signedInAs);
        }
        return client;
    }

    private static object Sample(string marker) => new Dictionary<string, object>
    {
        ["wants"] = $"A walking group. {marker}",
        ["uses"] = new { picked = new[] { "events", "board" }, other = "A book swap" },
        ["most"] = "board",
        ["in-the-way"] = "Nobody knows who to ask.",
    };

    private async Task NeedsPostgres()
    {
        Assert.SkipWhen(string.IsNullOrEmpty(Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");
        await factory.KeepSurveysAsync(Ct);
    }

    private static string Wants(KeptAnswers kept) => kept.Answers["wants"]!.GetValue<string>();

    private async Task<SurveyResults> Results() => (await Browser("ada").GetFromJsonAsync<SurveyResults>($"/api/results/surveys/{Open}", Ct))!;
    private async Task<Overview> Everything() => (await Browser("ada").GetFromJsonAsync<Overview>("/api/results", Ct))!;

    [Fact]
    public async Task A_survey_sent_is_kept_and_the_browser_is_remembered()
    {
        await NeedsPostgres();
        var marker = Guid.NewGuid().ToString();

        var response = await Browser().PostAsJsonAsync(Send, Sample(marker), Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith($"escala.survey.{Open}=1;", StringComparison.Ordinal));
        var results = await Results();
        var kept = Assert.Single(results.Answers, a => Wants(a).Contains(marker));
        Assert.Equal(["events", "board"], kept.Answers["uses"]!["picked"]!.AsArray().Select(p => p!.GetValue<string>()));
        Assert.Equal("board", kept.Answers["most"]!.GetValue<string>());
        Assert.Contains(results.Tallies.Single(t => t.Question == "uses").Counts, t => t.Key == "other" && t.Count >= 1);
        Assert.Contains(results.Tallies.Single(t => t.Question == "most").Counts, t => t.Key == "board" && t.Count >= 1);
        Assert.DoesNotContain(results.Tallies, t => t.Question == "wants");
    }

    [Fact]
    public async Task A_survey_with_nothing_answered_is_taken_and_not_kept()
    {
        await NeedsPostgres();
        var before = (await Results()).Responses;

        var response = await Browser().PostAsJsonAsync(Send, new { }, Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith($"escala.survey.{Open}=1;", StringComparison.Ordinal));
        Assert.Equal(before, (await Results()).Responses);
    }

    [Fact]
    public async Task Answers_the_page_could_not_send_are_refused()
    {
        await NeedsPostgres();

        var response = await Browser().PostAsJsonAsync(Send, new { uses = new { picked = new[] { "free-parking" } } }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_source_that_sends_too_much_is_refused_and_the_log_says_so()
    {
        await NeedsPostgres();
        var address = $"203.0.113.{Random.Shared.Next(256)}";
        var marker = Guid.NewGuid().ToString();
        var limit = SurveyStore.DailyLimit(SurveyStore.SurveyKind);
        var before = (await Everything()).Sources;
        for (var sent = 0; sent < limit; sent++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await Browser(address: address).PostAsJsonAsync(Send, Sample(marker), Ct)).StatusCode);
        }

        var refused = await Browser(address: address).PostAsJsonAsync(Send, Sample(marker), Ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.False(refused.Headers.Contains("Set-Cookie"));
        Assert.Equal(limit, (await Results()).Answers.Count(a => Wants(a).Contains(marker)));
        Assert.Contains((await Everything()).Sources, s => s.Surveys >= limit && s.Refused >= 1 && !before.Any(b => b.Source == s.Source && b.Refused == s.Refused));
        // Another address is not held to this one's count.
        Assert.Equal(HttpStatusCode.NoContent, (await Browser().PostAsJsonAsync(Send, Sample(marker), Ct)).StatusCode);
    }

    [Fact]
    public async Task A_blocked_source_can_send_nothing_until_it_is_unblocked()
    {
        await NeedsPostgres();
        var address = $"192.0.2.{Random.Shared.Next(256)}";
        var marker = Guid.NewGuid().ToString();
        var known = (await Everything()).Sources.Select(s => s.Source).ToHashSet();
        await Browser(address: address).PostAsJsonAsync("/api/notes", new { note = $"First. {marker}" }, Ct);
        var source = (await Everything()).Sources.First(s => !known.Contains(s.Source) && s.Notes == 1).Source;

        Assert.Equal(HttpStatusCode.NoContent, (await Browser("ada").PostAsync($"/api/results/sources/{source}/block", null, Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Browser(address: address).PostAsJsonAsync("/api/notes", new { note = $"Second. {marker}" }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Browser(address: address).PostAsJsonAsync(Send, Sample(marker), Ct)).StatusCode);
        var blocked = (await Everything()).Sources.Single(s => s.Source == source);
        Assert.True(blocked.Blocked);
        Assert.Equal(2, blocked.Refused);

        await Browser("ada").PostAsync($"/api/results/sources/{source}/unblock", null, Ct);

        Assert.Equal(HttpStatusCode.NoContent, (await Browser(address: address).PostAsJsonAsync("/api/notes", new { note = $"Third. {marker}" }, Ct)).StatusCode);
        Assert.Equal(2, (await Everything()).Notes.Count(n => n.Note.Contains(marker)));
    }

    [Fact]
    public async Task A_note_is_kept_and_an_empty_one_is_not()
    {
        await NeedsPostgres();
        var marker = Guid.NewGuid().ToString();
        var browser = Browser();

        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsJsonAsync("/api/notes", new { note = "   " }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await browser.PostAsJsonAsync("/api/notes", new { note = $"  A bike room map. {marker} " }, Ct)).StatusCode);

        var kept = Assert.Single((await Everything()).Notes, n => n.Note.Contains(marker));
        Assert.Equal(($"A bike room map. {marker}", "/"), (kept.Note, kept.Page));
    }

    [Fact]
    public async Task A_note_is_kept_with_the_page_it_was_written_on_which_has_to_be_one_of_the_sites()
    {
        await NeedsPostgres();
        var marker = Guid.NewGuid().ToString();
        var browser = Browser();

        foreach (var page in new[] { "//elsewhere.example", "https://elsewhere.example", "/News", "/news?from=here", "/news/", "/news\n", "", $"/{new string('a', 200)}" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsJsonAsync("/api/notes", new { note = marker, page }, Ct)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.NoContent, (await browser.PostAsJsonAsync("/api/notes", new { note = marker, page = "/governance/meetings/2031-05-06" }, Ct)).StatusCode);

        Assert.Equal("/governance/meetings/2031-05-06", Assert.Single((await Everything()).Notes, n => n.Note == marker).Page);
    }

    private sealed record HomeQuestion(string Slug, bool Taken, Tally[]? Counts);

    /// <summary>A home page question of a test's own, opened last so it is the one shown.</summary>
    private async Task<string> AskAtHome()
    {
        var slug = $"home-{Guid.NewGuid():N}";
        await using var ask = factory.Services.GetRequiredService<Npgsql.NpgsqlDataSource>().CreateCommand(
            "insert into surveys (slug, definition, state, opened_at, home) select $1, definition, 'open', clock_timestamp(), true from surveys where slug = 'good-neighbor'");
        ask.Parameters.AddWithValue(slug);
        await ask.ExecuteNonQueryAsync(Ct);
        return slug;
    }

    [Fact]
    public async Task The_home_question_is_answered_once_and_shows_its_counts_only_when_there_are_enough()
    {
        await NeedsPostgres();
        var slug = await AskAtHome();
        var browser = Browser();
        var asked = (await browser.GetFromJsonAsync<HomeQuestion>("/api/question", Ct))!;
        Assert.Equal((slug, false), (asked.Slug, asked.Taken));

        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsJsonAsync($"/api/question/{slug}", new { pick = "dozens" }, Ct)).StatusCode);
        var answered = await browser.PostAsJsonAsync($"/api/question/{slug}", new { pick = "little-quiet" }, Ct);
        var after = (await answered.Content.ReadFromJsonAsync<HomeQuestion>(Ct))!;
        Assert.True(after.Taken);
        Assert.Null(after.Counts);

        // The browser that has answered is remembered, and a second answer isn't counted.
        browser.DefaultRequestHeaders.Add("Cookie", answered.Headers.GetValues("Set-Cookie").Single().Split(';')[0]);
        await browser.PostAsJsonAsync($"/api/question/{slug}", new { pick = "friendly-hello" }, Ct);
        for (var n = 2; n < SurveyEndpoints.AnswersBeforeShown; n++)
        {
            await Browser().PostAsJsonAsync($"/api/question/{slug}", new { pick = "friendly-hello" }, Ct);
        }
        Assert.Null((await browser.GetFromJsonAsync<HomeQuestion>("/api/question", Ct))!.Counts);

        await Browser().PostAsJsonAsync($"/api/question/{slug}", new { pick = "friendly-hello" }, Ct);
        var counts = (await browser.GetFromJsonAsync<HomeQuestion>("/api/question", Ct))!.Counts!;
        Assert.Equal([("friendly-hello", SurveyEndpoints.AnswersBeforeShown - 1), ("helping-hand", 0), ("little-quiet", 1), ("good-recommendation", 0)], counts.Select(c => (c.Key, (int)c.Count)));
        // Someone who hasn't answered isn't shown them.
        Assert.Null((await Browser().GetFromJsonAsync<HomeQuestion>("/api/question", Ct))!.Counts);
    }

    [Fact]
    public async Task The_home_question_is_not_among_the_surveys_and_its_answers_are_among_the_results()
    {
        await NeedsPostgres();
        var slug = await AskAtHome();
        await Browser().PostAsJsonAsync($"/api/question/{slug}", new { pick = "friendly-hello" }, Ct);

        Assert.DoesNotContain((await Browser().GetFromJsonAsync<Listed[]>("/api/surveys", Ct))!, s => s.Slug == slug);
        Assert.Equal(HttpStatusCode.NotFound, (await Browser().GetAsync($"/api/surveys/{slug}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Browser().PostAsJsonAsync($"/api/question/{Open}", new { pick = "friendly-hello" }, Ct)).StatusCode);
        Assert.Equal(1, Assert.Single((await Everything()).Surveys, s => s.Slug == slug).Responses);
    }

    [Fact]
    public async Task What_was_sent_can_be_removed()
    {
        await NeedsPostgres();
        var marker = Guid.NewGuid().ToString();
        var browser = Browser();
        await browser.PostAsJsonAsync(Send, Sample(marker), Ct);
        await browser.PostAsJsonAsync("/api/notes", new { note = marker }, Ct);
        var answers = (await Results()).Answers.Single(a => Wants(a).Contains(marker)).Id;
        var note = (await Everything()).Notes.Single(n => n.Note == marker).Id;

        await Browser("ada").PostAsync($"/api/results/answers/{answers}/remove", null, Ct);
        await Browser("ada").PostAsync($"/api/results/notes/{note}/remove", null, Ct);

        Assert.DoesNotContain((await Results()).Answers, a => a.Id == answers);
        Assert.DoesNotContain((await Everything()).Notes, n => n.Id == note);
    }

    [Fact]
    public async Task An_account_is_marked_from_the_browser_that_took_the_survey_and_remembered_in_another()
    {
        await NeedsPostgres();
        var store = factory.Services.GetRequiredService<SurveyStore>();
        await store.ForgetAccountAsync(Guid.Parse(SignInTests.HeaderSession.OtherAccountId), Ct);

        var fresh = await Browser("other").GetAsync($"/api/surveys/{Open}", Ct);
        Assert.False((await fresh.Content.ReadFromJsonAsync<Asked>(Ct))!.Taken);

        // The first survey's cookie, from when it was the only one, still counts for it.
        var took = Browser("other");
        took.DefaultRequestHeaders.Add("Cookie", "escala.survey=1");
        Assert.True((await took.GetFromJsonAsync<Asked>($"/api/surveys/{Open}", Ct))!.Taken);

        var elsewhere = await Browser("other").GetAsync($"/api/surveys/{Open}", Ct);
        Assert.True((await elsewhere.Content.ReadFromJsonAsync<Asked>(Ct))!.Taken);
        Assert.Contains(elsewhere.Headers.GetValues("Set-Cookie"), c => c.StartsWith($"escala.survey.{Open}=1;", StringComparison.Ordinal));
        // Having taken one survey says nothing about another.
        Assert.False((await Browser("other").GetFromJsonAsync<Asked>($"/api/surveys/{Closed}", Ct))!.Taken);
    }

    [Fact]
    public async Task The_list_of_who_has_taken_a_survey_says_nothing_of_when()
    {
        await NeedsPostgres();
        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "select string_agg(table_name || '.' || column_name, ' ' order by table_name, column_name) from information_schema.columns where table_name in ('survey_takers', 'survey_accounts')");
        Assert.Equal("survey_accounts.account_id survey_takers.account_id survey_takers.survey", await command.ExecuteScalarAsync(Ct));
    }

    [Fact]
    public async Task The_log_drops_lines_older_than_ninety_days_while_the_service_runs()
    {
        await NeedsPostgres();
        var database = factory.Services.GetRequiredService<NpgsqlDataSource>();
        var source = Guid.NewGuid().ToString("N");
        await using (var add = database.CreateCommand(
            "insert into submission_log (at, kind, source, outcome) values (now() - interval '91 days', 'note', $1, 'kept'), (now() - interval '89 days', 'note', $1, 'kept')"))
        {
            add.Parameters.AddWithValue(source);
            await add.ExecuteNonQueryAsync(Ct);
        }
        async Task<long> Lines()
        {
            await using var count = database.CreateCommand("select count(*) from submission_log where source = $1");
            count.Parameters.AddWithValue(source);
            return (long)(await count.ExecuteScalarAsync(Ct))!;
        }

        Assert.Contains(factory.Services.GetServices<IHostedService>(), s => s is LogKeeper);
        using var keeper = new LogKeeper(factory.Services.GetRequiredService<SurveyStore>(), factory.Services.GetRequiredService<JobLog>(), NullLogger<LogKeeper>.Instance);
        await keeper.StartAsync(Ct);
        for (var tries = 0; tries < 100 && await Lines() > 1; tries++)
        {
            await Task.Delay(50, Ct);
        }
        await keeper.StopAsync(Ct);

        Assert.Equal(1, await Lines());
    }

    [Fact]
    public async Task A_visitor_who_has_not_taken_the_survey_is_told_so()
    {
        await NeedsPostgres();

        Assert.False((await Browser().GetFromJsonAsync<Asked>($"/api/surveys/{Open}", Ct))!.Taken);
    }

    [Fact]
    public async Task Only_an_open_survey_takes_answers()
    {
        await NeedsPostgres();
        var marker = Guid.NewGuid().ToString();

        Assert.Equal(HttpStatusCode.Conflict, (await Browser().PostAsJsonAsync($"/api/surveys/{Closed}/answers", Sample(marker), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Browser("ada").PostAsJsonAsync($"/api/surveys/{Draft}/answers", Sample(marker), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Browser().PostAsJsonAsync("/api/surveys/no-such-survey/answers", Sample(marker), Ct)).StatusCode);
    }

    [Fact]
    public async Task A_draft_is_there_only_for_the_accounts_that_see_results()
    {
        await NeedsPostgres();

        Assert.Equal(HttpStatusCode.NotFound, (await Browser().GetAsync($"/api/surveys/{Draft}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Browser("other").GetAsync($"/api/surveys/{Draft}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Browser().PostAsJsonAsync($"/api/surveys/{Draft}/answers", Sample("x"), Ct)).StatusCode);
        Assert.Equal("draft", (await Browser("ada").GetFromJsonAsync<Asked>($"/api/surveys/{Draft}", Ct))!.State);

        var listed = (await Browser().GetFromJsonAsync<Listed[]>("/api/surveys", Ct))!;
        Assert.Contains(listed, s => s.Slug == Open && s.State == "open" && s.Title == "An app for Escala residents?");
        Assert.Contains(listed, s => s.Slug == Closed && s.State == "closed");
        Assert.DoesNotContain(listed, s => s.Slug == Draft);
        Assert.Contains((await Browser("ada").GetFromJsonAsync<Listed[]>("/api/surveys", Ct))!, s => s.Slug == Draft);
    }

    [Fact]
    public async Task The_overview_counts_each_surveys_answers()
    {
        await NeedsPostgres();
        await Browser().PostAsJsonAsync(Send, Sample(Guid.NewGuid().ToString()), Ct);

        var surveys = (await Everything()).Surveys;

        Assert.True(surveys.Single(s => s.Slug == Open).Responses >= 1);
        Assert.Equal(0, surveys.Single(s => s.Slug == Closed).Responses);
    }

    [Fact]
    public async Task The_results_are_there_only_for_admins()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Browser().GetAsync("/api/results", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Browser("other").GetAsync("/api/results", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Browser("other").GetAsync($"/api/results/surveys/{Open}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Browser("other").PostAsync($"/api/results/sources/{new string('a', 20)}/block", null, Ct)).StatusCode);

        Assert.True((await Browser("ada").GetFromJsonAsync<Me>("/api/me", Ct))!.Admin);
        Assert.False((await Browser("other").GetFromJsonAsync<Me>("/api/me", Ct))!.Admin);
    }

    [Fact]
    public async Task The_connector_asks_a_question_at_home_and_closes_the_one_before_it()
    {
        await NeedsPostgres();
        var before = await AskAtHome();
        var tools = ActivatorUtilities.CreateInstance<Escala.Connector.ContentTools>(factory.Services);
        var slug = $"kites-{Guid.NewGuid():N}"[..20];

        await tools.AskHomeQuestionAsync(slug, "How many kites do you own?", ["None yet", "One or two", "3 or more"], Ct);

        var asked = (await Browser().GetFromJsonAsync<HomeQuestion>("/api/question", Ct))!;
        Assert.Equal(slug, asked.Slug);
        await Browser().PostAsJsonAsync($"/api/question/{slug}", new { pick = "one-or-two" }, Ct);
        var kept = await tools.HomeQuestionsAsync(Ct);
        var mine = kept.Single(q => q.Slug == slug);
        Assert.Equal((true, "open", 1L), (mine.OnHomePage, mine.State, mine.Answers));
        Assert.Equal(["none-yet", "one-or-two", "o-3-or-more"], mine.Options.Select(o => o.Id));
        Assert.Equal("closed", kept.Single(q => q.Slug == before).State);

        // A name is used once, and a question has more than one answer to pick.
        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => tools.AskHomeQuestionAsync(slug, "Again?", ["Yes", "No"], Ct));
        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => tools.AskHomeQuestionAsync($"{slug}-2", "Only one?", ["Yes"], Ct));
        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => tools.AskHomeQuestionAsync($"{slug}-3", "The same?", ["Yes!", "yes"], Ct));

        await tools.CloseHomeQuestionAsync(slug, Ct);
        Assert.Equal("closed", (await tools.HomeQuestionsAsync(Ct)).Single(q => q.Slug == slug).State);
        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => tools.CloseHomeQuestionAsync("no-such-question", Ct));
    }
}
