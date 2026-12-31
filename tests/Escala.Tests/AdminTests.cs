using System.Net;
using System.Net.Http.Json;
using Azure.Core;
using Escala.Accounts;
using Escala.Admin;
using Escala.Governance;
using Escala.Membership;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace Escala.Tests;

/// <summary>
/// The admin pages: who has an account and who is a member, and how the site
/// is doing. The people are made up. What needs a database runs against a real
/// Postgres when ESCALA_TEST_POSTGRES names one, as the build does.
/// </summary>
public sealed class AdminTests(AdminTests.Factory factory) : IClassFixture<AdminTests.Factory>
{
    public sealed class StandInLogs : ISiteLogs
    {
        public Exception? Failing { get; set; }
        public Task<Traffic> TrafficAsync(CancellationToken cancellationToken) =>
            Failing is { } failing ? Task.FromException<Traffic>(failing) : Task.FromResult(new Traffic([new("2030-01-02", 3, 4)], [], new(2, 1, null, 0, 0), 12, 90));
    }

    /// <summary>A container with the list of rules in it, and nothing else.</summary>
    private sealed class StandInDocuments : IDocuments
    {
        public Task<string?> ReadAsync(string path, CancellationToken cancellationToken) => Task.FromResult(path == "site/policies/index.json" ? """{"rules":[]}""" : null);
        public Task<byte[]?> FileAsync(string path, CancellationToken cancellationToken) => Task.FromResult<byte[]?>(null);
    }

    /// <summary>Two mailboxes: one with mail in it, and one the service isn't allowed.</summary>
    private sealed class StandInMailboxes : IMailboxes
    {
        public IReadOnlyList<string> Addresses => ["hello@example.com", "shut@example.com"];
        public Task<int> UnreadAsync(string address, CancellationToken cancellationToken) =>
            address == "hello@example.com" ? Task.FromResult(3) : Task.FromException<int>(new MailRefusedException("no"));
    }

    public sealed class Factory : WebApplicationFactory<Program>
    {
        public SignInTests.RecordingDirectory Directory { get; } = new();
        public StandInLogs Logs { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("SignIn:ClientSecret", "not-a-secret");
            if (!string.IsNullOrEmpty(MessageTests.Factory.Postgres))
            {
                builder.UseSetting("Database:ConnectionString", MessageTests.Factory.Postgres);
            }
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IAccountDirectory>(Directory);
                services.AddSingleton<ISiteLogs>(Logs);
                services.AddSingleton<IDocuments>(new StandInDocuments());
                services.AddSingleton<IMailboxes>(new StandInMailboxes());
                services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, MessageTests.NamedSession>("test", null);
                services.PostConfigure<Microsoft.AspNetCore.Authentication.AuthenticationOptions>(o => o.DefaultAuthenticateScheme = "test");
            });
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(MessageTests.Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    private HttpClient Browser(bool admin = true, Guid? id = null)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(MessageTests.NamedSession.Header, $"{id ?? Guid.NewGuid()}|Someone Example|{(admin ? "admin" : "resident")}");
        return client;
    }

    /// <summary>Someone made up with an account, as the directory has it.</summary>
    private DirectoryAccount Account(string name = "Ada Example", DateTimeOffset? lastSignInAt = null)
    {
        var account = new DirectoryAccount(Guid.NewGuid(), name, "ada@example.com", "email", DateTimeOffset.UtcNow.AddDays(-1), lastSignInAt, true, true, false);
        factory.Directory.Accounts[account.Id] = account;
        return account;
    }

    private async Task<Person> Find(Guid id) => Assert.Single((await Browser().GetFromJsonAsync<People>($"/api/admin/people/{id}", Ct))!.Everyone);

    [Theory]
    [InlineData("/api/admin/people")]
    [InlineData("/api/admin/site")]
    [InlineData("/api/admin/traffic")]
    [InlineData("/api/admin/people/0f6c0e52-3b0a-4f0e-9a51-6f0a3f2f7c11")]
    public async Task To_anyone_but_an_admin_there_is_nothing_here(string path)
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Browser(admin: false).GetAsync(path, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync(path, Ct)).StatusCode);
    }

    [Fact]
    public async Task Only_an_admin_adds_a_member()
    {
        var account = Account();
        Assert.Equal(HttpStatusCode.NotFound, (await Browser(admin: false, id: account.Id).PostAsync($"/api/admin/people/{account.Id}/add", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task An_account_that_never_asked_can_be_made_a_member_and_the_membership_ended()
    {
        NeedsPostgres();
        var account = Account();
        var before = await Find(account.Id);
        Assert.Equal("ada@example.com", before.Account?.Email);
        Assert.Null(before.Membership);

        Assert.Equal(HttpStatusCode.NoContent, (await Browser().PostAsync($"/api/admin/people/{account.Id}/add", null, Ct)).StatusCode);

        var member = (await Find(account.Id)).Membership!;
        Assert.Equal(("member", "added", "Ada Example", "ada@example.com"), (member.State, member.Way, member.Name, member.Email));
        Assert.Equal("member", (await Browser(admin: false, id: account.Id).GetFromJsonAsync<Mine>("/api/membership", Ct))!.State);

        // Messages is theirs to turn on, and the page says whether they have.
        Assert.False(member.Messages);
        await Browser(admin: false, id: account.Id).PostAsJsonAsync("/api/membership/messages", new { on = true }, Ct);
        Assert.True((await Find(account.Id)).Membership!.Messages);
        Assert.Equal(HttpStatusCode.Conflict, (await Browser().PostAsync($"/api/admin/people/{account.Id}/add", null, Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await Browser().PostAsJsonAsync($"/api/membership/kept/{account.Id}/end", new { }, Ct)).StatusCode);
        Assert.Null((await Find(account.Id)).Membership);
    }

    [Fact]
    public async Task Someone_who_is_asking_can_be_added_and_their_request_is_done_with()
    {
        NeedsPostgres();
        var account = Account();
        await Browser(admin: false, id: account.Id).PostAsJsonAsync("/api/membership/ask", new { way = "desk", wrote = "Ada, 0000" }, Ct);
        Assert.Equal("asking", (await Find(account.Id)).Membership!.State);

        Assert.Equal(HttpStatusCode.NoContent, (await Browser().PostAsync($"/api/admin/people/{account.Id}/add", null, Ct)).StatusCode);

        Assert.Equal("member", (await Find(account.Id)).Membership!.State);
    }

    [Fact]
    public async Task Nobody_is_added_without_an_account()
    {
        NeedsPostgres();
        var nobody = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await Browser().PostAsync($"/api/admin/people/{nobody}/add", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Browser().GetAsync($"/api/admin/people/{nobody}", Ct)).StatusCode);
    }

    [Fact]
    public async Task A_membership_whose_account_is_gone_is_still_listed()
    {
        NeedsPostgres();
        var account = Account();
        await Browser().PostAsync($"/api/admin/people/{account.Id}/add", null, Ct);
        factory.Directory.Accounts.TryRemove(account.Id, out _);

        var left = Assert.Single((await Browser().GetFromJsonAsync<People>("/api/admin/people", Ct))!.Everyone, p => p.Id == account.Id);

        Assert.Null(left.Account);
        Assert.Equal("member", left.Membership?.State);
    }

    [Fact]
    public async Task Numbers_count_who_signed_in_lately_and_jobs_say_how_they_went()
    {
        NeedsPostgres();
        await using var database = NpgsqlDataSource.Create(MessageTests.Factory.Postgres!);
        var before = (await Browser().GetFromJsonAsync<SiteStanding>("/api/admin/site", Ct))!.Numbers!;
        Account(lastSignInAt: DateTimeOffset.UtcNow.AddDays(-2));
        Account(lastSignInAt: DateTimeOffset.UtcNow.AddDays(-60));
        var log = new JobLog(database, NullLogger<JobLog>.Instance);
        await log.RunAsync(Job.KeepArchive, _ => Task.CompletedTask, Ct);
        await Assert.ThrowsAsync<InvalidOperationException>(() => log.RunAsync(Job.KeepArchive, _ => throw new InvalidOperationException("Not today."), Ct));

        var site = (await Browser().GetFromJsonAsync<SiteStanding>("/api/admin/site", Ct))!;

        Assert.True(site.Numbers!.Accounts >= before.Accounts + 2);
        Assert.True(site.Numbers.Active >= before.Active + 1);
        Assert.Equal([("database", "ok"), ("directory", "ok"), ("documents", "ok")], site.Checks.Select(c => (c.Name, c.State)));
        Assert.Equal([new("hello@example.com", "ok", 3), new("shut@example.com", "refused", null)], site.Mailboxes);
        var archive = Assert.Single(site.Jobs, j => j.Name == "keep-archive");
        Assert.Equal("InvalidOperationException: Not today.", archive.Failure);
        Assert.NotNull(archive.SucceededAt);
        Assert.True(archive.FinishedAt >= archive.SucceededAt);
        Assert.Contains(site.Jobs, j => j.Name == "trim-log" && j.EveryMinutes == 60);
        await log.RunAsync(Job.KeepArchive, _ => Task.CompletedTask, Ct);
        Assert.Equal("", (await log.StandingsAsync(Ct)).Single(j => j.Name == "keep-archive").Failure);
    }

    /// <summary>A stand-in for a service of Microsoft's: answers each request from what the test gives it.</summary>
    private sealed class Answers(Func<HttpRequestMessage, (HttpStatusCode, string)> answer) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!.ToString());
            var (status, body) = answer(request);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") });
        }
    }

    private sealed class NoCredential : TokenCredential
    {
        private static readonly AccessToken Token = new("a-token", DateTimeOffset.MaxValue);
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) => Token;
        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) => new(Token);
    }

    private static GraphAccountDirectory Graph(Answers answers) =>
        new(new HttpClient(answers), new NoCredential(), new SignInOptions { ClientId = "the-app" }, NullLogger<GraphAccountDirectory>.Instance);

    [Fact]
    public async Task The_directory_is_read_to_its_last_page_and_says_how_each_account_signs_in()
    {
        var (ada, grace) = (Guid.NewGuid(), Guid.NewGuid());
        var answers = new Answers(request => (HttpStatusCode.OK, request.RequestUri!.ToString() switch
        {
            var a when a.Contains("appRoleAssignedTo") => $$"""{"value":[{"principalId":"{{grace}}","appRoleId":"5a60e835-4084-448a-ba1c-d5af0c5ba07b"},{"principalId":"{{ada}}","appRoleId":"00000000-0000-0000-0000-000000000000"}]}""",
            var a when a.Contains("skiptoken") => $$"""
                {"value":[{"id":"{{grace}}","displayName":"Grace Example","mail":null,"otherMails":["grace@example.com"],"accountEnabled":false,
                 "identities":[{"signInType":"federated","issuer":"google.com","issuerAssignedId":"123"},{"signInType":"userPrincipalName","issuer":"tenant.example","issuerAssignedId":"x"}]}]}
                """,
            _ => $$"""
                {"@odata.nextLink":"https://graph.microsoft.com/v1.0/users?$skiptoken=2","value":[{"id":"{{ada}}","displayName":"Ada Example","mail":"ada@example.com","otherMails":[],
                 "createdDateTime":"2030-01-02T03:04:05Z","accountEnabled":true,"extension_fd7cbf174bcb4393a537b1e7eab8f9a3_AgreedToTerms":true,
                 "signInActivity":{"lastSignInDateTime":"2030-02-02T00:00:00Z","lastSuccessfulSignInDateTime":"2030-02-01T00:00:00Z"},
                 "identities":[{"signInType":"federated","issuer":"mail","issuerAssignedId":"ada@example.com"}]}]}
                """,
        }));

        var accounts = await Graph(answers).ListAsync(Ct);

        Assert.Equal(
            [
                new(ada, "Ada Example", "ada@example.com", "email", DateTimeOffset.Parse("2030-01-02T03:04:05Z"), DateTimeOffset.Parse("2030-02-01T00:00:00Z"), true, true, false),
                new(grace, "Grace Example", "grace@example.com", "google", null, null, false, null, true),
            ], accounts);
    }

    [Fact]
    public async Task An_account_that_came_through_Apple_says_so()
    {
        var answers = new Answers(request => (HttpStatusCode.OK, request.RequestUri!.ToString().Contains("appRoleAssignedTo") ? """{"value":[]}""" : $$"""
            {"value":[{"id":"{{Guid.NewGuid()}}","displayName":"Linus Example","mail":"made-up@privaterelay.appleid.com",
             "identities":[{"signInType":"federated","issuer":"https://appleid.apple.com<a-tenant>","issuerAssignedId":"123"},{"signInType":"userPrincipalName","issuer":"tenant.example","issuerAssignedId":"x"}]}]}
            """));

        Assert.Equal("apple", Assert.Single(await Graph(answers).ListAsync(Ct)).SignsInWith);
    }

    [Fact]
    public async Task The_apps_token_is_sent_nowhere_but_the_directory()
    {
        var answers = new Answers(_ => (HttpStatusCode.OK, """{"@odata.nextLink":"https://elsewhere.example/v1.0/users","value":[]}"""));

        await Assert.ThrowsAsync<HttpRequestException>(() => Graph(answers).ListAsync(Ct));

        Assert.DoesNotContain(answers.Asked, address => address.Contains("elsewhere"));
    }

    [Fact]
    public async Task A_directory_that_refuses_is_told_from_one_that_is_down()
    {
        await Assert.ThrowsAsync<DirectoryRefusedException>(() => Graph(new Answers(_ => (HttpStatusCode.Forbidden, "{}"))).ListAsync(Ct));
        await Assert.ThrowsAsync<HttpRequestException>(() => Graph(new Answers(_ => (HttpStatusCode.ServiceUnavailable, "{}"))).ListAsync(Ct));
        Assert.Null(await Graph(new Answers(request => request.RequestUri!.ToString().Contains("appRole") ? (HttpStatusCode.OK, """{"value":[]}""") : (HttpStatusCode.NotFound, "{}"))).FindAsync(Guid.NewGuid(), Ct));
    }

    [Fact]
    public async Task A_mailbox_is_asked_for_its_count_and_nothing_else()
    {
        static GraphMailboxes Mail(Answers answers) => new(new HttpClient(answers), new MailOptions { Mailboxes = ["hello@example.com"] }, new NoCredential());
        var answers = new Answers(_ => (HttpStatusCode.OK, """{"id":"x","unreadItemCount":3}"""));

        Assert.Equal(3, await Mail(answers).UnreadAsync("hello@example.com", Ct));

        Assert.EndsWith("/mailFolders/inbox?$select=unreadItemCount", Assert.Single(answers.Asked));
        await Assert.ThrowsAsync<MailRefusedException>(() => Mail(new Answers(_ => (HttpStatusCode.Forbidden, "{}"))).UnreadAsync("hello@example.com", Ct));
        await Assert.ThrowsAsync<HttpRequestException>(() => Mail(new Answers(_ => (HttpStatusCode.ServiceUnavailable, "{}"))).UnreadAsync("hello@example.com", Ct));
    }

    [Fact]
    public async Task The_logs_are_read_as_counts()
    {
        var asked = new List<string>();
        var answers = new Answers(request =>
        {
            var query = request.Content!.ReadAsStringAsync(Ct).Result;
            asked.Add(query);
            var rows = query.Contains("/api/me") ? """["2030-01-02",5,7]""" : query.Contains("percentile") ? "[17.0,284.5]"
                : query.Contains("sign-in-unfinished") ? """[9,3,"2030-01-02T03:04:05.123Z",1,2]""" : """["/signin-oidc",500,4,"2030-01-02T03:04:05.123Z"]""";
            return (HttpStatusCode.OK, $$"""{"tables":[{"name":"PrimaryResult","rows":[{{rows}}]}]}""");
        });

        var traffic = await new WorkspaceLogs(new HttpClient(answers), new LogOptions { Workspace = "w", App = "escala" }, new NoCredential()).TrafficAsync(Ct);

        Assert.Equal([new DayOpened("2030-01-02", 5, 7)], traffic.Days);
        Assert.Equal([new Failed("/signin-oidc", 500, 4, DateTimeOffset.Parse("2030-01-02T03:04:05.123Z"))], traffic.Failures);
        // Nine came back and three of them didn't finish. Lately one came back and the page was loaded twice, which is one that didn't finish.
        Assert.Equal(new SignIns(6, 3, DateTimeOffset.Parse("2030-01-02T03:04:05.123Z"), 0, 1), traffic.SignIns);
        Assert.Equal((17, 284.5), (traffic.TypicalMs, traffic.SlowMs));
        // Totals only: nothing asks for where a request came from.
        Assert.All(asked, query => { Assert.Contains("summarize", query); Assert.DoesNotContain("XForwardedFor", query); Assert.DoesNotContain("UserAgent", query); });
    }
}

/// <summary>What the admin pages show when the directory or the logs can't be read. On its own, so it breaks nothing for the rest.</summary>
public sealed class AdminDownTests(AdminTests.Factory factory) : IClassFixture<AdminTests.Factory>
{
    [Fact]
    public async Task The_pages_still_come_up_and_say_what_could_not_be_read()
    {
        Assert.SkipWhen(string.IsNullOrEmpty(MessageTests.Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");
        var ct = TestContext.Current.CancellationToken;
        factory.Directory.Failing = new DirectoryRefusedException("no");
        factory.Logs.Failing = new HttpRequestException("no");
        var browser = factory.CreateClient();
        browser.DefaultRequestHeaders.Add(MessageTests.NamedSession.Header, $"{Guid.NewGuid()}|Someone Example|admin");

        Assert.Equal("refused", (await browser.GetFromJsonAsync<People>("/api/admin/people", ct))!.Directory);
        var site = (await browser.GetFromJsonAsync<SiteStanding>("/api/admin/site", ct))!;
        Assert.Equal(("ok", "refused"), (site.Checks[0].State, site.Checks[1].State));
        Assert.Null(site.Numbers!.Accounts);
        Assert.Null(site.Numbers.Active);
        Assert.Equal("down", (await browser.GetFromJsonAsync<TrafficRead>("/api/admin/traffic", ct))!.State);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await browser.PostAsync($"/api/admin/people/{Guid.NewGuid()}/add", null, ct)).StatusCode);
    }
}
