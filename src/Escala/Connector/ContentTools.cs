using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using Escala.Governance;
using Escala.Home;
using Escala.Surveys;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Escala.Connector;

/// <summary>A date as it is kept, with everything a member is shown of it.</summary>
public sealed record MeetingKept(
    string Date, string Kind, string? Time, string? Line, string? Place, string? Earlier, string? Email, string? Raised,
    string? Form, string? Package, Item[]? Agenda, Item[]? Decided, Part[]? Parts, Zoom? Zoom);

public sealed record MeetingsResult(Item[] Usual, MeetingKept[] Meetings);

/// <summary>Something good to know as it is kept. `Showing` marks the one the home page shows today.</summary>
public sealed record KnownKept(long Id, string Title, string Body, string? From, string? Until, bool Showing);

public sealed record OptionCount(string Id, string Label, long Answers);

/// <summary>A question the home page asks or has asked. `OnHomePage` marks the one it asks now.</summary>
public sealed record QuestionKept(string Slug, string Ask, string State, bool OnHomePage, OptionCount[] Options, long Answers);

/// <summary>
/// The tools that keep what changes often on the site: the dates in
/// Governance, what is good to know, the home page's question, and what the
/// pages of the apps that aren't open yet say.
/// </summary>
[McpServerToolType]
public sealed partial class ContentTools(MeetingStore meetings, ZoomStore zoom, GoodToKnowStore known, SurveyStore surveys, ComingSoonStore soon)
{
    private const string Day = "The day, as 2031-05-06.";

    [McpServerTool(Name = "meetings", Title = "The dates in Governance", ReadOnly = true, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Every date in Governance, the earliest first, with all that is kept of each: Board meetings, the annual " +
        "meeting and the day nominations close. usual is the agenda a Board meeting shows until it has its own.")]
    public async Task<MeetingsResult> MeetingsAsync(CancellationToken cancellationToken = default)
    {
        var list = await meetings.ReadAsync(cancellationToken);
        return new(list.Usual, [.. list.Meetings.Select(AsKept)]);
    }

    [McpServerTool(Name = "set_meeting", Title = "Keep a date", Destructive = true, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Makes a date in Governance, or changes the one on that day. It is live at once. Only what you give " +
        "changes: leave a field out to keep it as it is, and give an empty string or an empty list to clear it. " +
        "Anyone may see the kind, the day, the time and line; the rest is shown to members only. Returns the " +
        "date as it is now kept. How to join on Zoom is set_meeting_zoom's.")]
    public async Task<MeetingKept> SetMeetingAsync(
        [Description(Day)] string date,
        [Description("board for a Board meeting, annual for the owners' annual meeting, nominations for the day nominations for the Board close. A new date is a Board meeting unless this says otherwise.")]
        string? kind = null,
        [Description("When it starts, or when nominations close, in Seattle: 17:00.")] string? time = null,
        [Description("A line about it that anyone may read, such as 'Two seats are open.'")] string? line = null,
        [Description("Where it is, such as 'Wine Cave'. For nominations, where the form goes.")] string? place = null,
        [Description("Something else on that day worth knowing, such as a committee meeting before it.")] string? earlier = null,
        [Description("For nominations, the address the form is sent to.")] string? email = null,
        [Description("What owners raised at the meeting, in a sentence or two, once it has been held.")] string? raised = null,
        [Description("For nominations, the form: a PDF's path under site/ in the documents container, such as forms/nomination-form.pdf.")] string? form = null,
        [Description("What the directors were sent to read: a PDF's path under site/ in the documents container, such as packages/2031-05-06.pdf.")] string? package = null,
        [Description("The agenda, in order. speak marks a part where owners may speak.")] Item[]? agenda = null,
        [Description("What was decided, each with its outcome ('Approved, 4 to 1'). Giving this is what says the minutes are in.")] Item[]? decided = null,
        [Description("Anything else this meeting has that others don't, such as what a report says: a title with text, a list of items, or both.")] Part[]? parts = null,
        CancellationToken cancellationToken = default)
    {
        var day = DayOf(date);
        var before = (await meetings.ReadAsync(cancellationToken)).Meetings.FirstOrDefault(m => m.Date == day);
        TimeOnly? starts = before?.Time;
        if (time is not null)
        {
            starts = time.Trim().Length == 0 ? null
                : TimeOnly.TryParseExact(time.Trim(), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at
                : throw new McpException("time is the hour and minute in Seattle, as 17:00.");
        }
        var meeting = new Meeting(
            day, starts, Merge(place, before?.Place), Merge(earlier, before?.Earlier), Merge(parts?.Select(Tidy).ToArray(), before?.Parts),
            Merge(Tidy(agenda), before?.Agenda), Merge(Tidy(decided), before?.Decided), Merge(raised, before?.Raised), before?.Zoom,
            Merge(kind, before?.Kind) ?? Kinds.Board, Merge(line, before?.Line), Merge(email, before?.Email), Merge(form, before?.Form), Merge(package, before?.Package));
        if (MeetingRules.Problem(meeting) is { } problem)
        {
            throw new McpException(problem);
        }
        await meetings.KeepAsync(meeting, cancellationToken);
        return AsKept(meeting);
    }

    [McpServerTool(Name = "remove_meeting", Title = "Take a date away", Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Takes a date out of Governance, with how to join it on Zoom. It is gone from the site at once and can't be brought back except by keeping it again.")]
    public async Task<string> RemoveMeetingAsync([Description(Day)] string date, CancellationToken cancellationToken = default) =>
        await meetings.RemoveAsync(DayOf(date), cancellationToken) ? $"{date} is gone." : throw new McpException($"There is no date on {date}.");

    [McpServerTool(Name = "set_meeting_zoom", Title = "Keep how to join on Zoom", Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description(
        "Keeps how to join a meeting on Zoom, which members are shown and nobody else. An empty link takes it away. " +
        "An admin can also change this on the meeting's page, and whichever was kept last stands.")]
    public async Task<string> SetMeetingZoomAsync(
        [Description(Day)] string date,
        [Description("The link, which has to be one of Zoom's own (https, at zoom.us). Empty to take the details away.")] string link,
        [Description("The meeting ID.")] string? number = null,
        [Description("The passcode.")] string? passcode = null,
        [Description("The number to join by phone.")] string? phone = null,
        [Description("True to keep the same details for every later meeting of the same kind too.")] bool later = false,
        CancellationToken cancellationToken = default)
    {
        var day = DayOf(date);
        var all = (await meetings.ReadAsync(cancellationToken)).Meetings;
        if (all.FirstOrDefault(m => m.Date == day) is not { Kind: not Kinds.Nominations } meeting)
        {
            throw new McpException($"There is no meeting on {date}.");
        }
        var given = new Zoom(Line(link), Line(number), Line(passcode), Line(phone));
        if (given.Link.Length > 0 && !Zoom.IsZoomLink(given.Link))
        {
            throw new McpException("link has to be one of Zoom's own: https, at zoom.us or a name under it.");
        }
        if (new[] { given.Number, given.Passcode, given.Phone }.Any(d => d.Length > Zoom.LongestDetail))
        {
            throw new McpException($"number, passcode and phone are each at most {Zoom.LongestDetail} characters.");
        }
        DateOnly[] days = later ? [.. all.Where(m => m.Kind == meeting.Kind && m.Date >= day).Select(m => m.Date)] : [day];
        await zoom.KeepAsync(days, given.Link.Length > 0 ? given : new(""), cancellationToken);
        return given.Link.Length > 0 ? $"Kept for {days.Length} meeting(s)." : $"Taken away from {days.Length} meeting(s).";
    }

    [McpServerTool(Name = "set_usual_agenda", Title = "Keep the usual agenda", Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Keeps the agenda a Board meeting shows until it has one of its own, in place of the one there was.")]
    public async Task<string> SetUsualAgendaAsync(
        [Description("The agenda, in order. speak marks a part where owners may speak.")] Item[] items, CancellationToken cancellationToken = default)
    {
        var tidy = Tidy(items) ?? [];
        if (MeetingRules.Problem("items", tidy) is { } problem)
        {
            throw new McpException(problem);
        }
        await meetings.KeepUsualAsync(tidy, cancellationToken);
        return $"The usual agenda has {tidy.Length} item(s).";
    }

    [McpServerTool(Name = "good_to_know", Title = "Good to know", ReadOnly = true, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Everything kept as good to know, the newest first. The home page shows one: the newest whose days take today in, marked showing.")]
    public async Task<KnownKept[]> GoodToKnowAsync(CancellationToken cancellationToken = default)
    {
        var showing = (await known.CurrentAsync(cancellationToken))?.Id;
        return [.. (await known.ListAsync(cancellationToken)).Select(k => AsKept(k, k.Id == showing))];
    }

    [McpServerTool(Name = "set_good_to_know", Title = "Keep something good to know", Destructive = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Keeps something good to know for the home page, which anyone may read: a line, and a sentence or two under it. " +
        "With no id it is a new one, and being the newest it is the one shown while its days take today in. With an id " +
        "it changes that one, all of it: what you leave out of from and until is cleared.")]
    public async Task<KnownKept> SetGoodToKnowAsync(
        [Description("The line, a whole sentence: 'You can go to a Board meeting on Zoom.'")] string title,
        [Description("A sentence or two under it.")] string body,
        [Description("The first day it is shown, as 2031-05-06. Left out, from now.")] string? from = null,
        [Description("The last day it is shown, as 2031-05-06. Left out, until a newer one is kept.")] string? until = null,
        [Description("The id of one to change, from good_to_know.")] long? id = null,
        CancellationToken cancellationToken = default)
    {
        var (line, under) = (Line(title), Line(body));
        if (line.Length is 0 or > GoodToKnowStore.Title || under.Length is 0 or > GoodToKnowStore.Body)
        {
            throw new McpException($"title is 1 to {GoodToKnowStore.Title} characters and body 1 to {GoodToKnowStore.Body}.");
        }
        DateOnly? first = string.IsNullOrWhiteSpace(from) ? null : DayOf(from), last = string.IsNullOrWhiteSpace(until) ? null : DayOf(until);
        if (first > last)
        {
            throw new McpException("until is on or after from.");
        }
        var kept = await known.KeepAsync(id, line, under, first, last, cancellationToken) ?? throw new McpException($"Nothing is kept with the id {id}.");
        return AsKept(kept, (await known.CurrentAsync(cancellationToken))?.Id == kept.Id);
    }

    [McpServerTool(Name = "remove_good_to_know", Title = "Take something good to know away", Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Takes one away by its id. The home page then shows the newest of what is left, or leaves the part out.")]
    public async Task<string> RemoveGoodToKnowAsync([Description("Its id, from good_to_know.")] long id, CancellationToken cancellationToken = default) =>
        await known.RemoveAsync(id, cancellationToken) ? "It is gone." : throw new McpException($"Nothing is kept with the id {id}.");

    [McpServerTool(Name = "home_questions", Title = "The home page's questions", ReadOnly = true, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "The questions the home page asks or has asked, with how many gave each answer. onHomePage marks the one it " +
        "asks now. The site shows people the counts only once enough answers are in.")]
    public async Task<QuestionKept[]> HomeQuestionsAsync(CancellationToken cancellationToken = default)
    {
        var now = (await surveys.FindHomeQuestionAsync(cancellationToken))?.Slug;
        var asked = new List<QuestionKept>();
        foreach (var survey in (await surveys.ListSurveysAsync(cancellationToken)).Where(s => s.Home))
        {
            var question = survey.Definition.Questions.First();
            var counts = await surveys.CountAnswersAsync(survey.Slug, question.Id, cancellationToken);
            asked.Add(new(survey.Slug, question.Ask, survey.State, survey.Slug == now,
                [.. (question.Options ?? []).Select(o => new OptionCount(o.Id, o.Label, counts.GetValueOrDefault(o.Id)))], counts.Values.Sum()));
        }
        return [.. asked];
    }

    [McpServerTool(Name = "ask_home_question", Title = "Ask a question on the home page", Destructive = true, OpenWorld = false)]
    [Description(
        "Opens a new question on the home page, answered by anyone with one press, and closes the one that was " +
        "there. It is live at once. The question and its options can't be changed afterward, since answers will have " +
        "been given to them.")]
    public async Task<string> AskHomeQuestionAsync(
        [Description("A short name for it that no question has had, in lower-case letters, digits and hyphens: 'neighbors-by-name'.")] string slug,
        [Description("The question, as the page's headline: 'How many neighbors do you know by name?'")] string ask,
        [Description("The answers to pick from, two to six, each a few words.")] string[] options,
        CancellationToken cancellationToken = default)
    {
        if (!SurveyRules.Slug().IsMatch(slug))
        {
            throw new McpException("slug is lower-case letters, digits and hyphens, starting with a letter or digit, at most 63 characters.");
        }
        var labels = (options ?? []).Select(Line).Where(o => o.Length > 0).ToArray();
        if (Line(ask).Length is 0 or > SurveyRules.ShortText || labels.Length is < 2 or > 6 || labels.Any(l => l.Length > 60))
        {
            throw new McpException($"ask is 1 to {SurveyRules.ShortText} characters, with two to six options of at most 60 characters each.");
        }
        var picks = labels.Select(l => new Option(KeyOf(l), l)).ToArray();
        var definition = new SurveyDefinition(Line(ask), "", [], [], [new Step([new Question("answer", SurveyRules.ChooseOne, Line(ask), Options: picks)])]);
        if (SurveyRules.Read(SurveyRules.Write(definition)) is not { } checkedDefinition)
        {
            throw new McpException("The options have to differ from each other in their letters and digits.");
        }
        return await surveys.AskOnHomeAsync(slug, checkedDefinition, cancellationToken)
            ? $"The home page now asks: {Line(ask)}"
            : throw new McpException($"There is already a question or survey called {slug}. Give this one a name of its own.");
    }

    [McpServerTool(Name = "close_home_question", Title = "Close a home page question", Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Closes a question on the home page. With none open, the home page leads with the suggestion box.")]
    public async Task<string> CloseHomeQuestionAsync([Description("Its slug, from home_questions.")] string slug, CancellationToken cancellationToken = default)
    {
        if (await surveys.FindSurveyAsync(slug, cancellationToken) is not { Home: true })
        {
            throw new McpException($"The home page has no question called {slug}.");
        }
        await surveys.SetStateAsync(slug, SurveyStore.Closed, cancellationToken);
        return $"{slug} is closed.";
    }

    [McpServerTool(Name = "coming_soon", Title = "The apps that aren't open yet", ReadOnly = true, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("What the page of each app that isn't open yet says: a headline, the paragraphs under it, and what its box asks. An app that is left out has none kept, and its page says only that it is coming.")]
    public async Task<Coming[]> ComingSoonAsync(CancellationToken cancellationToken = default)
    {
        var kept = new List<Coming>();
        foreach (var app in ComingSoonStore.Apps)
        {
            if (await soon.ReadAsync(app, cancellationToken) is { } coming)
            {
                kept.Add(coming);
            }
        }
        return [.. kept];
    }

    [McpServerTool(Name = "set_coming_soon", Title = "Keep what an app's page says until it opens", Destructive = true, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Keeps what the page of an app that isn't open yet says, all of it, in place of what it said. It is live at once, and anyone may read it.")]
    public async Task<Coming> SetComingSoonAsync(
        [Description("The app: news or living-here.")] string app,
        [Description("The headline, a whole sentence.")] string title,
        [Description("What is under it, one to four paragraphs of a few sentences each.")] string[] paragraphs,
        [Description("What the box beside it asks, as a question.")] string ask,
        CancellationToken cancellationToken = default)
    {
        if (!ComingSoonStore.Apps.Contains(app))
        {
            throw new McpException($"app is one of: {string.Join(", ", ComingSoonStore.Apps)}.");
        }
        var coming = new Coming(app, Line(title), [.. (paragraphs ?? []).Select(Line).Where(p => p.Length > 0)], Line(ask));
        if (coming.Title.Length is 0 or > ComingSoonStore.Line || coming.Ask.Length is 0 or > ComingSoonStore.Line
            || coming.Paragraphs.Length is 0 or > ComingSoonStore.Paragraphs || coming.Paragraphs.Any(p => p.Length > ComingSoonStore.Paragraph))
        {
            throw new McpException(
                $"title and ask are 1 to {ComingSoonStore.Line} characters, with 1 to {ComingSoonStore.Paragraphs} paragraphs of at most {ComingSoonStore.Paragraph} each.");
        }
        await soon.KeepAsync(coming, cancellationToken);
        return coming;
    }

    private static MeetingKept AsKept(Meeting m) => new(
        m.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), m.Kind, m.Time?.ToString("HH:mm", CultureInfo.InvariantCulture),
        m.Line, m.Place, m.Earlier, m.Email, m.Raised, m.Form, m.Package, m.Agenda, m.Decided, m.Parts, m.Zoom);

    private static KnownKept AsKept(Known k, bool showing) => new(
        k.Id, k.Title, k.Body, k.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), k.Until?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), showing);

    private static DateOnly DayOf(string date) =>
        DateOnly.TryParseExact(date?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day : throw new McpException("A day is written as 2031-05-06.");

    /// <summary>What was given, or what was kept where nothing was; nothing where what was given is empty.</summary>
    private static string? Merge(string? given, string? kept) => given is null ? kept : given.Trim().Length == 0 ? null : given.Trim();

    private static T[]? Merge<T>(T[]? given, T[]? kept) => given is null ? kept : given.Length == 0 ? null : given;

    private static string? Words(string? given) => string.IsNullOrWhiteSpace(given) ? null : given.Trim();

    private static Item[]? Tidy(Item[]? items) =>
        items is null ? null : [.. items.Select(i => new Item((i.Title ?? "").Trim(), Words(i.Note), i.Speak == true ? true : null, Words(i.Outcome)))];

    private static Part Tidy(Part part) => new((part.Title ?? "").Trim(), Words(part.Text), part.Items is { Length: > 0 } ? Tidy(part.Items) : null);

    /// <summary>What was written, on one line and without the space around it.</summary>
    private static string Line(string? written) => string.Concat((written ?? "").Where(c => !char.IsControl(c))).Trim();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotInAKey();

    /// <summary>The key an answer is kept under, from its words: 'One or two' is one-or-two.</summary>
    private static string KeyOf(string label)
    {
        var key = NotInAKey().Replace(label.ToLowerInvariant(), "-").Trim('-');
        key = key.Length == 0 || !char.IsAsciiLetter(key[0]) ? $"o-{key}".TrimEnd('-') : key;
        return key.Length > 40 ? key[..40].TrimEnd('-') : key;
    }
}
