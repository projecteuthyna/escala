using Azure.Core;
using Azure.Identity;
using Azure.Storage.Blobs;
using Escala.Accounts;
using Escala.Admin;
using Escala.Archive;
using Escala.Connector;
using Escala.Governance;
using Escala.Home;
using Escala.Membership;
using Escala.Messages;
using Escala.News;
using Escala.Phones;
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
    builder.Services.AddSingleton<JobLog>();
    builder.Services.AddSingleton<AdminStore>();
    builder.Services.AddSingleton<SourceNamer>();
    builder.Services.AddSingleton<MessageStore>();
    builder.Services.AddSingleton<AccountStore>();
    builder.Services.AddSingleton<AppSessionStore>();
    builder.Services.AddSingleton<MembershipStore>();
    builder.Services.AddSingleton<MeetingStore>();
    builder.Services.AddSingleton<GoodToKnowStore>();
    builder.Services.AddSingleton<ZoomStore>();
    builder.Services.AddSingleton<StoryStore>();
    builder.Services.AddSingleton<MessageHub>();
    builder.Services.AddHostedService<MessageListener>();
    builder.Services.AddHostedService<LogKeeper>();
    builder.AddPhones(azure);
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

// The mail the building is sent, kept as it came. A story in News shows a document from it.
if (documents.RecordContainer.Length > 0)
{
    builder.Services.AddKeyedSingleton<IDocuments>(DocumentOptions.Record, new BlobDocuments(new BlobContainerClient(new Uri(documents.RecordContainer), azure)));
}

// The archive: the records of the meetings and the governing documents, kept
// in the database to be searched by what they mean. The keeper brings it up to
// date from the container; a developer's machine does that only when told to.
var meaning = builder.Configuration.GetSection("Meaning").Get<MeaningOptions>() ?? new();
if (database.Configured)
{
    builder.Services.AddSingleton<ArchiveStore>();
    if (!builder.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Archive:Keep"))
    {
        builder.Services.AddHostedService<ArchiveKeeper>();
        if (meaning.Endpoint.Length > 0)
        {
            builder.Services.AddSingleton<IMeaning>(new AzureMeaning(new HttpClient { Timeout = TimeSpan.FromSeconds(60) }, meaning, azure));
        }
    }
}

// The server logs, which the admin pages count visits and errors from.
var logs = builder.Configuration.GetSection("Logs").Get<LogOptions>() ?? new();
if (logs.Workspace.Length > 0)
{
    builder.Services.AddSingleton<ISiteLogs>(new WorkspaceLogs(new HttpClient { Timeout = TimeSpan.FromSeconds(30) }, logs, azure));
}

// The mailboxes behind the addresses the site gives out, which the admin pages count unread mail in.
var mail = builder.Configuration.GetSection("Mail").Get<MailOptions>() ?? new();
if (mail.Mailboxes.Length > 0)
{
    builder.Services.AddSingleton<IMailboxes>(new GraphMailboxes(new HttpClient { Timeout = TimeSpan.FromSeconds(10) }, mail, azure));
}

// The connector: what Claude and other agents keep the site's changing parts
// through. Stateless, so any copy of the service answers any request.
var connector = builder.Configuration.GetSection("Connector").Get<ConnectorOptions>() ?? new();
if (connector.Configured && database.Configured)
{
    builder.Services.AddConnectorAccess(connector);
    builder.Services
        .AddMcpServer(o =>
        {
            o.ServerInfo = ServerIdentity.Implementation(version);
            o.ServerInstructions = ServerIdentity.Instructions;
        })
        .WithHttpTransport(o => o.Stateless = true)
        .WithTools<ContentTools>()
        .WithTools<NewsTools>()
        .WithTools<ArchiveTools>();
}

var app = builder.Build();
if (database.Configured)
{
    await Database.PrepareAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), CancellationToken.None);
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
app.MapArchive();
app.MapHome();
if (connector.Configured && database.Configured)
{
    app.MapConnectorSignIn(connector);
    app.MapMcp("/mcp").RequireAuthorization(ConnectorAccess.Policy);
}
if (database.Configured)
{
    app.MapNews();
    app.MapPhones();
    app.MapAppSignIn(builder.Configuration.GetSection("AppSignIn").Get<AppSignInOptions>() ?? new());
}
app.MapMembership();
app.MapMessages();
app.MapAdmin(version);

app.MapGet("/healthz", () => new { status = "ok", version });
app.MapGet("/api", () => new { service = "escala", version });

app.Run();

public partial class Program;
