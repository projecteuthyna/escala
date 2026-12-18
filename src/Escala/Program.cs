using Microsoft.AspNetCore.HttpOverrides;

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

var app = builder.Build();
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

app.MapGet("/healthz", () => new { status = "ok", version });
app.MapGet("/api", () => new { service = "escala", version });

app.Run();

public partial class Program;
