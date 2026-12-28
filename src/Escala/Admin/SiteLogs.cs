using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Azure.Core;

namespace Escala.Admin;

public sealed class LogOptions
{
    /// <summary>The Log Analytics workspace the Container Apps environment logs to. Empty where there is none.</summary>
    public string Workspace { get; set; } = "";

    /// <summary>The Container App's name, which is how its lines are told from the environment's other apps'.</summary>
    public string App { get; set; } = "escala";
}

/// <summary>How many pages were opened on a day, by people signed in and by people not.</summary>
public sealed record DayOpened(string Day, long SignedIn, long NotSignedIn);

/// <summary>Requests the site failed at, by the part of the site they were for.</summary>
public sealed record Failed(string What, int Status, long Count, DateTimeOffset LastAt);

/// <summary>How many sign-ins came back from the tenant and finished or didn't, over all the days counted and over the last one.</summary>
public sealed record SignIns(long Finished, long Unfinished, DateTimeOffset? LastUnfinishedAt, long FinishedLately, long UnfinishedLately);

/// <summary>What the logs say of the last days: pages opened on each, what failed, sign-ins, and how long a page takes, in milliseconds.</summary>
public sealed record Traffic(DayOpened[] Days, Failed[] Failures, SignIns SignIns, double? TypicalMs, double? SlowMs);

/// <summary>The logs answered that the service isn't allowed to read them.</summary>
public sealed class LogsRefusedException(string message) : Exception(message);

public interface ISiteLogs
{
    Task<Traffic> TrafficAsync(CancellationToken cancellationToken);
}

/// <summary>
/// The server logs, as counts and nothing finer. A line of the log has the
/// address a request came from and the page it was for, so what is asked for
/// here is only ever totals: no address, no account, and no page by its own name.
///
/// A page opened is a request for `/api/me`, which the site's frame makes once
/// for each page a browser opens. Scanners ask for pages and don't run them, so
/// they aren't counted. Its status says whether someone was signed in.
/// </summary>
public sealed class WorkspaceLogs(HttpClient http, LogOptions options, TokenCredential credential) : ISiteLogs
{
    /// <summary>How many days are counted, today among them. It is as long as the logs are kept.</summary>
    public const int Days = 30;

    private static readonly TokenRequestContext Scope = new(["https://api.loganalytics.io/.default"]);

    private string Lines => $"ContainerAppHTTPLogs | where TimeGenerated > ago({Days + 1}d) and ContainerAppName == '{options.App}'";

    public async Task<Traffic> TrafficAsync(CancellationToken cancellationToken)
    {
        var opened = AskAsync(
            $"""
            {Lines} and Method == 'GET' and Path == '/api/me' and StatusCode in (200, 401)
            | extend Day = startofday(datetime_utc_to_local(TimeGenerated, 'US/Pacific'))
            | where Day > startofday(datetime_utc_to_local(now(), 'US/Pacific')) - {Days}d
            | summarize countif(StatusCode == 200), countif(StatusCode == 401) by Day = format_datetime(Day, 'yyyy-MM-dd')
            | order by Day asc
            """, cancellationToken);
        // A path is cut to the part of the site it is in, so nobody's id and no code comes along.
        var failed = AskAsync(
            $"""
            {Lines} and StatusCode >= 500
            | extend Parts = split(tostring(split(Path, '?')[0]), '/')
            | extend What = iff(Parts[1] == 'api', strcat('/api/', Parts[2]), strcat('/', Parts[1]))
            | summarize Count = count(), LastAt = max(TimeGenerated) by What, StatusCode
            | top 20 by LastAt desc
            """, cancellationToken);
        var speed = AskAsync(
            $"""
            {Lines} and Method == 'GET' and StatusCode == 200 and tostring(split(Path, '/')[1]) in ('', 'governance', 'messages', 'surveys', 'rooms', 'neighbors', 'profile', 'account')
            | summarize percentile(RequestDuration, 50), percentile(RequestDuration, 95)
            """, cancellationToken);
        // Every sign-in comes back to /signin-oidc. One that didn't finish goes on to a page that says so, and before there was one it failed there.
        var signedIn = AskAsync(
            $"""
            {Lines} and TimeGenerated > ago({Days}d)
            | extend Page = tostring(split(Path, '?')[0])
            | where Page in ('/signin-oidc', '/sign-in-unfinished')
            | extend Back = Page == '/signin-oidc', Not = (Page == '/signin-oidc' and StatusCode >= 500) or (Page == '/sign-in-unfinished' and StatusCode == 200), Lately = TimeGenerated > ago(1d)
            | summarize countif(Back), countif(Not), maxif(TimeGenerated, Not), countif(Back and Lately), countif(Not and Lately)
            """, cancellationToken);
        await Task.WhenAll(opened, failed, speed, signedIn);
        var took = (await speed).FirstOrDefault();
        return new(
            [.. (await opened).Select(row => new DayOpened(row[0].GetString()!, row[1].GetInt64(), row[2].GetInt64()))],
            [.. (await failed).Select(row => new Failed(row[0].GetString()!, row[1].GetInt32(), row[2].GetInt64(), DateTimeOffset.Parse(row[3].GetString()!, CultureInfo.InvariantCulture)))],
            SignInsOf((await signedIn).FirstOrDefault()), Number(took, 0), Number(took, 1));
    }

    private static SignIns SignInsOf(JsonElement[]? row)
    {
        if (row is null)
        {
            return new(0, 0, null, 0, 0);
        }
        // The page can be loaded again, or by someone who never signed in, so no more didn't finish than came back.
        static (long Finished, long Unfinished) Of(long back, long not) => (back - Math.Min(back, not), Math.Min(back, not));
        var all = Of(row[0].GetInt64(), row[1].GetInt64());
        var lately = Of(row[3].GetInt64(), row[4].GetInt64());
        var last = row[2].ValueKind == JsonValueKind.String ? DateTimeOffset.Parse(row[2].GetString()!, CultureInfo.InvariantCulture) : (DateTimeOffset?)null;
        return new(all.Finished, all.Unfinished, all.Unfinished > 0 ? last : null, lately.Finished, lately.Unfinished);
    }

    private static double? Number(JsonElement[]? row, int at) =>
        row is not null && row[at].ValueKind == JsonValueKind.Number ? row[at].GetDouble() : null;

    private async Task<JsonElement[][]> AskAsync(string query, CancellationToken cancellationToken)
    {
        var token = await credential.GetTokenAsync(Scope, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://api.loganalytics.azure.com/v1/workspaces/{options.Workspace}/query")
        {
            Content = JsonContent.Create(new { query }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
        {
            throw new LogsRefusedException($"The logs answered {(int)response.StatusCode}.");
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"The logs answered {(int)response.StatusCode}.");
        }
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        return [.. answer.GetProperty("tables")[0].GetProperty("rows").EnumerateArray().Select(row => row.EnumerateArray().ToArray())];
    }
}
