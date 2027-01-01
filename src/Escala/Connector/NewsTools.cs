using System.ComponentModel;
using System.Globalization;
using Escala.Governance;
using Escala.News;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Escala.Connector;

/// <summary>A story as it is listed. `Page` is where it is on the site.</summary>
public sealed record StoryListed(string Slug, string Day, string Headline, bool Live, string? Origin, string Page);

/// <summary>A story as it is kept, whole.</summary>
public sealed record StoryKept(
    string Slug, string Day, string Source, string Glyph, string Headline, string? Line, Piece[] Pieces, Attached[] Documents, string? Origin, bool Live, string Page);

/// <summary>The tools that keep the stories in News. A story of any kind is made of the same pieces, so these are all there are.</summary>
[McpServerToolType]
public sealed class NewsTools(StoryStore stories, IServiceProvider services)
{
    private const string Slug = "Its slug, from stories.";

    [McpServerTool(Name = "stories", Title = "The stories in News", ReadOnly = true, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Every story in News, the newest first, drafts among them. origin is the message each was made from, which says whether a notice is already here.")]
    public async Task<StoryListed[]> StoriesAsync(CancellationToken cancellationToken = default) =>
        [.. (await stories.ListAsync(true, cancellationToken)).Select(s => new StoryListed(s.Slug, DayOf(s.Day), s.Headline, s.Live, s.Origin, PageOf(s.Slug)))];

    [McpServerTool(Name = "story", Title = "One story", ReadOnly = true, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("One story, with all that is kept of it.")]
    public async Task<StoryKept> StoryAsync([Description(Slug)] string slug, CancellationToken cancellationToken = default) => AsKept(await Find(slug, cancellationToken));

    [McpServerTool(Name = "save_story", Title = "Save a story", Destructive = true, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Makes a story, or changes the one with that slug. A new one is a draft: only an admin sees it on the site, at the " +
        "page this returns, until publish_story. A change to a story that is live is live at once. Only what you give changes: " +
        "leave a field out to keep it as it is, and give an empty string or an empty list to clear it. pieces and documents " +
        "are each replaced whole. What the story was before is kept.")]
    public async Task<StoryKept> SaveStoryAsync(
        [Description("A short name for it, which is its address: lower-case letters, digits and hyphens, such as 'newsletter-2031-05'. It can't be changed later.")] string slug,
        [Description("The day it came out in Seattle, as 2031-05-06. For something management sent, the day they sent it. A new story needs it.")] string? day = null,
        [Description("The headline: what happened, reported in a few plain words. A new story needs it. 'Management will close the roof garden for repairs.'")] string? headline = null,
        [Description("A sentence or two under the headline that report what the notice says, which the list of stories shows too. A story with several titled pieces, such as a newsletter, needs none: the list shows its titles.")] string? line = null,
        [Description("The glyph beside it in the list: bell, calendar, car, clock, concierge, key, landmark, mail, newspaper, package, person, people, stairs, trash, warning, wine or wrench. A new story has mail unless this says otherwise.")] string? glyph = null,
        [Description(
            "What the story says, in order. Each has a kind. " +
            "text: words, with a title or not, and contacts where the words say whom to write to. " +
            "letter: a notice shown on the Escala letterhead, whole: words from the greeting to the last paragraph, signed, the lines of the closing and signature, and headings, those of its words that are a heading in the notice, exactly as they are in words. " +
            "dates: a title and dates, for meetings, room reservations and events. " +
            "schedule: a title and days, for who is on each day. " +
            "contacts: a title and contacts. " +
            "words is a list of paragraphs in plain text, with no Markdown or HTML.")] Piece[]? pieces = null,
        [Description("PDFs that go with it, each with a name people see and its file: the path in the record container, as it is listed there. The site serves its own copy of it, so the file has to be published from the list of News documents before the story names it.")] Attached[]? documents = null,
        [Description("Where it came from: the path of the message's folder in the record container.")] string? origin = null,
        CancellationToken cancellationToken = default)
    {
        slug = (slug ?? "").Trim();
        var before = await stories.FindAsync(slug, cancellationToken);
        var on = string.IsNullOrWhiteSpace(day) ? before?.Day
            : DateOnly.TryParseExact(day.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var given) ? given
            : throw new McpException("day is written as 2031-05-06.");
        var story = new Story(
            slug, on ?? throw new McpException("A new story needs the day it came out."), before?.Source ?? StoryRules.Management,
            Merge(glyph, before?.Glyph) ?? "mail", Merge(headline, before?.Headline) ?? "", Merge(line, before?.Line),
            pieces?.Select(Tidy).ToArray() ?? before?.Pieces ?? [],
            documents?.Select(d => new Attached((d.Name ?? "").Trim(), (d.File ?? "").Trim())).ToArray() ?? before?.Documents ?? [],
            Merge(origin, before?.Origin), before?.Live ?? false);
        if (StoryRules.Problem(story) is { } problem)
        {
            throw new McpException(problem);
        }
        // A link that leads nowhere is caught here, and not by whoever opens it.
        foreach (var document in documents is null ? [] : story.Documents)
        {
            if (services.GetService<IDocuments>() is not { } kept || await kept.FileAsync(StoryRules.Served(document.File), cancellationToken) is null)
            {
                throw new McpException($"The site has no copy of {document.File}. It is copied from the record to the documents container, under {StoryRules.Served("")}, once it has a row in the list of News documents; publish that first.");
            }
        }
        await stories.KeepAsync(story, cancellationToken);
        return AsKept(story);
    }

    [McpServerTool(Name = "publish_story", Title = "Publish a story", Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Puts a draft in News, where every member sees it at once. Only once the person you're working with has seen the draft and said yes to it.")]
    public Task<string> PublishStoryAsync([Description(Slug)] string slug, CancellationToken cancellationToken = default) => SetLive(slug, true, cancellationToken);

    [McpServerTool(Name = "unpublish_story", Title = "Take a story down", Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Takes a story out of News and makes it a draft again, which only an admin sees.")]
    public Task<string> UnpublishStoryAsync([Description(Slug)] string slug, CancellationToken cancellationToken = default) => SetLive(slug, false, cancellationToken);

    private async Task<string> SetLive(string slug, bool live, CancellationToken cancellationToken)
    {
        var story = await Find(slug, cancellationToken);
        if (story.Live != live)
        {
            await stories.KeepAsync(story with { Live = live }, cancellationToken);
        }
        return live ? $"It is live at {PageOf(story.Slug)}" : $"It is a draft again, at {PageOf(story.Slug)}";
    }

    private async Task<Story> Find(string slug, CancellationToken cancellationToken) =>
        await stories.FindAsync((slug ?? "").Trim(), cancellationToken) ?? throw new McpException($"There is no story called {slug}.");

    private static StoryKept AsKept(Story s) => new(s.Slug, DayOf(s.Day), s.Source, s.Glyph, s.Headline, s.Line, s.Pieces, s.Documents, s.Origin, s.Live, PageOf(s.Slug));

    private static string DayOf(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string PageOf(string slug) => $"{ServerIdentity.Website}news/{slug}";

    /// <summary>What was given, or what was kept where nothing was; nothing where what was given is empty.</summary>
    private static string? Merge(string? given, string? kept) => given is null ? kept : Words(given);

    private static string? Words(string? given) => string.IsNullOrWhiteSpace(given) ? null : given.Trim();

    /// <summary>An empty list is the same as none.</summary>
    private static T[]? Some<T>(IEnumerable<T>? given) => given?.ToArray() is { Length: > 0 } some ? some : null;

    private static Piece Tidy(Piece p) => new(
        (p.Kind ?? "").Trim(), Words(p.Title), Some(p.Words?.Select(w => (w ?? "").Trim())), Some(p.Signed?.Select(w => (w ?? "").Trim())),
        Some(p.Contacts?.Select(c => new Contact((c.Name ?? "").Trim(), Words(c.Role), Words(c.Email), Words(c.Phone)))),
        Some(p.Dates?.Select(d => new Dated(d.On, (d.Title ?? "").Trim(), d.Until, Words(d.Time), Words(d.Place), Words(d.Note), Words(d.Page)))),
        Some(p.Days?.Select(d => new OnDuty(d.On, [.. (d.Names ?? []).Select(n => (n ?? "").Trim())]))),
        Some(p.Headings?.Select(h => (h ?? "").Trim())));
}
