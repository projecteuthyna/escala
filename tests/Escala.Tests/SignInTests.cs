using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Escala.Accounts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Xunit;

namespace Escala.Tests;

public sealed class SignInTests(SignInTests.Factory factory) : IClassFixture<SignInTests.Factory>
{
    internal const string AccountId = "0f6c0e52-3b0a-4f0e-9a51-6f0a3f2f7c11";

    /// <summary>Holds the made-up accounts a test gives it. Remembers what it was asked to delete, and deletes nothing.</summary>
    public sealed class RecordingDirectory : IAccountDirectory
    {
        public List<string> Deleted { get; } = [];
        public System.Collections.Concurrent.ConcurrentDictionary<Guid, DirectoryAccount> Accounts { get; } = new();

        /// <summary>What reading the accounts fails with, when it does.</summary>
        public Exception? Failing { get; set; }

        public Task<DirectoryAccount[]> ListAsync(CancellationToken cancellationToken) =>
            Failing is { } failing ? Task.FromException<DirectoryAccount[]>(failing) : Task.FromResult(Accounts.Values.ToArray());

        public Task<DirectoryAccount?> FindAsync(Guid id, CancellationToken cancellationToken) =>
            Failing is { } failing ? Task.FromException<DirectoryAccount?>(failing) : Task.FromResult(Accounts.GetValueOrDefault(id));

        public Task DeleteAsync(string accountId, CancellationToken cancellationToken)
        {
            Deleted.Add(accountId);
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Stands in for the session cookie: a request carrying the header is
    /// signed in as a made-up person, who is an admin, or as a second one,
    /// who holds no role, when it says "other".
    /// </summary>
    internal sealed class HeaderSession(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string OtherAccountId = "5b2f9d1e-7c44-4e0b-8a3d-2f1c6e9b0a77";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-Signed-In", out var who))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }
            var other = who == "other";
            var identity = new ClaimsIdentity(
            [
                new Claim(SignIn.Claims.AccountId, other ? OtherAccountId : AccountId),
                new Claim(SignIn.Claims.Name, other ? "Grace Example" : "Ada Example"),
                new Claim(SignIn.Claims.Email, other ? "grace@example.com" : "ada@example.com"),
            ], Scheme.Name);
            if (!other)
            {
                identity.AddClaim(new Claim(SignIn.Claims.Role, Access.Roles.Admin));
            }
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    public sealed class Factory : WebApplicationFactory<Program>
    {
        public RecordingDirectory Directory { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("SignIn:ClientSecret", "not-a-secret");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IAccountDirectory>(Directory);
                services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, HeaderSession>("test", null);
                services.PostConfigure<AuthenticationOptions>(o => o.DefaultAuthenticateScheme = "test");
                // The tenant's endpoints, given here so no test reaches the network for them.
                services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, o =>
                    o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(new OpenIdConnectConfiguration
                    {
                        Issuer = "https://signin.example/tenant/v2.0",
                        AuthorizationEndpoint = "https://signin.example/tenant/oauth2/v2.0/authorize",
                        EndSessionEndpoint = "https://signin.example/tenant/oauth2/v2.0/logout",
                    }));
            });
        }
    }

    private sealed record Me(string Name, string Email);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client(bool signedIn)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (signedIn)
        {
            client.DefaultRequestHeaders.Add("X-Test-Signed-In", "1");
        }
        return client;
    }

    [Fact]
    public async Task Nobody_is_signed_in_until_they_sign_in()
    {
        var response = await Client(signedIn: false).GetAsync("/api/me", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Signing_in_sends_the_browser_to_the_tenant_with_a_code_flow_and_pkce()
    {
        var response = await Client(signedIn: false).GetAsync("/signin", Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var to = response.Headers.Location!;
        Assert.StartsWith("https://signin.example/tenant/oauth2/v2.0/authorize?", to.AbsoluteUri);
        Assert.Contains("response_type=code", to.Query);
        Assert.Contains("code_challenge=", to.Query);
        Assert.Contains("client_id=83276694-67aa-4150-93de-57360ee3e4f9", to.Query);
        Assert.Contains(Uri.EscapeDataString("/signin-oidc"), to.Query);
    }

    [Fact]
    public async Task Creating_an_account_asks_the_tenant_to_open_there_and_signing_in_does_not()
    {
        var create = await Client(signedIn: false).GetAsync("/signin?return=%2Fjoin%2FK7MP4TQ9&create=1", Ct);
        var signIn = await Client(signedIn: false).GetAsync("/signin?return=%2Fjoin%2FK7MP4TQ9", Ct);

        Assert.Contains("prompt=create", create.Headers.Location!.Query);
        Assert.DoesNotContain("prompt=", signIn.Headers.Location!.Query);
    }

    [Fact]
    public async Task Someone_signed_in_is_sent_home_not_to_sign_in_again()
    {
        var response = await Client(signedIn: true).GetAsync("/signin", Ct);

        Assert.Equal("/", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Someone_signed_in_is_sent_to_the_page_they_asked_for()
    {
        var response = await Client(signedIn: true).GetAsync("/signin?return=%2Fresults", Ct);

        Assert.Equal("/results", response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("/results", "/results")]
    [InlineData("/surveys/parking?step=2", "/surveys/parking?step=2")]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("/", "/")]
    [InlineData("results", "/")]
    [InlineData("//elsewhere.example", "/")]
    [InlineData("/\\elsewhere.example", "/")]
    [InlineData("/a\\b", "/")]
    [InlineData("https://elsewhere.example/", "/")]
    [InlineData("/a\nb", "/")]
    public void Signing_in_returns_only_to_one_of_the_sites_own_pages(string? asked, string expected)
    {
        Assert.Equal(expected, SignIn.PageToReturnTo(asked));
    }

    [Fact]
    public async Task The_profile_is_the_name_and_email_of_whoever_is_signed_in()
    {
        var me = await Client(signedIn: true).GetFromJsonAsync<Me>("/api/me", Ct);

        Assert.Equal(new Me("Ada Example", "ada@example.com"), me);
    }

    [Fact]
    public async Task Signing_out_ends_the_session_at_the_tenant_too()
    {
        var response = await Client(signedIn: true).PostAsync("/signout", null, Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("https://signin.example/tenant/oauth2/v2.0/logout?", response.Headers.Location!.AbsoluteUri);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("escala.session=;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Deleting_an_account_deletes_the_one_signed_in_and_ends_the_session()
    {
        factory.Directory.Deleted.Clear();

        var response = await Client(signedIn: true).PostAsync("/api/me/delete", null, Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([AccountId], factory.Directory.Deleted);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("escala.session=;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Nobody_signed_in_deletes_nothing()
    {
        factory.Directory.Deleted.Clear();

        var response = await Client(signedIn: false).PostAsync("/api/me/delete", null, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(factory.Directory.Deleted);
    }

    [Fact]
    public async Task A_request_from_another_site_changes_nothing()
    {
        factory.Directory.Deleted.Clear();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/me/delete");
        request.Headers.Add("Origin", "https://elsewhere.example");

        var response = await Client(signedIn: true).SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(factory.Directory.Deleted);
    }

    /// <summary>The site's server hands a request on with the site's own address in the forwarded headers.</summary>
    [Fact]
    public async Task A_request_the_sites_server_hands_on_is_from_our_own_pages()
    {
        factory.Directory.Deleted.Clear();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/me/delete");
        request.Headers.Add("Origin", "https://escala.example");
        request.Headers.Add("X-Forwarded-Host", "escala.example");
        request.Headers.Add("X-Forwarded-Proto", "https");

        var response = await Client(signedIn: true).SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([AccountId], factory.Directory.Deleted);
    }

    [Fact]
    public async Task Signing_in_returns_to_the_sites_own_address_not_this_services()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/signin");
        request.Headers.Add("X-Forwarded-Host", "escala.example");
        request.Headers.Add("X-Forwarded-Proto", "https");

        var response = await Client(signedIn: false).SendAsync(request, Ct);

        Assert.Contains(Uri.EscapeDataString("https://escala.example/signin-oidc"), response.Headers.Location!.Query);
    }

    /// <summary>Begins a sign-in, and comes back from the tenant with what it answered, in the same browser or in another.</summary>
    private async Task<HttpResponseMessage> ComeBackAsync(string begin, string answer, bool sameBrowser)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        var began = await client.GetAsync(begin, Ct);
        var state = QueryHelpers.ParseQuery(began.Headers.Location!.Query)["state"].ToString();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/signin-oidc?{answer}&state={Uri.EscapeDataString(state)}");
        if (sameBrowser)
        {
            request.Headers.Add("Cookie", string.Join("; ", began.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        }
        return await client.SendAsync(request, Ct);
    }

    private static void AssertUnfinished(string expected, HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(expected, response.Headers.Location?.OriginalString);
        Assert.DoesNotContain(response.Headers.TryGetValues("Set-Cookie", out var set) ? set : [], c => c.StartsWith("escala.session=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Canceling_at_the_tenant_leads_to_the_page_that_offers_another_try() =>
        AssertUnfinished("/sign-in-unfinished?return=%2Fresults", await ComeBackAsync("/signin?return=%2Fresults", "error=access_denied", sameBrowser: true));

    [Fact]
    public async Task Coming_back_without_the_cookie_it_began_with_leads_there_too() =>
        AssertUnfinished("/sign-in-unfinished?return=%2Fresults", await ComeBackAsync("/signin?return=%2Fresults", "code=made-up", sameBrowser: false));

    [Fact]
    public async Task Another_try_at_making_an_account_is_still_making_an_account() =>
        AssertUnfinished("/sign-in-unfinished?return=%2Fjoin%2FK7MP4TQ9&create=1",
            await ComeBackAsync("/signin?return=%2Fjoin%2FK7MP4TQ9&create=1", "error=access_denied", sameBrowser: true));

    [Theory]
    [InlineData("/signin-oidc")]
    [InlineData("/signin-oidc?code=made-up")]
    [InlineData("/signin-oidc?code=made-up&state=not-ours")]
    public async Task Coming_back_with_nothing_that_can_be_read_leads_there_and_then_home(string path) =>
        AssertUnfinished("/sign-in-unfinished?return=%2F", await Client(signedIn: false).GetAsync(path, Ct));
}
