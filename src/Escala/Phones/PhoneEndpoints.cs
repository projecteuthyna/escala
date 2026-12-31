using System.Text.RegularExpressions;
using Azure.Core;
using Escala.Accounts;
using Microsoft.AspNetCore.Mvc;

namespace Escala.Phones;

public static partial class PhoneEndpoints
{
    private sealed record PhoneGiven(string? System, string? Token, bool? Sandbox);
    private sealed record PhoneGone(string? Token);
    private sealed record WantsGiven(bool? Messages, bool? News, bool? Governance);

    /// <summary>What reaches phones, for each kind that has been set up. With neither, nothing is sent and no phone is kept.</summary>
    public static void AddPhones(this WebApplicationBuilder builder, TokenCredential azure)
    {
        var apple = builder.Configuration.GetSection("Phones:Apple").Get<AppleOptions>() ?? new();
        var google = builder.Configuration.GetSection("Phones:Google").Get<GoogleOptions>() ?? new();
        builder.Services.AddSingleton<PhoneStore>();
        builder.Services.AddSingleton<Announcements>();
        // An answer that takes longer than this is tried again; it is well inside the time a telling is taken for.
        HttpClient Http() => new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(30) }) { Timeout = TimeSpan.FromSeconds(15) };
        if (apple.Configured)
        {
            builder.Services.AddSingleton<ICarrier>(_ => new AppleCarrier(Http(), apple, AppleCarrier.InVault(apple, azure)));
        }
        if (google.Configured)
        {
            builder.Services.AddSingleton<ICarrier>(_ =>
            {
                var http = Http();
                return new GoogleCarrier(http, google, GoogleCarrier.TokenFor(http, google, azure));
            });
        }
        if (apple.Configured || google.Configured)
        {
            builder.Services.AddHostedService<PhoneSender>();
        }
    }

    public static void MapPhones(this WebApplication app)
    {
        // For members, from the app on their phone.
        var allowed = app.MapGroup("/api/phones").AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            if (await Access.StandingAsync(http, http.RequestAborted) is not { } account || !Access.MayBeToldByPhone(account))
            {
                return Results.NotFound();
            }
            http.Items[typeof(AccountStanding)] = account;
            return await next(context);
        }).WithMetadata(new RequestSizeLimitAttribute(16 * 1024));
        static Guid Me(HttpContext context) => ((AccountStanding)context.Items[typeof(AccountStanding)]!).Id;

        // The app says which phone it is on each time it opens, since a phone's token changes.
        allowed.MapPost("", async (PhoneGiven given, HttpContext context, PhoneStore phones, IEnumerable<ICarrier> carriers, CancellationToken cancellationToken) =>
        {
            if (given is not { System: { } system, Token: { } token } || !IsToken(system, token))
            {
                return Results.BadRequest();
            }
            if (!carriers.Any(each => each.System == system))
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
            await phones.KeepAsync(Me(context), system, token, given.Sandbox ?? false, cancellationToken);
            return Results.NoContent();
        });

        allowed.MapPost("/forget", async (PhoneGone given, HttpContext context, PhoneStore phones, CancellationToken cancellationToken) =>
        {
            await phones.ForgetAsync(Me(context), given.Token ?? "", cancellationToken);
            return Results.NoContent();
        });

        // What an announcement says. The phone was given only its id.
        allowed.MapGet("/announcements/{id:guid}", async (Guid id, HttpContext context, Announcements announcements, CancellationToken cancellationToken) =>
            await announcements.FindAsync(id, Me(context), cancellationToken) is { } said ? Results.Ok(said) : Results.NotFound());

        // What someone wants their phones to tell them of.
        allowed.MapGet("/wants", (HttpContext context, Announcements announcements, CancellationToken cancellationToken) => announcements.WantsAsync(Me(context), cancellationToken));
        allowed.MapPost("/wants", async (WantsGiven given, HttpContext context, Announcements announcements, CancellationToken cancellationToken) =>
        {
            await announcements.WantAsync(Me(context), given.Messages, given.News, given.Governance, cancellationToken);
            return Results.NoContent();
        });
    }

    /// <summary>Whether this could be a phone's token. Apple's goes in an address, so it may hold nothing else.</summary>
    public static bool IsToken(string system, string token) => system switch
    {
        Systems.Apple => AppleToken().IsMatch(token),
        Systems.Android => AndroidToken().IsMatch(token),
        _ => false,
    };

    [GeneratedRegex(@"\A[0-9a-fA-F]{64,200}\z")]
    private static partial Regex AppleToken();

    [GeneratedRegex(@"\A[A-Za-z0-9_:.\-]{20,4096}\z")]
    private static partial Regex AndroidToken();
}
