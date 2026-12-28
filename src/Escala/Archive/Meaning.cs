using System.Net;
using System.Net.Http.Headers;
using Azure.Core;

namespace Escala.Archive;

/// <summary>The model that turns text into numbers that are close together where what is said is alike.</summary>
public sealed class MeaningOptions
{
    /// <summary>The model's address. Empty where there is none, and then the archive is searched by its words alone.</summary>
    public string Endpoint { get; set; } = "";
    public string Model { get; set; } = "";
}

/// <summary>Turns text into its meaning, as numbers. Everything compared has to come from the same model.</summary>
public interface IMeaning
{
    /// <summary>How many numbers there are for each text. The database's column has the same.</summary>
    public const int Size = 1024;

    Task<float[][]> OfAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken);
}

/// <summary>The model in Azure, called as the service's own identity.</summary>
public sealed class AzureMeaning(HttpClient http, MeaningOptions options, TokenCredential credential) : IMeaning
{
    private static readonly TokenRequestContext Scope = new(["https://cognitiveservices.azure.com/.default"]);

    private sealed record Given(string Model, IReadOnlyList<string> Input, int Dimensions);
    private sealed record One(int Index, float[] Embedding);
    private sealed record Answer(One[] Data);

    public async Task<float[][]> OfAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{options.Endpoint.TrimEnd('/')}/openai/v1/embeddings")
        {
            Content = JsonContent.Create(new Given(options.Model, texts, IMeaning.Size)),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", (await credential.GetTokenAsync(Scope, cancellationToken)).Token);
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new BusyException(response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(20));
        }
        response.EnsureSuccessStatusCode();
        var answer = await response.Content.ReadFromJsonAsync<Answer>(cancellationToken);
        return [.. answer!.Data.OrderBy(one => one.Index).Select(one => one.Embedding)];
    }
}

/// <summary>The model has been asked for as much as it gives for now.</summary>
public sealed class BusyException(TimeSpan wait) : Exception("The model is busy.")
{
    public TimeSpan Wait { get; } = wait;
}
