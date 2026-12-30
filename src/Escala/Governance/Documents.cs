using Azure;
using Azure.Storage.Blobs;

namespace Escala.Governance;

/// <summary>Where the documents the site shows are kept.</summary>
public sealed class DocumentOptions
{
    /// <summary>The storage container's address. Empty where there is none, and then no document is found.</summary>
    public string Container { get; set; } = "";

    /// <summary>The address of the container the building's mail is kept in. Empty where there is none, and then no story's document is found.</summary>
    public string RecordContainer { get; set; } = "";

    /// <summary>The key the mail's container is registered under, beside the documents' own.</summary>
    public const string Record = "record";
}

/// <summary>The documents the site shows, each by its path in the container.</summary>
public interface IDocuments
{
    /// <summary>A document's text, or null where there is none at that path.</summary>
    Task<string?> ReadAsync(string path, CancellationToken cancellationToken);

    /// <summary>A file as it is, or null where there is none at that path.</summary>
    Task<byte[]?> FileAsync(string path, CancellationToken cancellationToken);
}

/// <summary>The documents in the storage container, read as the service's own identity.</summary>
public sealed class BlobDocuments(BlobContainerClient container) : IDocuments
{
    public async Task<string?> ReadAsync(string path, CancellationToken cancellationToken) => (await ContentAsync(path, cancellationToken))?.ToString();

    public async Task<byte[]?> FileAsync(string path, CancellationToken cancellationToken) => (await ContentAsync(path, cancellationToken))?.ToArray();

    private async Task<BinaryData?> ContentAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return (await container.GetBlobClient(path).DownloadContentAsync(cancellationToken)).Value.Content;
        }
        catch (RequestFailedException e) when (e.Status == StatusCodes.Status404NotFound)
        {
            return null;
        }
    }
}
