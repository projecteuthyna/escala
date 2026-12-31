using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Core;
using Azure.Security.KeyVault.Keys.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace Escala.Phones;

/// <summary>What came of handing a telling over: it was taken, the app is no longer on the phone, it can be tried again, or it never will be taken.</summary>
public enum Handed { Taken, Gone, Later, Refused }

/// <summary>
/// The company that reaches a kind of phone. What it is given says that
/// something came and where, by ids that mean nothing outside the app: no
/// name, and nothing anyone wrote. The phone asks this service for the rest.
/// </summary>
public interface ICarrier
{
    string System { get; }

    /// <summary>Hands a telling over. New is how much is new to whoever's phone it is. Why is the company's own word for anything but yes.</summary>
    Task<(Handed Handed, string Why)> HandAsync(Telling telling, long @new, CancellationToken cancellationToken);
}

public sealed class AppleOptions
{
    /// <summary>The app's bundle id.</summary>
    public string App { get; set; } = "";
    public string Team { get; set; } = "";

    /// <summary>The id Apple gave the key.</summary>
    public string KeyId { get; set; } = "";

    /// <summary>The key's address in the vault. It signs there and is never read out.</summary>
    public string VaultKey { get; set; } = "";

    public bool Configured => App.Length > 0 && Team.Length > 0 && KeyId.Length > 0 && VaultKey.Length > 0;
}

public sealed class GoogleOptions
{
    /// <summary>The Firebase project's id.</summary>
    public string Project { get; set; } = "";

    /// <summary>The Google service account that may send, by its email.</summary>
    public string ServiceAccount { get; set; } = "";

    /// <summary>The identity provider in Google that trusts this service's Azure identity, by its whole name, starting `//iam.googleapis.com/`.</summary>
    public string Provider { get; set; } = "";

    /// <summary>What the Azure identity's token is asked for, which the provider expects as its audience.</summary>
    public string Scope { get; set; } = "";

    public bool Configured => Project.Length > 0 && ServiceAccount.Length > 0 && Provider.Length > 0 && Scope.Length > 0;
}

/// <summary>A token that is kept until it is close to its end, and asked for once however many want it.</summary>
public sealed class KeptToken(Func<CancellationToken, Task<(string Token, DateTimeOffset Until)>> make)
{
    private readonly SemaphoreSlim one = new(1, 1);
    private (string Token, DateTimeOffset Until) kept = ("", DateTimeOffset.MinValue);

    public async Task<string> GetAsync(CancellationToken cancellationToken)
    {
        await one.WaitAsync(cancellationToken);
        try
        {
            if (kept.Until <= DateTimeOffset.UtcNow)
            {
                kept = await make(cancellationToken);
            }
            return kept.Token;
        }
        finally
        {
            one.Release();
        }
    }

    /// <summary>Drops a token that was refused, unless another has taken its place.</summary>
    public async Task DropAsync(string refused, CancellationToken cancellationToken)
    {
        await one.WaitAsync(cancellationToken);
        try
        {
            if (kept.Token == refused)
            {
                kept = ("", DateTimeOffset.MinValue);
            }
        }
        finally
        {
            one.Release();
        }
    }
}

/// <summary>iPhones and iPads, by Apple's push service.</summary>
public sealed class AppleCarrier : ICarrier
{
    private readonly HttpClient http;
    private readonly AppleOptions options;
    private readonly KeptToken token;

    /// <summary>Sign makes an ES256 signature of what it is given.</summary>
    public AppleCarrier(HttpClient http, AppleOptions options, Func<byte[], CancellationToken, Task<byte[]>> sign)
    {
        (this.http, this.options) = (http, options);
        token = new KeptToken(async cancellationToken =>
        {
            // Apple takes a token for an hour, and asks that one be used for at least twenty minutes.
            var now = DateTimeOffset.UtcNow;
            var head = Base64UrlEncoder.Encode(JsonSerializer.Serialize(new { alg = "ES256", kid = options.KeyId }));
            var body = Base64UrlEncoder.Encode(JsonSerializer.Serialize(new { iss = options.Team, iat = now.ToUnixTimeSeconds() }));
            var signature = await sign(Encoding.ASCII.GetBytes($"{head}.{body}"), cancellationToken);
            return ($"{head}.{body}.{Base64UrlEncoder.Encode(signature)}", now.AddMinutes(45));
        });
    }

    /// <summary>Signs with the key in the vault.</summary>
    public static Func<byte[], CancellationToken, Task<byte[]>> InVault(AppleOptions options, TokenCredential azure)
    {
        var key = new CryptographyClient(new Uri(options.VaultKey), azure);
        return async (data, cancellationToken) => (await key.SignDataAsync(SignatureAlgorithm.ES256, data, cancellationToken)).Signature;
    }

    public string System => Systems.Apple;

    public async Task<(Handed Handed, string Why)> HandAsync(Telling telling, long @new, CancellationToken cancellationToken)
    {
        var bearer = await token.GetAsync(cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://{(telling.Sandbox ? "api.sandbox.push.apple.com" : "api.push.apple.com")}/3/device/{telling.Token}")
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact,
            Content = JsonContent.Create(telling.Message is { } message ? Message(telling, message, @new)
                : telling.Announcement is { } announcement ? Announcement(announcement) : LookAgain(telling)),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("bearer", bearer);
        request.Headers.Add("apns-topic", options.App);
        var quiet = telling is { Message: null, Announcement: null };
        request.Headers.Add("apns-push-type", quiet ? "background" : "alert");
        request.Headers.Add("apns-priority", quiet ? "5" : "10");
        request.Headers.Add("apns-expiration", DateTimeOffset.UtcNow.AddDays(1).ToUnixTimeSeconds().ToString());
        if (telling.Message is { } id)
        {
            // Told twice, a message is still one notification.
            request.Headers.Add("apns-collapse-id", $"message-{id}");
        }
        else if (telling.Announcement is { } told)
        {
            request.Headers.Add("apns-collapse-id", $"announcement-{told}");
        }
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return (Handed.Taken, "");
        }
        var why = Reason(await response.Content.ReadAsStringAsync(cancellationToken));
        if (why is "ExpiredProviderToken" or "InvalidProviderToken")
        {
            await token.DropAsync(bearer, cancellationToken);
            return (Handed.Later, why);
        }
        return (response.StatusCode, why) switch
        {
            (HttpStatusCode.Gone, _) or (_, "BadDeviceToken" or "DeviceTokenNotForTopic") => (Handed.Gone, why),
            (HttpStatusCode.TooManyRequests, _) or ( >= HttpStatusCode.InternalServerError, _) => (Handed.Later, why),
            _ => (Handed.Refused, why),
        };
    }

    /// <summary>`mutable-content` has the app put the words in before it is shown. These are what is shown if it can't.</summary>
    private static JsonObject Message(Telling telling, long message, long @new) => new()
    {
        ["aps"] = new JsonObject
        {
            ["alert"] = new JsonObject { ["title"] = "Inside Escala", ["body"] = "You have a new message." },
            ["badge"] = @new,
            ["sound"] = "default",
            ["thread-id"] = telling.Conversation.ToString(),
            ["mutable-content"] = 1,
        },
        ["conversation"] = telling.Conversation.ToString(),
        ["message"] = message,
    };

    private static JsonObject Announcement(Guid announcement) => new()
    {
        ["aps"] = new JsonObject
        {
            ["alert"] = new JsonObject { ["title"] = "Inside Escala", ["body"] = "There’s something new." },
            ["sound"] = "default",
            ["mutable-content"] = 1,
        },
        ["announcement"] = announcement.ToString(),
    };

    private static JsonObject LookAgain(Telling telling) => new()
    {
        ["aps"] = new JsonObject { ["content-available"] = 1 },
        ["conversation"] = telling.Conversation.ToString(),
    };

    private static string Reason(string answered)
    {
        try
        {
            return JsonNode.Parse(answered)?["reason"]?.GetValue<string>() ?? "";
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException)
        {
            return "";
        }
    }
}

/// <summary>Android phones, by Firebase Cloud Messaging.</summary>
public sealed class GoogleCarrier(HttpClient http, GoogleOptions options, KeptToken token) : ICarrier
{
    /// <summary>
    /// Google's token for the service account that may send. The service's
    /// Azure identity is exchanged for it, so there is no key of Google's to keep.
    /// </summary>
    public static KeptToken TokenFor(HttpClient http, GoogleOptions options, TokenCredential azure) => new(async cancellationToken =>
    {
        var ours = await azure.GetTokenAsync(new TokenRequestContext([options.Scope]), cancellationToken);
        using var exchanged = await http.PostAsJsonAsync("https://sts.googleapis.com/v1/token", new
        {
            grantType = "urn:ietf:params:oauth:grant-type:token-exchange",
            audience = options.Provider,
            scope = "https://www.googleapis.com/auth/cloud-platform",
            requestedTokenType = "urn:ietf:params:oauth:token-type:access_token",
            subjectToken = ours.Token,
            subjectTokenType = "urn:ietf:params:oauth:token-type:jwt",
        }, cancellationToken);
        exchanged.EnsureSuccessStatusCode();
        var federated = (await exchanged.Content.ReadFromJsonAsync<JsonObject>(cancellationToken))!["access_token"]!.GetValue<string>();

        using var asked = new HttpRequestMessage(HttpMethod.Post,
            $"https://iamcredentials.googleapis.com/v1/projects/-/serviceAccounts/{options.ServiceAccount}:generateAccessToken")
        {
            Content = JsonContent.Create(new { scope = new[] { "https://www.googleapis.com/auth/firebase.messaging" }, lifetime = "3600s" }),
        };
        asked.Headers.Authorization = new AuthenticationHeaderValue("Bearer", federated);
        using var given = await http.SendAsync(asked, cancellationToken);
        given.EnsureSuccessStatusCode();
        var answer = (await given.Content.ReadFromJsonAsync<JsonObject>(cancellationToken))!;
        return (answer["accessToken"]!.GetValue<string>(), answer["expireTime"]!.GetValue<DateTimeOffset>().AddMinutes(-5));
    });

    public string System => Systems.Android;

    public async Task<(Handed Handed, string Why)> HandAsync(Telling telling, long @new, CancellationToken cancellationToken)
    {
        var bearer = await token.GetAsync(cancellationToken);
        // Data alone, with nothing for the phone to show by itself: the app makes the notification.
        var data = new JsonObject();
        if (telling.Conversation is { } conversation)
        {
            data["conversation"] = conversation.ToString();
        }
        if (telling.Announcement is { } announcement)
        {
            data["announcement"] = announcement.ToString();
        }
        if (telling.Message is { } message)
        {
            data["message"] = message.ToString();
            data["new"] = @new.ToString();
        }
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://fcm.googleapis.com/v1/projects/{options.Project}/messages:send")
        {
            Content = JsonContent.Create(new JsonObject
            {
                ["message"] = new JsonObject
                {
                    ["token"] = telling.Token,
                    ["data"] = data,
                    ["android"] = new JsonObject { ["priority"] = telling is { Message: null, Announcement: null } ? "NORMAL" : "HIGH", ["ttl"] = "86400s" },
                },
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return (Handed.Taken, "");
        }
        var why = Reason(await response.Content.ReadAsStringAsync(cancellationToken));
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            await token.DropAsync(bearer, cancellationToken);
            return (Handed.Later, why);
        }
        return (response.StatusCode, why) switch
        {
            (_, "UNREGISTERED" or "SENDER_ID_MISMATCH") => (Handed.Gone, why),
            (HttpStatusCode.TooManyRequests, _) or ( >= HttpStatusCode.InternalServerError, _) => (Handed.Later, why),
            _ => (Handed.Refused, why),
        };
    }

    /// <summary>Firebase's own code for what went wrong, or else the general one.</summary>
    private static string Reason(string answered)
    {
        try
        {
            var error = JsonNode.Parse(answered)?["error"];
            return (error?["details"] as JsonArray)?.Select(each => each?["errorCode"]?.GetValue<string>()).FirstOrDefault(code => code is not null)
                ?? error?["status"]?.GetValue<string>() ?? "";
        }
        catch (Exception problem) when (problem is JsonException or InvalidOperationException or FormatException)
        {
            return "";
        }
    }
}
