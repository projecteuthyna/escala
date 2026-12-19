using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Escala.Accounts;
using Escala.Surveys;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Escala.Tests;

/// <summary>What the survey accepts, and who may see the results: the rules that need no database.</summary>
public sealed class SurveyRulesTests
{
    private static Answers With(string wants = "", string[]? uses = null, string usesOther = "", string mattersMost = "") =>
        new(wants, uses ?? [], usesOther, mattersMost, "", "");

    [Fact]
    public void Answers_the_page_could_send_are_kept_trimmed()
    {
        var kept = Questions.Check(With("  A walking group. ", ["events", "board"], " A book swap ", "board"));

        Assert.Equal("A walking group.", kept!.Wants);
        Assert.Equal("A book swap", kept.UsesOther);
        Assert.Equal(["events", "board"], kept.Uses);
    }

    [Fact]
    public void Nothing_answered_is_still_a_survey_the_page_could_send()
    {
        var kept = Questions.Check(new Answers(null!, null!, null!, null!, null!, null!));

        Assert.NotNull(kept);
        Assert.False(Questions.Any(kept));
    }

    [Fact]
    public void Answers_the_page_could_not_send_are_refused()
    {
        Assert.Null(Questions.Check(null));
        Assert.Null(Questions.Check(With(uses: ["free-parking"])));
        Assert.Null(Questions.Check(With(uses: ["none", "events"])));
        Assert.Null(Questions.Check(With(uses: ["events"], mattersMost: "board")));
        Assert.Null(Questions.Check(With(uses: ["events"], mattersMost: "written")));
        Assert.Null(Questions.Check(With(mattersMost: "other")));
        Assert.Null(Questions.Check(With(wants: new string('a', Questions.LongText + 1))));
        Assert.Null(Questions.Check(With(usesOther: new string('a', Questions.ShortText + 1))));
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
    public void Results_are_for_the_accounts_listed_and_no_others()
    {
        static ClaimsPrincipal Person(string email, string id, bool signedIn = true) => new(new ClaimsIdentity(
            [new Claim(SignIn.Claims.Email, email), new Claim(SignIn.Claims.AccountId, id)], signedIn ? "test" : null));
        var options = new ResultsOptions { Allow = ["Ada@Example.com", "5b2f9d1e-7c44-4e0b-8a3d-2f1c6e9b0a77"] };

        Assert.True(options.Allows(Person("ada@example.com", "0f6c0e52-3b0a-4f0e-9a51-6f0a3f2f7c11")));
        Assert.True(options.Allows(Person("grace@example.com", "5b2f9d1e-7c44-4e0b-8a3d-2f1c6e9b0a77")));
        Assert.False(options.Allows(Person("lin@example.com", "9d3e1f00-1111-4222-8333-444455556666")));
        Assert.False(options.Allows(Person("ada@example.com", "0f6c0e52-3b0a-4f0e-9a51-6f0a3f2f7c11", signedIn: false)));
        Assert.False(new ResultsOptions().Allows(Person("", "")));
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
            builder.UseSetting("Results:Allow:0", "ada@example.com");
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
    }

    private sealed record State(bool Taken);
    private sealed record Me(string Name, string Email, bool Results);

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

    private static Answers Sample(string marker) =>
        new($"A walking group. {marker}", ["events", "board"], "A book swap", "board", "Nobody knows who to ask.", "");

    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    private async Task<SurveyResults> Results() => (await Browser("ada").GetFromJsonAsync<SurveyResults>("/api/results", Ct))!;

    [Fact]
    public async Task A_survey_sent_is_kept_and_the_browser_is_remembered()
    {
        NeedsPostgres();
        var marker = Guid.NewGuid().ToString();

        var response = await Browser().PostAsJsonAsync("/api/survey", Sample(marker), Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("escala.survey=1;", StringComparison.Ordinal));
        var results = await Results();
        var kept = Assert.Single(results.Answers, a => a.Wants.Contains(marker));
        Assert.Equal(["events", "board"], kept.Uses);
        Assert.Equal("board", kept.MattersMost);
        Assert.Contains(results.Uses, t => t.Key == "other" && t.Count >= 1);
        Assert.Contains(results.MattersMost, t => t.Key == "board" && t.Count >= 1);
    }

    [Fact]
    public async Task A_survey_with_nothing_answered_is_taken_and_not_kept()
    {
        NeedsPostgres();
        var before = (await Results()).Responses;

        var response = await Browser().PostAsJsonAsync("/api/survey", new Answers("", [], "", "", "", ""), Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("escala.survey=1;", StringComparison.Ordinal));
        Assert.Equal(before, (await Results()).Responses);
    }

    [Fact]
    public async Task Answers_the_page_could_not_send_are_refused()
    {
        var response = await Browser().PostAsJsonAsync("/api/survey", new Answers("", ["free-parking"], "", "", "", ""), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_source_that_sends_too_much_is_refused_and_the_log_says_so()
    {
        NeedsPostgres();
        var address = $"203.0.113.{Random.Shared.Next(256)}";
        var marker = Guid.NewGuid().ToString();
        var limit = SurveyStore.DailyLimit(SurveyStore.Survey);
        var before = (await Results()).Sources;
        for (var sent = 0; sent < limit; sent++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await Browser(address: address).PostAsJsonAsync("/api/survey", Sample(marker), Ct)).StatusCode);
        }

        var refused = await Browser(address: address).PostAsJsonAsync("/api/survey", Sample(marker), Ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.False(refused.Headers.Contains("Set-Cookie"));
        var results = await Results();
        Assert.Equal(limit, results.Answers.Count(a => a.Wants.Contains(marker)));
        Assert.Contains(results.Sources, s => s.Surveys >= limit && s.Refused >= 1 && !before.Any(b => b.Source == s.Source && b.Refused == s.Refused));
        // Another address is not held to this one's count.
        Assert.Equal(HttpStatusCode.NoContent, (await Browser().PostAsJsonAsync("/api/survey", Sample(marker), Ct)).StatusCode);
    }

    [Fact]
    public async Task A_blocked_source_can_send_nothing_until_it_is_unblocked()
    {
        NeedsPostgres();
        var address = $"192.0.2.{Random.Shared.Next(256)}";
        var marker = Guid.NewGuid().ToString();
        var known = (await Results()).Sources.Select(s => s.Source).ToHashSet();
        await Browser(address: address).PostAsJsonAsync("/api/notes", new { note = $"First. {marker}" }, Ct);
        var source = (await Results()).Sources.First(s => !known.Contains(s.Source) && s.Notes == 1).Source;

        Assert.Equal(HttpStatusCode.NoContent, (await Browser("ada").PostAsync($"/api/results/sources/{source}/block", null, Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Browser(address: address).PostAsJsonAsync("/api/notes", new { note = $"Second. {marker}" }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Browser(address: address).PostAsJsonAsync("/api/survey", Sample(marker), Ct)).StatusCode);
        var blocked = (await Results()).Sources.Single(s => s.Source == source);
        Assert.True(blocked.Blocked);
        Assert.Equal(2, blocked.Refused);

        await Browser("ada").PostAsync($"/api/results/sources/{source}/unblock", null, Ct);

        Assert.Equal(HttpStatusCode.NoContent, (await Browser(address: address).PostAsJsonAsync("/api/notes", new { note = $"Third. {marker}" }, Ct)).StatusCode);
        Assert.Equal(2, (await Results()).Notes.Count(n => n.Note.Contains(marker)));
    }

    [Fact]
    public async Task A_note_is_kept_and_an_empty_one_is_not()
    {
        NeedsPostgres();
        var marker = Guid.NewGuid().ToString();
        var browser = Browser();

        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsJsonAsync("/api/notes", new { note = "   " }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await browser.PostAsJsonAsync("/api/notes", new { note = $"  A bike room map. {marker} " }, Ct)).StatusCode);

        Assert.Equal($"A bike room map. {marker}", Assert.Single((await Results()).Notes, n => n.Note.Contains(marker)).Note);
    }

    [Fact]
    public async Task What_was_sent_can_be_removed()
    {
        NeedsPostgres();
        var marker = Guid.NewGuid().ToString();
        var browser = Browser();
        await browser.PostAsJsonAsync("/api/survey", Sample(marker), Ct);
        await browser.PostAsJsonAsync("/api/notes", new { note = marker }, Ct);
        var results = await Results();
        var answers = results.Answers.Single(a => a.Wants.Contains(marker)).Id;
        var note = results.Notes.Single(n => n.Note == marker).Id;

        await Browser("ada").PostAsync($"/api/results/answers/{answers}/remove", null, Ct);
        await Browser("ada").PostAsync($"/api/results/notes/{note}/remove", null, Ct);

        results = await Results();
        Assert.DoesNotContain(results.Answers, a => a.Id == answers);
        Assert.DoesNotContain(results.Notes, n => n.Id == note);
    }

    [Fact]
    public async Task An_account_is_marked_from_the_browser_that_took_the_survey_and_remembered_in_another()
    {
        NeedsPostgres();
        var store = factory.Services.GetRequiredService<SurveyStore>();
        await store.ForgetAccountAsync(Guid.Parse(SignInTests.HeaderSession.OtherAccountId), Ct);

        var fresh = await Browser("other").GetAsync("/api/survey", Ct);
        Assert.False((await fresh.Content.ReadFromJsonAsync<State>(Ct))!.Taken);

        var took = Browser("other");
        took.DefaultRequestHeaders.Add("Cookie", "escala.survey=1");
        Assert.True((await took.GetFromJsonAsync<State>("/api/survey", Ct))!.Taken);

        var elsewhere = await Browser("other").GetAsync("/api/survey", Ct);
        Assert.True((await elsewhere.Content.ReadFromJsonAsync<State>(Ct))!.Taken);
        Assert.Contains(elsewhere.Headers.GetValues("Set-Cookie"), c => c.StartsWith("escala.survey=1;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_visitor_who_has_not_taken_the_survey_is_told_so()
    {
        Assert.False((await Browser().GetFromJsonAsync<State>("/api/survey", Ct))!.Taken);
    }

    [Fact]
    public async Task The_results_are_there_only_for_the_accounts_allowed()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Browser().GetAsync("/api/results", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Browser("other").GetAsync("/api/results", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Browser("other").PostAsync($"/api/results/sources/{new string('a', 20)}/block", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Browser("other").GetAsync("/results", Ct)).StatusCode);
        Assert.Equal("/signin", (await Browser().GetAsync("/results", Ct)).Headers.Location?.OriginalString);

        Assert.True((await Browser("ada").GetFromJsonAsync<Me>("/api/me", Ct))!.Results);
        Assert.False((await Browser("other").GetFromJsonAsync<Me>("/api/me", Ct))!.Results);
    }
}
