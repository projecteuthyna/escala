using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Escala.Surveys;

/// <summary>One thing to pick: the key that is kept, and the words a person reads.</summary>
public sealed record Option(string Id, string Label);

/// <summary>A line to write on under a list, for something the list doesn't have.</summary>
public sealed record WriteIn(string Label, string Placeholder);

/// <summary>An extra thing to pick, standing for what was written in answer to an earlier question.</summary>
public sealed record FromWritten(string Question, string Label);

/// <summary>
/// One question. `Kind` says which of three it is. A written one is answered
/// in words. A choose-any is a list to pick any of, which may have an option
/// that stands alone (`None`) and a line to write on (`WriteIn`). A
/// choose-one offers its own `Options`, or what was picked in an earlier
/// choose-any (`From`), with what was written there and, if `Written` says
/// so, what was written in an earlier question.
/// </summary>
public sealed record Question(
    string Id, string Kind, string Ask, string? Hint = null, string? Note = null,
    Option[]? Options = null, string? None = null, WriteIn? WriteIn = null,
    string? From = null, FromWritten? Written = null);

/// <summary>What is asked on one screen.</summary>
public sealed record Step(Question[] Questions);

/// <summary>A survey as it is asked: its cover, its questions a screen at a time, and its thanks.</summary>
public sealed record SurveyDefinition(string Title, string Length, string[] Cover, string[] Thanks, Step[] Steps)
{
    public IEnumerable<Question> Questions => Steps.SelectMany(step => step.Questions);
}

/// <summary>
/// The rules every survey keeps: what a definition may say, and which answers
/// a definition's own page could have sent.
/// </summary>
public static partial class SurveyRules
{
    public const string Written = "written";
    public const string ChooseAny = "choose-any";
    public const string ChooseOne = "choose-one";

    /// <summary>In an answer: the option that stands alone.</summary>
    public const string None = "none";

    /// <summary>In an answer: what the person wrote in.</summary>
    public const string Other = "other";

    /// <summary>In an answer: what the person wrote in the earlier question.</summary>
    public const string FromWritten = "written";

    public const int LongText = 4000;
    public const int ShortText = 200;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,62}$")]
    public static partial Regex Slug();

    [GeneratedRegex("^[a-z][a-z0-9-]{0,39}$")]
    private static partial Regex Key();

    public static string Write(SurveyDefinition definition) => JsonSerializer.Serialize(definition, Json);

    /// <summary>The definition this JSON gives, or null where it isn't one a survey could be asked from.</summary>
    public static SurveyDefinition? Read(string json)
    {
        SurveyDefinition? given;
        try
        {
            given = JsonSerializer.Deserialize<SurveyDefinition>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
        if (given is null || string.IsNullOrWhiteSpace(given.Title) || given.Title.Length > ShortText
            || given.Steps is not { Length: >= 1 and <= 20 } || given.Steps.Any(step => step?.Questions is not { Length: >= 1 and <= 4 }))
        {
            return null;
        }
        var definition = given with { Length = given.Length ?? "", Cover = given.Cover ?? [], Thanks = given.Thanks ?? [] };
        var earlier = new Dictionary<string, Question>();
        foreach (var question in definition.Questions)
        {
            if (question is null || question.Id is null || !Key().IsMatch(question.Id) || earlier.ContainsKey(question.Id)
                || string.IsNullOrWhiteSpace(question.Ask) || !Holds(question, earlier))
            {
                return null;
            }
            earlier[question.Id] = question;
        }
        return definition;
    }

    private static bool Holds(Question question, Dictionary<string, Question> earlier)
    {
        static bool Listed(Option[]? options) =>
            options is { Length: >= 1 and <= 40 }
            && options.All(o => o?.Id is not null && Key().IsMatch(o.Id) && o.Id is not (None or Other or FromWritten) && !string.IsNullOrWhiteSpace(o.Label))
            && options.Select(o => o.Id).Distinct().Count() == options.Length;

        return question.Kind switch
        {
            Written => question.Options is null && question.From is null,
            ChooseAny => Listed(question.Options) && question.From is null
                && (question.WriteIn is null || !string.IsNullOrWhiteSpace(question.WriteIn.Label)),
            ChooseOne when question.From is null => Listed(question.Options) && question.Written is null,
            ChooseOne => question.Options is null
                && earlier.GetValueOrDefault(question.From)?.Kind == ChooseAny
                && (question.Written is null
                    || (earlier.GetValueOrDefault(question.Written.Question ?? "")?.Kind == Written && !string.IsNullOrWhiteSpace(question.Written.Label))),
            _ => false,
        };
    }

    /// <summary>
    /// The answers as they will be kept, one entry for each question, or null
    /// where they aren't a set the survey's own page could have sent.
    /// </summary>
    public static JsonObject? Check(SurveyDefinition definition, JsonElement given)
    {
        if (given.ValueKind != JsonValueKind.Object)
        {
            return null;
        }
        var questions = definition.Questions.ToDictionary(q => q.Id);
        if (given.EnumerateObject().Any(sent => !questions.ContainsKey(sent.Name)))
        {
            return null;
        }
        var kept = new JsonObject();
        var written = new Dictionary<string, string>();
        var picked = new Dictionary<string, (string[] Picked, string Other)>();
        foreach (var question in definition.Questions)
        {
            var sent = given.TryGetProperty(question.Id, out var value) && value.ValueKind != JsonValueKind.Null ? value : (JsonElement?)null;
            switch (question.Kind)
            {
                case Written:
                    if (Text(sent, LongText) is not { } text)
                    {
                        return null;
                    }
                    written[question.Id] = text;
                    kept[question.Id] = text;
                    break;
                case ChooseAny:
                    if (Picks(question, sent) is not { } picks)
                    {
                        return null;
                    }
                    picked[question.Id] = picks;
                    kept[question.Id] = new JsonObject { ["picked"] = new JsonArray([.. picks.Picked.Select(p => JsonValue.Create(p))]), ["other"] = picks.Other };
                    break;
                default:
                    if (Text(sent, ShortText) is not { } one)
                    {
                        return null;
                    }
                    var offered = one.Length == 0 || (question.From is null
                        ? question.Options!.Any(o => o.Id == one)
                        : one switch
                        {
                            Other => picked[question.From].Other.Length > 0,
                            FromWritten => question.Written is not null && written[question.Written.Question].Length > 0,
                            None => false,
                            _ => picked[question.From].Picked.Contains(one),
                        });
                    if (!offered)
                    {
                        return null;
                    }
                    kept[question.Id] = one;
                    break;
            }
        }
        return kept;
    }

    private static string? Text(JsonElement? sent, int longest)
    {
        if (sent is null)
        {
            return "";
        }
        if (sent.Value.ValueKind != JsonValueKind.String)
        {
            return null;
        }
        var text = sent.Value.GetString()!.Trim();
        return text.Length <= longest ? text : null;
    }

    private static (string[] Picked, string Other)? Picks(Question question, JsonElement? sent)
    {
        if (sent is null)
        {
            return ([], "");
        }
        if (sent.Value.ValueKind != JsonValueKind.Object || sent.Value.EnumerateObject().Any(p => p.Name is not ("picked" or "other")))
        {
            return null;
        }
        string[] picked = [];
        if (sent.Value.TryGetProperty("picked", out var list) && list.ValueKind != JsonValueKind.Null)
        {
            if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() > 64 || list.EnumerateArray().Any(p => p.ValueKind != JsonValueKind.String))
            {
                return null;
            }
            picked = [.. list.EnumerateArray().Select(p => p.GetString()!).Distinct()];
        }
        var other = sent.Value.TryGetProperty("other", out var words) && words.ValueKind != JsonValueKind.Null ? Text(words, ShortText) : "";
        if (other is null || (other.Length > 0 && question.WriteIn is null))
        {
            return null;
        }
        var none = picked.Contains(None);
        if (picked.Any(p => p == None ? question.None is null : !question.Options!.Any(o => o.Id == p))
            || (none && (picked.Length > 1 || other.Length > 0)))
        {
            return null;
        }
        return (picked, other);
    }

    /// <summary>Whether anything at all was answered.</summary>
    public static bool Any(JsonObject answers) => answers.Any(answer => answer.Value switch
    {
        JsonObject list => list["picked"]!.AsArray().Count > 0 || list["other"]!.GetValue<string>().Length > 0,
        var text => text!.GetValue<string>().Length > 0,
    });

    /// <summary>What was picked in answer to one question, to be counted: each option, and "other" where something was written in.</summary>
    public static IEnumerable<string> Counted(Question question, JsonObject answers) => answers[question.Id] switch
    {
        null => [],
        JsonObject list => list["picked"]!.AsArray().Select(p => p!.GetValue<string>())
            .Concat(list["other"]!.GetValue<string>().Length > 0 ? [Other] : []),
        var one when question.Kind == ChooseOne && one.GetValue<string>().Length > 0 => [one.GetValue<string>()],
        _ => [],
    };
}
