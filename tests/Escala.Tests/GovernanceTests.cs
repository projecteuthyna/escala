using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Escala.Accounts;
using Escala.Governance;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Escala.Tests;

/// <summary>The governance section, which only the accounts allowed to may read. The documents are made up.</summary>
public sealed class GovernanceTests(GovernanceTests.Factory factory) : IClassFixture<GovernanceTests.Factory>
{
    /// <summary>Documents kept in memory, which remember what was asked for.</summary>
    public sealed class KeptDocuments : IDocuments
    {
        public Dictionary<string, string> Kept { get; } = new()
        {
            ["site/roles/board.md"] = "# The Board\n\nA made-up page about a board.\n",
            ["site/bylaws.html"] = "<article data-title=\"Made-up Bylaws\"><p>One made-up provision.</p></article>",
            ["site/policies/index.json"] = "{\"rules\":[{\"slug\":\"kites\",\"name\":\"Kites\",\"blurb\":\"A made-up rule about kites.\"}]}",
            ["site/policies/kites.html"] = "<article data-title=\"Kite Policy\"><p>No kites in the lobby.</p></article>",
        };
        public List<string> Asked { get; } = [];

        public Task<string?> ReadAsync(string path, CancellationToken cancellationToken)
        {
            lock (Asked)
            {
                Asked.Add(path);
            }
            return Task.FromResult(Kept.GetValueOrDefault(path));
        }
    }

    public sealed class Factory : WebApplicationFactory<Program>
    {
        public KeptDocuments Documents { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("SignIn:ClientSecret", "not-a-secret");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IAccountDirectory>(new SignInTests.RecordingDirectory());
                services.AddSingleton<IDocuments>(Documents);
                services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, SignInTests.HeaderSession>("test", null);
                services.PostConfigure<AuthenticationOptions>(o => o.DefaultAuthenticateScheme = "test");
            });
        }
    }

    private sealed record RolePage(string Slug, string Markdown);
    private sealed record Official(string Slug, string Html);
    private sealed record Me(string Name, bool Governance);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A browser: an admin's, another account's, or nobody's.</summary>
    private HttpClient Browser(string? signedInAs)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (signedInAs is not null)
        {
            client.DefaultRequestHeaders.Add("X-Test-Signed-In", signedInAs);
        }
        return client;
    }

    [Fact]
    public async Task An_admin_reads_a_role_page_as_it_is_kept()
    {
        var page = await Browser("ada").GetFromJsonAsync<RolePage>("/api/governance/roles/board", Ct);

        Assert.Equal(new RolePage("board", "# The Board\n\nA made-up page about a board.\n"), page);
    }

    [Fact]
    public async Task An_admin_reads_a_governing_document_and_a_rule_as_they_are_kept()
    {
        var bylaws = await Browser("ada").GetFromJsonAsync<Official>("/api/governance/documents/bylaws", Ct);
        var rule = await Browser("ada").GetFromJsonAsync<Official>("/api/governance/rules/kites", Ct);

        Assert.Equal(new Official("bylaws", "<article data-title=\"Made-up Bylaws\"><p>One made-up provision.</p></article>"), bylaws);
        Assert.Equal(new Official("kites", "<article data-title=\"Kite Policy\"><p>No kites in the lobby.</p></article>"), rule);
    }

    [Fact]
    public async Task An_admin_reads_the_list_of_rules_as_it_is_kept()
    {
        var response = await Browser("ada").GetAsync("/api/governance/rules", Ct);

        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("{\"rules\":[{\"slug\":\"kites\",\"name\":\"Kites\",\"blurb\":\"A made-up rule about kites.\"}]}", await response.Content.ReadAsStringAsync(Ct));
    }

    [Theory]
    [InlineData("/api/governance/roles/board", "other")]
    [InlineData("/api/governance/roles/board", null)]
    [InlineData("/api/governance/documents/bylaws", "other")]
    [InlineData("/api/governance/rules", "other")]
    [InlineData("/api/governance/rules", null)]
    [InlineData("/api/governance/rules/kites", "other")]
    public async Task Anyone_else_finds_nothing_and_no_document_is_read(string address, string? who)
    {
        var before = factory.Documents.Asked.Count;

        var response = await Browser(who).GetAsync(address, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(before, factory.Documents.Asked.Count);
    }

    [Theory]
    [InlineData("/api/governance/documents/declaration")]
    [InlineData("/api/governance/documents/charter")]
    [InlineData("/api/governance/documents/policies%2Fkites")]
    [InlineData("/api/governance/rules/hoops")]
    [InlineData("/api/governance/rules/index.json")]
    [InlineData("/api/governance/rules/Kites")]
    [InlineData("/api/governance/rules/..%2Fbylaws")]
    [InlineData("/api/governance/rules/..%2F..%2Fsource%2Fpolicies%2Fkites")]
    public async Task A_document_that_is_not_kept_or_not_one_the_site_shows_is_not_found(string address)
    {
        var response = await Browser("ada").GetAsync(address, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain(factory.Documents.Asked, path => path.Contains("..", StringComparison.Ordinal) || path.Contains("source", StringComparison.Ordinal) || path.EndsWith(".json.html", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("association")]
    [InlineData("treasurer")]
    [InlineData("..%2F..%2Fsource%2Fdeclaration")]
    public async Task A_page_that_is_not_kept_or_not_a_role_is_not_found(string slug)
    {
        var response = await Browser("ada").GetAsync($"/api/governance/roles/{slug}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain(factory.Documents.Asked, path => path.Contains("..", StringComparison.Ordinal) || path.Contains("source", StringComparison.Ordinal) || path.Contains("treasurer", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_account_says_whether_it_may_see_the_governance_section()
    {
        Assert.True((await Browser("ada").GetFromJsonAsync<Me>("/api/me", Ct))!.Governance);
        Assert.False((await Browser("other").GetFromJsonAsync<Me>("/api/me", Ct))!.Governance);
    }

    [Fact]
    public void Only_a_signed_in_admin_may_see_the_governance_section()
    {
        static ClaimsPrincipal Person(string[] roles, bool signedIn = true) => new(new ClaimsIdentity(
            roles.Select(role => new Claim(SignIn.Claims.Role, role)), signedIn ? "test" : null));

        Assert.True(Access.MaySeeGovernance(Person(["Admin"])));
        Assert.False(Access.MaySeeGovernance(Person(["Resident"])));
        Assert.False(Access.MaySeeGovernance(Person(["Admin"], signedIn: false)));
    }
}
