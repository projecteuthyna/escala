using Azure.Core;
using Azure.Identity;
using Azure.Storage.Blobs;
using Escala.Accounts;
using Escala.Governance;
using Escala.Membership;
using Escala.Messages;
using Escala.Storage;
using Escala.Surveys;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.HttpOverrides;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var version = builder.Configuration["VERSION"] ?? "dev";

// Nothing reaches this service from outside. The Container App's ingress ends
// TLS and hands the request to the site's server (src/web), which hands on
// what is for the API and for sign-in. So the scheme, the site's own address
// and the caller's address all come from the headers those two set.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// What the API answers leaves out what isn't there, so a survey's definition reads as it was written.
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull);

builder.AddSignIn();

// The session cookie is sealed with keys the app makes for itself. They are
// kept in the database, each wrapped by a key in the vault, so a restart
// reads the last one's keys and people stay signed in.
var database = builder.Configuration.GetSection("Database").Get<DatabaseOptions>() ?? new();
var sessionKeys = builder.Configuration.GetSection("SessionKeys").Get<SessionKeyOptions>() ?? new();
var protection = builder.Services.AddDataProtection().SetApplicationName("escala");
TokenCredential azure = new DefaultAzureCredential();
if (database.Configured)
{
    builder.Services.AddSingleton(Database.Connect(database, azure));
    builder.Services.AddSingleton<SurveyStore>();
    builder.Services.AddSingleton<SourceNamer>();
    builder.Services.AddSingleton<MessageStore>();
    builder.Services.AddSingleton<MembershipStore>();
    builder.Services.AddSingleton<ZoomStore>();
    builder.Services.AddSingleton<MessageHub>();
    builder.Services.AddHostedService<MessageListener>();
    builder.Services.AddOptions<KeyManagementOptions>()
        .Configure<NpgsqlDataSource>((o, source) => o.XmlRepository = new SessionKeyRing(source));
    if (sessionKeys.VaultKey.Length > 0)
    {
        protection.ProtectKeysWithAzureKeyVault(new Uri(sessionKeys.VaultKey), azure);
    }
    else if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("SessionKeys:VaultKey is not set, so the session keys would be stored unwrapped.");
    }
}
else if (!builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException("Database:Host is not set, so the session keys could not be kept.");
}

// The documents the site shows are read from the storage container.
var documents = builder.Configuration.GetSection("Documents").Get<DocumentOptions>() ?? new();
if (documents.Container.Length > 0)
{
    builder.Services.AddSingleton<IDocuments>(new BlobDocuments(new BlobContainerClient(new Uri(documents.Container), azure)));
}

var app = builder.Build();
if (database.Configured)
{
    await Database.PrepareAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), CancellationToken.None);
    await app.Services.GetRequiredService<SurveyStore>().TrimLogAsync(CancellationToken.None);
}
app.UseForwardedHeaders();
app.Use(async (context, next) =>
{
    // Nothing this service answers may be kept.
    context.Response.Headers.CacheControl = "no-store";
    await next();
});

// The API under /api, and the paths sign-in goes through. The pages are the
// site's server's, not this one's.
app.UseAuthentication();
app.UseAuthorization();
app.MapSignIn();
app.MapSurvey();
app.MapGovernance();
app.MapMeetings();
app.MapMembership();
app.MapMessages();

app.MapGet("/healthz", () => new { status = "ok", version });
app.MapGet("/api", () => new { service = "escala", version });

app.Run();

public partial class Program;
