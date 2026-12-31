using System.Security.Claims;
using Azure.Core;
using Azure.Identity;
using Escala.Membership;
using Escala.Messages;
using Escala.News;
using Escala.Surveys;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Escala.Accounts;

public static class SignIn
{
    /// <summary>The claims the session keeps. Everything else the tenant sends is dropped.</summary>
    public static class Claims
    {
        public const string AccountId = "oid";
        public const string Name = "name";
        public const string Email = "email";

        /// <summary>A role the account holds on the app, one claim for each. An account with none has no such claim.</summary>
        public const string Role = "roles";

        /// <summary>What the tenant asks for at sign-out, to end this person's session without asking which.</summary>
        public const string SignOutHint = "login_hint";
    }

    private const string Either = "either";

    private sealed record Me(Guid? Id, string Name, string Email, bool Admin, bool Messages, bool Member, bool News);

    public static void AddSignIn(this WebApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection("SignIn").Get<SignInOptions>() ?? new();
        if (options.ClientSecret.Length == 0 && !builder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException("SignIn:ClientSecret is not set, so nobody could sign in.");
        }

        builder.Services
            .AddAuthentication(o =>
            {
                o.DefaultScheme = Either;
                o.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                o.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            // A browser is signed in by its cookie, and an app on a phone by the token it sends.
            .AddPolicyScheme(Either, null, o => o.ForwardDefaultSelector = context =>
                AppSignIn.TokenOf(context.Request) is null ? CookieAuthenticationDefaults.AuthenticationScheme : AppSignIn.Scheme)
            .AddScheme<AuthenticationSchemeOptions, AppSessionHandler>(AppSignIn.Scheme, null)
            .AddCookie(o =>
            {
                o.Cookie.Name = "escala.session";
                o.Cookie.HttpOnly = true;
                // Lax: the cookie comes back on the return from the sign-in
                // page, and is not sent with a request another site makes.
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                o.ExpireTimeSpan = TimeSpan.FromDays(14);
                o.SlidingExpiration = true;
            })
            .AddOpenIdConnect(o =>
            {
                o.Authority = options.Authority;
                o.ClientId = options.ClientId;
                o.ClientSecret = options.ClientSecret;
                o.ResponseType = OpenIdConnectResponseType.Code;
                o.ResponseMode = OpenIdConnectResponseMode.Query;
                o.UsePkce = true;
                // The tenant answers with a plain redirect, so these need not cross sites either.
                o.CorrelationCookie.SameSite = SameSiteMode.Lax;
                o.NonceCookie.SameSite = SameSiteMode.Lax;
                o.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                o.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                o.CallbackPath = "/signin-oidc";
                o.SignedOutCallbackPath = "/signout-callback-oidc";
                o.SignedOutRedirectUri = "/";
                o.MapInboundClaims = false;
                o.GetClaimsFromUserInfoEndpoint = false;
                o.SaveTokens = false;
                o.Scope.Clear();
                o.Scope.Add("openid");
                o.Scope.Add("profile");
                o.Scope.Add("email");
                o.Events.OnTokenValidated = context =>
                {
                    var from = context.Principal!;
                    var kept = new ClaimsIdentity(CookieAuthenticationDefaults.AuthenticationScheme, Claims.Name, null);
                    Keep(kept, Claims.AccountId, from.FindFirstValue("oid"));
                    Keep(kept, Claims.Name, from.FindFirstValue("name"));
                    Keep(kept, Claims.Email, from.FindFirstValue("email") ?? from.FindFirstValue("preferred_username"));
                    Keep(kept, Claims.SignOutHint, from.FindFirstValue("login_hint"));
                    foreach (var role in from.FindAll("roles"))
                    {
                        Keep(kept, Claims.Role, role.Value);
                    }
                    context.Principal = new ClaimsPrincipal(kept);
                    return Task.CompletedTask;
                };
                // Coming back without having signed in: it was canceled, or this
                // browser no longer holds the cookie it began with, or never did.
                o.Events.OnRemoteFailure = context =>
                {
                    context.Response.Redirect(UnfinishedPage(context.Properties));
                    context.HandleResponse();
                    return Task.CompletedTask;
                };
                o.Events.OnRedirectToIdentityProviderForSignOut = context =>
                {
                    if (context.HttpContext.User.FindFirstValue(Claims.SignOutHint) is { } hint)
                    {
                        context.ProtocolMessage.SetParameter("logout_hint", hint);
                    }
                    return Task.CompletedTask;
                };
            });
        builder.Services.AddAuthorization();

        builder.Services.AddHttpClient();
        builder.Services.AddKeyedSingleton<TokenCredential>("directory",
            (_, _) => new ClientSecretCredential(options.TenantId, options.ClientId, options.ClientSecret));
        builder.Services.AddTransient<IAccountDirectory>(services => new GraphAccountDirectory(
            services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(GraphAccountDirectory)),
            services.GetRequiredKeyedService<TokenCredential>("directory"),
            options,
            services.GetRequiredService<ILogger<GraphAccountDirectory>>()));
    }

    private static void Keep(ClaimsIdentity identity, string type, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            identity.AddClaim(new Claim(type, value));
        }
    }

    /// <summary>
    /// Where signing in ends: the page asked for when it is one of the site's
    /// own, and the home page otherwise. A path on this site starts with one
    /// slash; anything else could send the browser somewhere else.
    /// </summary>
    public static string PageToReturnTo(string? asked) =>
        asked is { Length: > 1 and <= 512 }
        && asked[0] == '/' && asked[1] is not ('/' or '\\')
        && !asked.Any(c => char.IsControl(c) || c == '\\')
            ? asked
            : "/";

    /// <summary>Kept with a sign-in that asked to open on making an account, so trying again does too.</summary>
    private const string Creating = "create";

    /// <summary>The site's page for a sign-in that didn't finish. What the sign-in began with is null when it can't be read.</summary>
    private static string UnfinishedPage(AuthenticationProperties? began)
    {
        var page = $"/sign-in-unfinished?return={Uri.EscapeDataString(PageToReturnTo(began?.RedirectUri))}";
        return began?.Items.ContainsKey(Creating) == true ? $"{page}&create=1" : page;
    }

    /// <summary>Sends the browser to sign in, or to make an account, and then to a page of the site's.</summary>
    internal static IResult Begin(string page, bool create)
    {
        var begin = new OpenIdConnectChallengeProperties { RedirectUri = page };
        if (create)
        {
            begin.Prompt = "create";
            begin.Items[Creating] = "1";
        }
        return Results.Challenge(begin, [OpenIdConnectDefaults.AuthenticationScheme]);
    }

    public static void MapSignIn(this WebApplication app)
    {
        // A request that changes something has to come from our own pages.
        // The session cookie is not sent across sites; this refuses the rest.
        app.Use(async (context, next) =>
        {
            if (HttpMethods.IsPost(context.Request.Method)
                && context.Request.Headers.Origin.FirstOrDefault() is { } origin
                && origin != $"{context.Request.Scheme}://{context.Request.Host}")
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            await next();
        });

        // Signing in ends where it began: `return` names the page the person was on.
        // `create` asks the tenant to open on making an account. Where it doesn't, its sign-in page has the way to make one.
        app.MapGet("/signin", (HttpContext context, string? @return, string? create) =>
        {
            if (context.User.Identity?.IsAuthenticated == true)
            {
                return Results.Redirect(PageToReturnTo(@return));
            }
            return Begin(PageToReturnTo(@return), create is not null);
        });

        // Ends the session here, then at the tenant, which sends the browser back.
        app.MapPost("/signout", (HttpContext context) => context.User.Identity?.IsAuthenticated == true
            ? Results.SignOut(new AuthenticationProperties { RedirectUri = "/" },
                [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme])
            : Results.Redirect("/"));

        // Who is signed in. A member goes by the name the app keeps for them, which is theirs to change.
        app.MapGet("/api/me", async (HttpContext context, CancellationToken cancellationToken) =>
        {
            var user = context.User;
            if (user.Identity?.IsAuthenticated != true)
            {
                return Results.Unauthorized();
            }
            var standing = await Access.StandingAsync(context, cancellationToken);
            var member = standing?.Capabilities.Contains(Capabilities.Member) == true;
            // Whether there is a story they haven't had the chance to see.
            var news = Access.MayReadTheNews(standing) && context.RequestServices.GetService<StoryStore>() is { } stories && await stories.AnyNewAsync(standing!.Id, cancellationToken);
            return Results.Ok(new Me(SurveyEndpoints.AccountOf(user), (member ? standing!.Name : user.FindFirstValue(Claims.Name)) ?? "", user.FindFirstValue(Claims.Email) ?? "",
                Access.MayAdminister(user), Access.MayUseMessages(standing), member, news));
        });

        // Deletes the account of whoever is signed in, and no other: the id
        // comes from the session, never from the request.
        app.MapPost("/api/me/delete", async (HttpContext context, IAccountDirectory directory, CancellationToken cancellationToken) =>
        {
            if (context.User.Identity?.IsAuthenticated != true || context.User.FindFirstValue(Claims.AccountId) is not { } accountId)
            {
                return Results.Unauthorized();
            }
            await directory.DeleteAsync(accountId, cancellationToken);
            if (context.RequestServices.GetService<SurveyStore>() is { } surveys && SurveyEndpoints.AccountOf(context.User) is { } account)
            {
                await surveys.ForgetAccountAsync(account, cancellationToken);
            }
            if (context.RequestServices.GetService<MessageStore>() is { } messages && SurveyEndpoints.AccountOf(context.User) is { } person)
            {
                await messages.ForgetAccountAsync(person, cancellationToken);
            }
            if (context.RequestServices.GetService<MembershipStore>() is { } members && SurveyEndpoints.AccountOf(context.User) is { } member)
            {
                await members.ForgetAccountAsync(member, cancellationToken);
            }
            if (context.RequestServices.GetService<AppSessionStore>() is { } sessions && SurveyEndpoints.AccountOf(context.User) is { } phones)
            {
                await sessions.ForgetAccountAsync(phones, cancellationToken);
            }
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });
    }
}
