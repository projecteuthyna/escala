using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Escala.Admin;
using Escala.Governance;

namespace Escala.Archive;

/// <summary>What the archive holds, and the kinds of meeting its documents are from.</summary>
public static class Archives
{
    public const string Governing = "governing";

    private static readonly Dictionary<string, string> Names = new()
    {
        ["board"] = "Board meeting", ["special"] = "Special Board meeting", ["organizational"] = "Organizational meeting", ["annual"] = "Annual meeting", ["budget"] = "Budget meeting",
    };

    public static bool IsMeeting(string kind) => Names.ContainsKey(kind);
    public static string NameOf(string kind) => Names.GetValueOrDefault(kind, "");
}

/// <summary>
/// Keeps the database's archive the same as the documents container.
/// `archive/index.json` lists the meetings' documents, each with a mark that
/// changes when its text does; the text is in `archive/text/` and the file in
/// `archive/files/`. The governing documents are the ones the site shows. What
/// has changed is cut into passages again, and each new passage is given its meaning.
/// </summary>
public sealed class ArchiveKeeper(ArchiveStore store, IDocuments documents, JobLog jobs, ILogger<ArchiveKeeper> logger, IMeaning? meaning = null) : BackgroundService
{
    private const int AtOnce = 64;

    /// <summary>
    /// The wait between one lot and the next. The model takes so many words a
    /// minute from everyone together, so filling the archive leaves room for
    /// whoever is searching.
    /// </summary>
    private static readonly TimeSpan Between = TimeSpan.FromSeconds(5);

    /// <summary>Changed when documents are to be cut into passages differently, so that all of them are cut again.</summary>
    private const string Cutting = "1";
    private static readonly JsonSerializerOptions Form = new(JsonSerializerDefaults.Web);

    private sealed record Listed(string Id, string Title, DateOnly Date, string Kind, string Mark);
    private sealed record Index(Listed[] Documents);
    private sealed record Page(int? Number, string Text);
    private sealed record Rule(string Slug, string Name);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var often = new PeriodicTimer(Job.KeepArchive.Every);
        try
        {
            do
            {
                try
                {
                    await jobs.RunAsync(Job.KeepArchive, KeepAsync, stoppingToken);
                }
                catch (Exception error) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning(error, "The archive wasn't brought up to date, and will be tried again in ten minutes.");
                }
            }
            while (await often.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    /// <summary>Brings the archive up to date, and gives a meaning to every passage without one.</summary>
    public async Task KeepAsync(CancellationToken cancellationToken)
    {
        var marks = await store.MarksAsync(cancellationToken);
        var there = new HashSet<string>();
        var changed = 0;

        // With no list to go by, what the meetings have is left as it is.
        var listed = await documents.ReadAsync("archive/index.json", cancellationToken) is { } index ? JsonSerializer.Deserialize<Index>(index, Form)?.Documents : null;
        foreach (var (at, one) in (listed ?? []).Index())
        {
            if (!GovernanceEndpoints.IsRuleName(one.Id) || !Archives.IsMeeting(one.Kind))
            {
                logger.LogWarning("The archive's list has an entry that can't be kept, at {Place}.", at);
                continue;
            }
            there.Add(one.Id);
            var mark = Mark($"{at}|{one.Title}|{one.Date:O}|{one.Kind}|{one.Mark}");
            if (marks.GetValueOrDefault(one.Id) == mark || await documents.ReadAsync($"archive/text/{one.Id}.json", cancellationToken) is not { } text)
            {
                continue;
            }
            var pages = JsonSerializer.Deserialize<Page[]>(text, Form) ?? [];
            await store.KeepAsync(new(one.Id, one.Title, one.Date, one.Kind), at, mark, [.. pages.SelectMany(p => Passages.OfPage(p.Number, p.Text)).DistinctBy(p => p.Body)], cancellationToken);
            changed++;
        }

        var whole = true;
        async Task Governing(string id, string title, string path, string href)
        {
            there.Add(id);
            if (await documents.ReadAsync(path, cancellationToken) is not { } html)
            {
                return;
            }
            var mark = Mark($"{title}|{html}");
            if (marks.GetValueOrDefault(id) != mark)
            {
                await store.KeepAsync(new(id, title, null, Archives.Governing, href), 0, mark, [.. Passages.OfOfficial(html)], cancellationToken);
                changed++;
            }
        }
        await Governing("declaration", "The Declaration", "site/declaration.html", "/governance/declaration");
        await Governing("bylaws", "The Bylaws", "site/bylaws.html", "/governance/bylaws");
        if (await documents.ReadAsync("site/policies/index.json", cancellationToken) is { } kept)
        {
            using var rules = JsonDocument.Parse(kept);
            foreach (var rule in rules.RootElement.GetProperty("rules").Deserialize<Rule[]>(Form) ?? [])
            {
                if (GovernanceEndpoints.IsRuleName(rule.Slug))
                {
                    await Governing($"rule-{rule.Slug}", rule.Name, $"site/policies/{rule.Slug}.html", $"/governance/rules/{rule.Slug}");
                }
            }
        }
        else
        {
            whole = false;
        }

        // What is no longer listed goes, but not on the strength of a list that couldn't be read.
        var gone = listed is { Length: > 0 } && whole ? marks.Keys.Where(id => !there.Contains(id)).ToArray() : [];
        if (gone.Length > 0)
        {
            await store.RemoveAsync(gone, cancellationToken);
        }
        if (changed > 0 || gone.Length > 0)
        {
            logger.LogInformation("The archive has {Changed} documents new or changed, and {Gone} fewer.", changed, gone.Length);
        }
        await GiveMeaningAsync(cancellationToken);
    }

    private async Task GiveMeaningAsync(CancellationToken cancellationToken)
    {
        if (meaning is null)
        {
            return;
        }
        var given = 0;
        var refused = 0;
        while (await store.WithoutMeaningAsync(AtOnce, cancellationToken) is { Length: > 0 } passages)
        {
            try
            {
                await store.GiveMeaningAsync([.. passages.Select(p => p.Id)], await meaning.OfAsync([.. passages.Select(p => p.Text)], cancellationToken), cancellationToken);
                refused = 0;
                given += passages.Length;
                if (passages.Length == AtOnce)
                {
                    await Task.Delay(Between, cancellationToken);
                }
            }
            catch (BusyException busy)
            {
                // What it refuses counts against it too, so each refusal in a row is waited out for longer.
                await Task.Delay(busy.Wait + TimeSpan.FromSeconds(Math.Min(60, 10 * ++refused)), cancellationToken);
            }
        }
        if (given > 0)
        {
            logger.LogInformation("{Given} passages in the archive were given their meaning.", given);
        }
    }

    private static string Mark(string of) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{Cutting}|{of}")));
}
