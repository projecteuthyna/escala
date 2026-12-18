using Azure.Core;
using Azure.Identity;
using Escala.Accounts;
using Escala.Storage;
using Escala.Surveys;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.HttpOverrides;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var version = builder.Configuration["VERSION"] ?? "dev";

// The Container App's ingress ends TLS and forwards the request, so the
// scheme and the caller's address come from its headers.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

builder.AddSignIn();

// The session cookie is sealed with keys the app makes for itself. They are
// kept in the database, each wrapped by a key in the vault, so a restart
// reads the last one's keys and people stay signed in.
var database = builder.Configuration.GetSection("Database").Get<DatabaseOptions>() ?? new();
var sessionKeys = builder.Configuration.GetSection("SessionKeys").Get<SessionKeyOptions>() ?? new();
var protection = builder.Services.AddDataProtection().SetApplicationName("escala");
if (database.Configured)
{
    TokenCredential azure = new DefaultAzureCredential();
    builder.Services.AddSingleton(Database.Connect(database, azure));
    builder.Services.AddSingleton<SurveyStore>();
    builder.Services.AddSingleton<SourceNamer>();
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

var app = builder.Build();
if (database.Configured)
{
    await Database.PrepareAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), CancellationToken.None);
    await app.Services.GetRequiredService<SurveyStore>().TrimLogAsync(CancellationToken.None);
}
app.UseForwardedHeaders();
app.Use(async (context, next) =>
{
    // The site's script and styles may be kept, and are checked on each use; nothing else is.
    context.Response.Headers.CacheControl = context.Request.Path.StartsWithSegments("/assets") ? "no-cache" : "no-store";
    await next();
});

// One container serves all of it: the site's pages at the root, built from
// src/web into wwwroot, and the API under /api.
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapSignIn();
app.MapSurvey();

app.MapGet("/healthz", () => new { status = "ok", version });
app.MapGet("/api", () => new { service = "escala", version });

app.Run();

public partial class Program;
