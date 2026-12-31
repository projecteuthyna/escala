using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Azure.Core;

namespace Escala.Accounts;

/// <summary>
/// An account as the directory has it. SignsInWith is "email", "google", "apple",
/// "euthyna" for a Project Euthyna work account, "microsoft" for another one,
/// or "other". Agreed is whether they checked the box at sign-up, and null for
/// an account from before there was one.
/// </summary>
public sealed record DirectoryAccount(Guid Id, string Name, string Email, string SignsInWith, DateTimeOffset? CreatedAt, DateTimeOffset? LastSignInAt, bool Enabled, bool? Agreed, bool Admin);

/// <summary>The directory answered that the app isn't allowed what it asked for: a permission it hasn't been given.</summary>
public sealed class DirectoryRefusedException(string message) : Exception(message);

/// <summary>The directory that holds people's accounts.</summary>
public interface IAccountDirectory
{
    /// <summary>Every account there is.</summary>
    Task<DirectoryAccount[]> ListAsync(CancellationToken cancellationToken);

    /// <summary>One account, or null where there is none by that id.</summary>
    Task<DirectoryAccount?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Deletes an account for good. Deleting one that is already gone succeeds.</summary>
    Task DeleteAsync(string accountId, CancellationToken cancellationToken);
}

/// <summary>
/// Escala's sign-in tenant, through Microsoft Graph. The app signs in to Graph
/// as itself. What it may do there covers every account, so the caller decides
/// whose account it is: any of them is read for the admin pages, and only the
/// one that is signed in is ever deleted.
/// </summary>
public sealed class GraphAccountDirectory(HttpClient http, TokenCredential credential, SignInOptions options, ILogger<GraphAccountDirectory> logger) : IAccountDirectory
{
    private const string Graph = "https://graph.microsoft.com/v1.0/";

    /// <summary>What the checkbox at sign-up is kept as: an attribute of the tenant's own, which carries the id of the app that holds such attributes.</summary>
    private const string AgreedToTerms = "extension_fd7cbf174bcb4393a537b1e7eab8f9a3_AgreedToTerms";

    /// <summary>The issuer of a Project Euthyna work account names that tenant.</summary>
    private const string EuthynaTenant = "396b8025-479d-428b-9ff5-19ab1b5d7648";

    /// <summary>The role `Admin` on the app's registration.</summary>
    private const string AdminRole = "5a60e835-4084-448a-ba1c-d5af0c5ba07b";

    private const string Fields = $"$select=id,displayName,mail,otherMails,createdDateTime,accountEnabled,identities,signInActivity,{AgreedToTerms}";

    private static readonly TokenRequestContext Scope = new(["https://graph.microsoft.com/.default"]);

    public async Task<DirectoryAccount[]> ListAsync(CancellationToken cancellationToken)
    {
        var admins = AdminsAsync(cancellationToken);
        var accounts = await AllAsync($"{Graph}users?{Fields}&$top=100", cancellationToken);
        var held = await admins;
        return [.. accounts.Select(account => Read(account, held))];
    }

    public async Task<DirectoryAccount?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var admins = AdminsAsync(cancellationToken);
        var account = await GetAsync($"{Graph}users/{id}?{Fields}", cancellationToken);
        var held = await admins;
        return account is { } found ? Read(found, held) : null;
    }

    public async Task DeleteAsync(string accountId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(accountId, out var id))
        {
            throw new ArgumentException("An account id is a GUID.", nameof(accountId));
        }

        // Deleting a user moves it to the directory's deleted items, where it
        // would stay for thirty days. Removing it from there is what ends it.
        var removed = await RemoveAsync($"users/{id}", cancellationToken);
        if (removed != HttpStatusCode.NoContent && removed != HttpStatusCode.NotFound)
        {
            throw new HttpRequestException($"The directory answered {(int)removed} to deleting an account.");
        }

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var purged = await RemoveAsync($"directory/deletedItems/{id}", cancellationToken);
            if (purged == HttpStatusCode.NoContent)
            {
                return;
            }
            // A just-deleted user can take a moment to show among the deleted items.
            if (purged != HttpStatusCode.NotFound)
            {
                throw new HttpRequestException($"The directory answered {(int)purged} to removing a deleted account.");
            }
            await Task.Delay(TimeSpan.FromSeconds(attempt), cancellationToken);
        }
        logger.LogWarning("A deleted account was not found among the directory's deleted items, so it was not removed from them.");
    }

    /// <summary>The accounts that hold the Admin role.</summary>
    private async Task<HashSet<Guid>> AdminsAsync(CancellationToken cancellationToken) =>
        [.. (await AllAsync($"{Graph}servicePrincipals(appId='{options.ClientId}')/appRoleAssignedTo?$select=principalId,appRoleId", cancellationToken))
            .Where(given => Text(given, "appRoleId") == AdminRole).Select(given => given.GetProperty("principalId").GetGuid())];

    /// <summary>Reads one of the directory's lists to its end: it answers a page at a time.</summary>
    private async Task<List<JsonElement>> AllAsync(string first, CancellationToken cancellationToken)
    {
        var all = new List<JsonElement>();
        for (var next = first; next is not null;)
        {
            var page = await GetAsync(next, cancellationToken) ?? throw new HttpRequestException("The directory has no such list.");
            all.AddRange(page.GetProperty("value").EnumerateArray());
            next = Text(page, "@odata.nextLink");
        }
        return all;
    }

    private static DirectoryAccount Read(JsonElement user, HashSet<Guid> admins)
    {
        var id = user.GetProperty("id").GetGuid();
        var identities = user.TryGetProperty("identities", out var given) && given.ValueKind == JsonValueKind.Array ? given.EnumerateArray().ToArray() : [];
        var issuers = identities.Where(i => Text(i, "signInType") != "userPrincipalName").Select(i => Text(i, "issuer") ?? "").ToArray();
        var with = issuers.Contains("mail") ? "email"
            : issuers.Contains("google.com") ? "google"
            : issuers.Any(i => i.StartsWith("https://appleid.apple.com", StringComparison.OrdinalIgnoreCase)) ? "apple"
            : issuers.Any(i => i.Contains(EuthynaTenant, StringComparison.OrdinalIgnoreCase)) ? "euthyna"
            : issuers.Contains("ExternalAzureAD") ? "microsoft"
            : "other";
        var email = Text(user, "mail")
            ?? identities.Where(i => Text(i, "issuer") == "mail").Select(i => Text(i, "issuerAssignedId")).FirstOrDefault()
            ?? (user.TryGetProperty("otherMails", out var others) && others.ValueKind == JsonValueKind.Array ? others.EnumerateArray().Select(o => o.GetString()).FirstOrDefault() : null);
        DateTimeOffset? last = user.TryGetProperty("signInActivity", out var activity) && activity.ValueKind == JsonValueKind.Object
            ? When(activity, "lastSuccessfulSignInDateTime") ?? When(activity, "lastSignInDateTime")
            : null;
        return new(id, Text(user, "displayName") ?? "", email ?? "", with, When(user, "createdDateTime"), last,
            !user.TryGetProperty("accountEnabled", out var enabled) || enabled.ValueKind != JsonValueKind.False,
            user.TryGetProperty(AgreedToTerms, out var agreed) && agreed.ValueKind is JsonValueKind.True or JsonValueKind.False ? agreed.GetBoolean() : null,
            admins.Contains(id));
    }

    private static string? Text(JsonElement from, string name) =>
        from.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text : null;

    private static DateTimeOffset? When(JsonElement from, string name) => DateTimeOffset.TryParse(Text(from, name), out var at) ? at : null;

    /// <summary>What the directory has at an address, or null where there is nothing.</summary>
    private async Task<JsonElement?> GetAsync(string address, CancellationToken cancellationToken)
    {
        // A list's next page is an address the directory gives. The app's token goes nowhere else.
        if (!address.StartsWith(Graph, StringComparison.Ordinal))
        {
            throw new HttpRequestException("The directory gave an address that isn't its own.");
        }
        using var response = await SendAsync(HttpMethod.Get, address, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
        {
            throw new DirectoryRefusedException($"The directory answered {(int)response.StatusCode} to reading accounts.");
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"The directory answered {(int)response.StatusCode} to reading accounts.");
        }
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
    }

    private async Task<HttpStatusCode> RemoveAsync(string path, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(HttpMethod.Delete, Graph + path, cancellationToken);
        return response.StatusCode;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string address, CancellationToken cancellationToken)
    {
        var token = await credential.GetTokenAsync(Scope, cancellationToken);
        using var request = new HttpRequestMessage(method, address);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return await http.SendAsync(request, cancellationToken);
    }
}
