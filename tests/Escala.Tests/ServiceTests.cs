using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Escala.Tests;

public sealed class ServiceTests(ServiceTests.Factory factory) : IClassFixture<ServiceTests.Factory>
{
    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder) =>
            builder.UseSetting("VERSION", "test-sha").UseSetting("SignIn:ClientSecret", "not-a-secret");
    }

    private sealed record Health(string Status, string Version);
    private sealed record About(string Service, string Version);

    private readonly HttpClient client = factory.CreateClient();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_reports_ok_and_the_version_it_was_built_from()
    {
        var response = await client.GetAsync("/healthz", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(new Health("ok", "test-sha"), await response.Content.ReadFromJsonAsync<Health>(Ct));
    }

    [Fact]
    public async Task The_api_names_the_service()
    {
        Assert.Equal(new About("escala", "test-sha"), await client.GetFromJsonAsync<About>("/api", Ct));
    }

    [Fact]
    public async Task Unknown_paths_are_not_found()
    {
        var response = await client.GetAsync("/api/nope", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Health_refuses_POST()
    {
        var response = await client.PostAsync("/healthz", null, Ct);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }
}
