using System.Net;
using System.Net.Http.Headers;
using Azure.Core;

namespace Escala.Accounts;

/// <summary>The directory that holds people's accounts.</summary>
public interface IAccountDirectory
{
    /// <summary>Deletes an account for good. Deleting one that is already gone succeeds.</summary>
    Task DeleteAsync(string accountId, CancellationToken cancellationToken);
}

/// <summary>
/// Escala's sign-in tenant, through Microsoft Graph. The app signs in to Graph
/// as itself. Its permission there covers every account, so the caller decides
/// whose account this is: only ever the one that is signed in.
/// </summary>
public sealed class GraphAccountDirectory(HttpClient http, TokenCredential credential, ILogger<GraphAccountDirectory> logger) : IAccountDirectory
{
    private static readonly TokenRequestContext Scope = new(["https://graph.microsoft.com/.default"]);

    public async Task DeleteAsync(string accountId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(accountId, out var id))
        {
            throw new ArgumentException("An account id is a GUID.", nameof(accountId));
        }

        // Deleting a user moves it to the directory's deleted items, where it
        // would stay for thirty days. Removing it from there is what ends it.
        var removed = await Send($"users/{id}", cancellationToken);
        if (removed != HttpStatusCode.NoContent && removed != HttpStatusCode.NotFound)
        {
            throw new HttpRequestException($"The directory answered {(int)removed} to deleting an account.");
        }

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var purged = await Send($"directory/deletedItems/{id}", cancellationToken);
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

    private async Task<HttpStatusCode> Send(string path, CancellationToken cancellationToken)
    {
        var token = await credential.GetTokenAsync(Scope, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"https://graph.microsoft.com/v1.0/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        using var response = await http.SendAsync(request, cancellationToken);
        return response.StatusCode;
    }
}
