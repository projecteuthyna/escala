using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Azure.Core;

namespace Escala.Admin;

public sealed class MailOptions
{
    /// <summary>The addresses the site gives out, each a shared mailbox the service has been allowed to count.</summary>
    public string[] Mailboxes { get; set; } = [];
}

/// <summary>A mailbox behind one of the site's addresses: whether it could be read ("ok", "refused" or "down"), and how many messages in its inbox are unread.</summary>
public sealed record MailboxStanding(string Address, string State, int? Unread);

/// <summary>The mail service answered that the site isn't allowed to read a mailbox.</summary>
public sealed class MailRefusedException(string message) : Exception(message);

public interface IMailboxes
{
    /// <summary>The addresses there are, in the order they are shown.</summary>
    IReadOnlyList<string> Addresses { get; }

    /// <summary>How many messages in an address's inbox are unread.</summary>
    Task<int> UnreadAsync(string address, CancellationToken cancellationToken);
}

/// <summary>
/// The shared mailboxes, through Microsoft Graph, in the tenant that holds the
/// mail and not the one people sign in through. All that is asked for is the
/// inbox's own count: no message, no sender and no subject.
/// </summary>
public sealed class GraphMailboxes(HttpClient http, MailOptions options, TokenCredential credential) : IMailboxes
{
    private static readonly TokenRequestContext Scope = new(["https://graph.microsoft.com/.default"]);

    public IReadOnlyList<string> Addresses => options.Mailboxes;

    public async Task<int> UnreadAsync(string address, CancellationToken cancellationToken)
    {
        var token = await credential.GetTokenAsync(Scope, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://graph.microsoft.com/v1.0/users/{Uri.EscapeDataString(address)}/mailFolders/inbox?$select=unreadItemCount");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
        {
            throw new MailRefusedException($"The mail service answered {(int)response.StatusCode}.");
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"The mail service answered {(int)response.StatusCode}.");
        }
        return (await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("unreadItemCount").GetInt32();
    }
}
