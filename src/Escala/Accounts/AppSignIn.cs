using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Escala.Surveys;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Escala.Accounts;

public sealed class AppSignInOptions
{
    /// <summary>
    /// Where the app is given its code: a page of the site's own, which the
    /// phone hands to our app and to no other. A developer's machine, which
    /// Apple and Google can't look at to see whose it is, uses an address of
    /// the app's own.
    /// </summary>
    public string ReturnTo { get; set; } = "https://insideescala.com/app/signed-in";
}

/// <summary>Whoever signed in: what the app's session keeps of them.</summary>
public sealed record AppPerson(Guid Id, string Name, string Email);

/// <summary>
/// The sign-ins of the apps on people's phones. Each is a token the phone
/// holds, and the table keeps only a hash of it. A code stands for a sign-in
/// that has just finished in the phone's browser, until the app that began it
/// trades it for a token.
/// </summary>
public sealed class AppSessionStore(NpgsqlDataSource database)
{
    /// <summary>How long an app can go unused and still be signed in.</summary>
    public static readonly TimeSpan Unused = TimeSpan.FromDays(180);

    /// <summary>How long a code can be traded.</summary>
    public static readonly TimeSpan CodeLasts = TimeSpan.FromMinutes(2);

    private static string Made() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
    private static byte[] Hash(string made) => SHA256.HashData(Encoding.UTF8.GetBytes(made));

    /// <summary>The challenge for a verifier (RFC 7636, S256).</summary>
    public static string ChallengeOf(string verifier) => Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    /// <summary>Makes a code for someone who has just signed in, for the app that holds the challenge's verifier.</summary>
    public async Task<string> CodeAsync(AppPerson who, string challenge, CancellationToken cancellationToken)
    {
        var code = Made();
        await Run("delete from app_codes where made_at < now() - $1", cancellationToken, CodeLasts);
        await Run("insert into app_codes (hash, challenge, account_id, name, email) values ($1, $2, $3, $4, $5)", cancellationToken,
            Hash(code), challenge, who.Id, who.Name, who.Email);
        return code;
    }

    /// <summary>Trades a code for a token, or null where it isn't good. A code is good once, whoever tries it.</summary>
    public async Task<string?> TradeAsync(string code, string verifier, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        AppPerson who;
        await using (var take = Command(new NpgsqlCommand(
            "delete from app_codes where hash = $1 returning challenge, account_id, name, email, made_at > now() - $2", connection), Hash(code), CodeLasts))
        await using (var reader = await take.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }
            var theirs = CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(reader.GetString(0)), Encoding.ASCII.GetBytes(ChallengeOf(verifier)));
            if (!theirs || !reader.GetBoolean(4))
            {
                await reader.CloseAsync();
                await transaction.CommitAsync(cancellationToken);
                return null;
            }
            who = new AppPerson(reader.GetGuid(1), reader.GetString(2), reader.GetString(3));
        }
        var token = Made();
        await using (var keep = Command(new NpgsqlCommand(
            "insert into app_sessions (hash, account_id, name, email) values ($1, $2, $3, $4)", connection), Hash(token), who.Id, who.Name, who.Email))
        {
            await keep.ExecuteNonQueryAsync(cancellationToken);
        }
        await using (var old = Command(new NpgsqlCommand("delete from app_sessions where used_at < now() - $1", connection), Unused))
        {
            await old.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return token;
    }

    /// <summary>Whose a token is, or null for one that is no good. Using it keeps it good.</summary>
    public async Task<AppPerson?> WhoseAsync(string token, CancellationToken cancellationToken)
    {
        var hash = Hash(token);
        AppPerson who;
        bool stale;
        await using (var find = Command(database.CreateCommand(
            "select account_id, name, email, used_at < now() - interval '1 day' from app_sessions where hash = $1 and used_at > now() - $2"), hash, Unused))
        await using (var reader = await find.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }
            (who, stale) = (new AppPerson(reader.GetGuid(0), reader.GetString(1), reader.GetString(2)), reader.GetBoolean(3));
        }
        if (stale)
        {
            await Run("update app_sessions set used_at = now() where hash = $1", cancellationToken, hash);
        }
        return who;
    }

    /// <summary>Ends one sign-in.</summary>
    public Task EndAsync(string token, CancellationToken cancellationToken) => Run("delete from app_sessions where hash = $1", cancellationToken, Hash(token));

    /// <summary>Ends every sign-in of an account that has been deleted.</summary>
    public async Task ForgetAccountAsync(Guid account, CancellationToken cancellationToken)
    {
        await Run("delete from app_codes where account_id = $1", cancellationToken, account);
        await Run("delete from app_sessions where account_id = $1", cancellationToken, account);
    }

    private static NpgsqlCommand Command(NpgsqlCommand command, params object[] values)
    {
        foreach (var value in values)
        {
            command.Parameters.AddWithValue(value);
        }
        return command;
    }

    private async Task Run(string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = Command(database.CreateCommand(sql), values);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

/// <summary>
/// Signs a request in by the token an app sends with it. It never holds a
/// role: running the site is done on the site, where a sign-in is short and
/// says what the tenant says now.
/// </summary>
public sealed class AppSessionHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (AppSignIn.TokenOf(Request) is not { } token || Context.RequestServices.GetService<AppSessionStore>() is not { } sessions
            || await sessions.WhoseAsync(token, Context.RequestAborted) is not { } who)
        {
            return AuthenticateResult.NoResult();
        }
        var identity = new ClaimsIdentity(Scheme.Name, SignIn.Claims.Name, null);
        identity.AddClaim(new Claim(SignIn.Claims.AccountId, who.Id.ToString()));
        identity.AddClaim(new Claim(SignIn.Claims.Name, who.Name));
        identity.AddClaim(new Claim(SignIn.Claims.Email, who.Email));
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}

/// <summary>
/// Signing in on a phone. The app opens `/app/signin` in the phone's own
/// browser sheet with a challenge only it can answer. The person signs in as
/// they do on the site, and the sheet ends at an address the phone gives to the
/// app, with a code on it. The app trades the code for a token.
/// </summary>
public static partial class AppSignIn
{
    /// <summary>The scheme a request from an app is signed in by.</summary>
    public const string Scheme = "app";
    private const string Path = "/app/signin";

    private sealed record Traded(string? Code, string? Verifier);

    /// <summary>The token an app sent, or null. The connector's go to its own path and are not these.</summary>
    public static string? TokenOf(HttpRequest request) =>
        request.Headers.Authorization.ToString() is { } given && given.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) && !request.Path.StartsWithSegments("/mcp")
            ? given["Bearer ".Length..].Trim()
            : null;

    public static void MapAppSignIn(this WebApplication app, AppSignInOptions options)
    {
        // Comes back here once they have signed in, with the site's own session, which the code is made from.
        app.MapGet(Path, async (HttpContext context, string? challenge, string? create, AppSessionStore sessions, CancellationToken cancellationToken) =>
        {
            if (challenge is null || !Challenge().IsMatch(challenge))
            {
                return Results.BadRequest();
            }
            if (SurveyEndpoints.AccountOf(context.User) is not { } account)
            {
                return SignIn.Begin($"{Path}?challenge={challenge}", create is not null);
            }
            var who = new AppPerson(account, context.User.FindFirstValue(SignIn.Claims.Name) ?? "", context.User.FindFirstValue(SignIn.Claims.Email) ?? "");
            return Results.Redirect($"{options.ReturnTo}?code={await sessions.CodeAsync(who, challenge, cancellationToken)}");
        });

        app.MapPost("/api/app/token", async (Traded given, AppSessionStore sessions, CancellationToken cancellationToken) =>
            given is { Code: { Length: > 0 and <= 100 } code, Verifier: { Length: >= 43 and <= 128 } verifier }
            && await sessions.TradeAsync(code, verifier, cancellationToken) is { } token
                ? Results.Ok(new { token })
                : Results.BadRequest()).WithMetadata(new RequestSizeLimitAttribute(4 * 1024));

        app.MapPost("/api/app/signout", async (HttpContext context, AppSessionStore sessions, CancellationToken cancellationToken) =>
        {
            if (TokenOf(context.Request) is { } token)
            {
                await sessions.EndAsync(token, cancellationToken);
            }
            return Results.NoContent();
        });
    }

    [GeneratedRegex(@"\A[A-Za-z0-9_-]{43}\z")]
    private static partial Regex Challenge();
}
