using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Escala.Accounts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Npgsql;
using Xunit;

namespace Escala.Tests;

/// <summary>Signing in on the app. The people are made up. They run against a real Postgres when ESCALA_TEST_POSTGRES names one.</summary>
public sealed class AppSignInTests(AppSignInTests.Factory factory) : IClassFixture<AppSignInTests.Factory>
{
    public sealed class Factory : WebApplicationFactory<Program>
    {
        public SignInTests.RecordingDirectory Directory { get; } = new();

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
                // The header stands in for the site's cookie, and a token is still the app's own.
                services.AddAuthentication()
                    .AddScheme<AuthenticationSchemeOptions, MessageTests.NamedSession>("test", null)
                    .AddPolicyScheme("test-or-app", null, o => o.ForwardDefaultSelector = context => AppSignIn.TokenOf(context.Request) is null ? "test" : AppSignIn.Scheme);
                services.PostConfigure<AuthenticationOptions>(o => o.DefaultAuthenticateScheme = "test-or-app");
                services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, o =>
                    o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(new OpenIdConnectConfiguration
                    {
                        Issuer = "https://signin.example/tenant/v2.0", AuthorizationEndpoint = "https://signin.example/tenant/oauth2/v2.0/authorize",
                    }));
            });
        }
    }

    private const string Verifier = "a-made-up-verifier-that-is-long-enough-to-be-one";
    private static readonly string Challenge = AppSessionStore.ChallengeOf(Verifier);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(MessageTests.Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    private HttpClient Phone(string? token = null)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return client;
    }

    /// <summary>Finishes signing in in the phone's browser, and gives the code the app is handed.</summary>
    private async Task<string> Code(Guid who, string role = "resident")
    {
        var browser = Phone();
        browser.DefaultRequestHeaders.Add(MessageTests.NamedSession.Header, $"{who}|Ada Made-Up|{role}");
        var to = (await browser.GetAsync($"/app/signin?challenge={Challenge}", Ct)).Headers.Location!.OriginalString;
        Assert.StartsWith("https://insideescala.com/app/signed-in?code=", to);
        return to.Split("code=")[1];
    }

    private Task<HttpResponseMessage> Trade(string code, string verifier = Verifier) => Phone().PostAsJsonAsync("/api/app/token", new { code, verifier }, Ct);
    private async Task<string> SignIn(Guid who, string role = "resident") =>
        (await (await Trade(await Code(who, role))).Content.ReadFromJsonAsync<JsonNode>(Ct))!["token"]!.GetValue<string>();

    private async Task Sql(string sql, Guid who)
    {
        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        command.Parameters.AddWithValue(who);
        await command.ExecuteNonQueryAsync(Ct);
    }

    [Fact]
    public async Task Someone_signs_in_and_the_app_stays_signed_in_until_they_sign_out()
    {
        NeedsPostgres();
        var who = Guid.NewGuid();
        var token = await SignIn(who);

        var me = (await Phone(token).GetFromJsonAsync<JsonNode>("/api/me", Ct))!;
        Assert.Equal((who, "Ada Made-Up"), (me["id"]!.GetValue<Guid>(), me["name"]!.GetValue<string>()));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Phone("made-up").GetAsync("/api/me", Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await Phone(token).PostAsync("/api/app/signout", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Phone(token).GetAsync("/api/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Someone_not_signed_in_is_sent_to_the_tenant_first()
    {
        NeedsPostgres();
        var signIn = await Phone().GetAsync($"/app/signin?challenge={Challenge}", Ct);
        var create = await Phone().GetAsync($"/app/signin?challenge={Challenge}&create=1", Ct);

        Assert.StartsWith("https://signin.example/", signIn.Headers.Location!.AbsoluteUri);
        Assert.DoesNotContain("prompt=", signIn.Headers.Location.Query);
        Assert.Contains("prompt=create", create.Headers.Location!.Query);
        Assert.Equal(HttpStatusCode.BadRequest, (await Phone().GetAsync("/app/signin?challenge=short", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Phone().GetAsync("/app/signin", Ct)).StatusCode);
    }

    [Fact]
    public async Task A_code_is_good_once_and_only_for_the_app_that_asked()
    {
        NeedsPostgres();
        var who = Guid.NewGuid();
        var stolen = await Code(who);
        Assert.Equal(HttpStatusCode.BadRequest, (await Trade(stolen, "somebody-elses-verifier-that-is-long-enough-too")).StatusCode);
        // Trying it with the wrong one used it up.
        Assert.Equal(HttpStatusCode.BadRequest, (await Trade(stolen)).StatusCode);

        var code = await Code(who);
        Assert.Equal(HttpStatusCode.OK, (await Trade(code)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Trade(code)).StatusCode);

        var late = await Code(who);
        await Sql("update app_codes set made_at = now() - interval '3 minutes' where account_id = $1", who);
        Assert.Equal(HttpStatusCode.BadRequest, (await Trade(late)).StatusCode);
    }

    [Fact]
    public async Task An_admin_is_not_one_on_the_app()
    {
        NeedsPostgres();
        var token = await SignIn(Guid.NewGuid(), "admin");

        Assert.False((await Phone(token).GetFromJsonAsync<JsonNode>("/api/me", Ct))!["admin"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.NotFound, (await Phone(token).GetAsync("/api/admin/people", Ct)).StatusCode);
    }

    [Fact]
    public async Task An_app_left_unused_is_signed_out_and_one_in_use_is_not()
    {
        NeedsPostgres();
        var who = Guid.NewGuid();
        var token = await SignIn(who);

        await Sql("update app_sessions set used_at = now() - interval '179 days' where account_id = $1", who);
        Assert.Equal(HttpStatusCode.OK, (await Phone(token).GetAsync("/api/me", Ct)).StatusCode);
        await Sql("update app_sessions set used_at = used_at - interval '179 days' where account_id = $1", who);
        Assert.Equal(HttpStatusCode.OK, (await Phone(token).GetAsync("/api/me", Ct)).StatusCode);
        await Sql("update app_sessions set used_at = now() - interval '181 days' where account_id = $1", who);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Phone(token).GetAsync("/api/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Deleting_the_account_on_one_phone_signs_out_the_others()
    {
        NeedsPostgres();
        var who = Guid.NewGuid();
        var (one, other) = (await SignIn(who), await SignIn(who));

        Assert.Equal(HttpStatusCode.NoContent, (await Phone(one).PostAsync("/api/me/delete", null, Ct)).StatusCode);

        Assert.Contains(who.ToString(), factory.Directory.Deleted);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Phone(one).GetAsync("/api/me", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Phone(other).GetAsync("/api/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Nothing_that_could_be_used_is_kept()
    {
        NeedsPostgres();
        var who = Guid.NewGuid();
        var token = await SignIn(who);

        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("select hash from app_sessions where account_id = $1");
        command.Parameters.AddWithValue(who);
        Assert.Equal(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)), await command.ExecuteScalarAsync(Ct));
    }
}
