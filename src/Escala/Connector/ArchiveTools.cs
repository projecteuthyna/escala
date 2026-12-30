using System.ComponentModel;
using System.Globalization;
using Escala.Archive;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Escala.Connector;

/// <summary>One of the archive's documents, as it is listed.</summary>
public sealed record RecordListed(string Id, string Title, string Date, string Kind, bool Blocked);

/// <summary>The tools that say which of the archive's documents may be opened.</summary>
[McpServerToolType]
public sealed class ArchiveTools(ArchiveStore archive)
{
    private const string Ids = "The documents' ids, from archive_records.";

    [McpServerTool(Name = "archive_records", Title = "The meetings' documents", ReadOnly = true, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("The documents of the meetings in the archive, the newest first, and whether each is blocked. Give a year, or blocked, to see fewer.")]
    public async Task<RecordListed[]> RecordsAsync(
        [Description("Only the meetings of this year, such as 2031.")] int? year = null,
        [Description("True for only those that are blocked.")] bool blocked = false,
        CancellationToken cancellationToken = default) =>
        [.. (await archive.MeetingsAsync(cancellationToken))
            .Where(d => (year is null || d.Date?.Year == year) && (!blocked || d.Blocked))
            .Select(d => new RecordListed(d.Id, d.Title, d.Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "", d.Kind, d.Blocked))];

    [McpServerTool(Name = "block_records", Title = "Block documents in the archive", Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description(
        "Blocks documents found to have sensitive data in them. Each stays in the list, with a line that says why it can't be " +
        "opened and where else to ask for it; nobody can open it, and a search finds nothing in it. It is live at once. " +
        "If any id isn't a document's, nothing is changed.")]
    public Task<string> BlockAsync([Description(Ids)] string[] ids, CancellationToken cancellationToken = default) => Set(ids, true, cancellationToken);

    [McpServerTool(Name = "unblock_records", Title = "Open documents in the archive again", Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Lets members open documents that were blocked, and search them, at once. Only once the person you're working with has said yes to it.")]
    public Task<string> UnblockAsync([Description(Ids)] string[] ids, CancellationToken cancellationToken = default) => Set(ids, false, cancellationToken);

    private async Task<string> Set(string[] ids, bool blocked, CancellationToken cancellationToken)
    {
        ids = [.. (ids ?? []).Select(id => (id ?? "").Trim()).Where(id => id.Length > 0).Distinct()];
        if (ids.Length == 0)
        {
            throw new McpException("Say which documents, by their ids.");
        }
        if (await archive.SetBlockedAsync(ids, blocked, cancellationToken) is { Length: > 0 } unknown)
        {
            throw new McpException($"Nothing was changed. There is no document called {string.Join(", ", unknown)}.");
        }
        return blocked ? $"{ids.Length} blocked." : $"{ids.Length} open again.";
    }
}
