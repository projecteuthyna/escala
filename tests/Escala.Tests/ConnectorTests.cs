using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Escala.Accounts;
using Escala.Connector;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using Xunit;

namespace Escala.Tests;

/// <summary>
/// The connector as a client finds it, and what it keeps for the home page.
/// The tenant and the apps are made up. These need a real Postgres, which
/// ESCALA_TEST_POSTGRES names, as the build does: with no database there is
/// no connector.
/// </summary>
public sealed class ConnectorTests(ConnectorTests.Factory factory) : IClassFixture<ConnectorTests.Factory>
{
    private const string Api = "11111111-1111-1111-1111-111111111111";
    private const string Client = "22222222-2222-2222-2222-222222222222";

    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("SignIn:ClientSecret", "not-a-secret");
            builder.UseSetting("Connector:TenantId", "33333333-3333-3333-3333-333333333333");
            builder.UseSetting("Connector:ClientId", Api);
            builder.UseSetting("Connector:PublicClientId", Client);
            if (!string.IsNullOrEmpty(MessageTests.Factory.Postgres))
            {
                builder.UseSetting("Database:ConnectionString", MessageTests.Factory.Postgres);
            }
            builder.ConfigureTestServices(services => services.AddSingleton<IAccountDirectory>(new SignInTests.RecordingDirectory()));
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(MessageTests.Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    private HttpClient Outside()
    {
        var client = factory.CreateClient(new() { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Forwarded-Host", "escala.example");
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        return client;
    }

    [Fact]
    public async Task A_caller_with_no_token_is_told_where_to_sign_in()
    {
        NeedsPostgres();
        var client = Outside();

        var refused = await client.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "tools/list" }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        var challenge = refused.Headers.WwwAuthenticate.ToString();
        Assert.Contains("https://escala.example/.well-known/oauth-protected-resource", challenge);

        var where = challenge.Split("resource_metadata=\"")[1].Split('"')[0];
        var resource = await client.GetFromJsonAsync<JsonElement>(new Uri(where).PathAndQuery, Ct);
        Assert.Equal("https://escala.example", resource.GetProperty("authorization_servers")[0].GetString());
        Assert.Equal($"api://{Api}/access_as_user", resource.GetProperty("scopes_supported")[0].GetString());

        var server = await client.GetFromJsonAsync<JsonElement>("/.well-known/oauth-authorization-server", Ct);
        Assert.Equal("https://escala.example", server.GetProperty("issuer").GetString());
        Assert.Equal("https://escala.example/api/connector/token", server.GetProperty("token_endpoint").GetString());

        var registered = await client.PostAsJsonAsync("/api/connector/register", new { client_name = "made-up" }, Ct);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        Assert.Equal(Client, (await registered.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("client_id").GetString());

        var sent = await client.GetAsync("/api/connector/authorize?redirect_uri=https%3A%2F%2Fclaude.ai%2Fapi%2Fmcp%2Fauth_callback&state=made-up&code_challenge=abc", Ct);
        Assert.Equal(HttpStatusCode.Redirect, sent.StatusCode);
        var to = sent.Headers.Location!.ToString();
        Assert.StartsWith("https://login.microsoftonline.com/33333333-3333-3333-3333-333333333333/oauth2/v2.0/authorize?", to);
        Assert.Contains($"client_id={Client}", to);
        Assert.Contains("state=made-up", to);
    }

    [Fact]
    public async Task The_sites_own_session_is_no_way_into_the_connector()
    {
        NeedsPostgres();
        var client = Outside();
        client.DefaultRequestHeaders.Add("Cookie", "escala=made-up");
        client.DefaultRequestHeaders.Authorization = new("Bearer", "made-up-token");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "tools/list" }, Ct)).StatusCode);
    }

    [Fact]
    public async Task The_home_page_shows_the_newest_thing_good_to_know_whose_days_take_today_in()
    {
        NeedsPostgres();
        var tools = ActivatorUtilities.CreateInstance<ContentTools>(factory.Services);
        var browser = factory.CreateClient();
        var before = await browser.GetFromJsonAsync<JsonElement>("/api/good-to-know", Ct);

        var made = await tools.SetGoodToKnowAsync(" Kites are allowed on the roof. ", "Bring your own string.", cancellationToken: Ct);
        Assert.True(made.Showing);
        var shown = await browser.GetFromJsonAsync<JsonElement>("/api/good-to-know", Ct);
        Assert.Equal(("Kites are allowed on the roof.", "Bring your own string."), (shown.GetProperty("title").GetString(), shown.GetProperty("body").GetString()));

        // One whose days are over gives way to the one before it, and so does one that hasn't begun.
        var over = await tools.SetGoodToKnowAsync("Kites are allowed on the roof.", "Bring your own string.", from: "2020-01-01", until: "2020-01-31", id: made.Id, cancellationToken: Ct);
        Assert.Equal((false, "2020-01-01", "2020-01-31"), (over.Showing, over.From, over.Until));
        Assert.Equal(before.GetProperty("title").GetString(), (await browser.GetFromJsonAsync<JsonElement>("/api/good-to-know", Ct)).GetProperty("title").GetString());
        Assert.False((await tools.SetGoodToKnowAsync("Kites.", "Soon.", from: "2999-01-01", id: made.Id, cancellationToken: Ct)).Showing);
        Assert.Contains(await tools.GoodToKnowAsync(Ct), k => k.Id == made.Id && k.Title == "Kites." && !k.Showing);

        await Assert.ThrowsAsync<McpException>(() => tools.SetGoodToKnowAsync("", "No line.", cancellationToken: Ct));
        await Assert.ThrowsAsync<McpException>(() => tools.SetGoodToKnowAsync("Backwards.", "Ends before it begins.", from: "2031-02-01", until: "2031-01-01", cancellationToken: Ct));
        await Assert.ThrowsAsync<McpException>(() => tools.SetGoodToKnowAsync("No such one.", "Nothing to change.", id: -1, cancellationToken: Ct));

        Assert.Equal("It is gone.", await tools.RemoveGoodToKnowAsync(made.Id, Ct));
        await Assert.ThrowsAsync<McpException>(() => tools.RemoveGoodToKnowAsync(made.Id, Ct));
    }

    [Fact]
    public async Task The_page_of_an_app_that_is_not_open_says_what_is_kept_for_it()
    {
        NeedsPostgres();
        var tools = ActivatorUtilities.CreateInstance<ContentTools>(factory.Services);
        var browser = factory.CreateClient();

        await tools.SetComingSoonAsync("news", "The first words.", ["They are replaced."], "And this?", Ct);
        await tools.SetComingSoonAsync("news", " Kites are coming. ", ["All of them.", " ", "Bring your own string."], "Which kites?", Ct);
        var shown = await browser.GetFromJsonAsync<JsonElement>("/api/coming-soon/news", Ct);
        Assert.Equal(("Kites are coming.", "Which kites?"), (shown.GetProperty("title").GetString(), shown.GetProperty("ask").GetString()));
        Assert.Equal(["All of them.", "Bring your own string."], shown.GetProperty("paragraphs").EnumerateArray().Select(p => p.GetString()));
        Assert.Contains(await tools.ComingSoonAsync(Ct), c => c.App == "news");

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/api/coming-soon/no-such-app", Ct)).StatusCode);
        await Assert.ThrowsAsync<McpException>(() => tools.SetComingSoonAsync("no-such-app", "Kites.", ["Soon."], "Which?", Ct));
        await Assert.ThrowsAsync<McpException>(() => tools.SetComingSoonAsync("news", "Kites.", [], "Which?", Ct));
        await Assert.ThrowsAsync<McpException>(() => tools.SetComingSoonAsync("news", "", ["Soon."], "Which?", Ct));
    }
}
