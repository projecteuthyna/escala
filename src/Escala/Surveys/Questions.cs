namespace Escala.Surveys;

/// <summary>
/// The survey's fixed choices, by the keys the pages send. The words a person
/// reads for each are the pages' own (src/web/src/questions.ts).
/// </summary>
public static class Questions
{
    /// <summary>What an app might do, in the order the survey asks.</summary>
    public static readonly string[] Uses =
    [
        "neighbors", "interest", "newcomers", "exchange", "recs", "away",
        "events", "nearby", "answers", "board", "ideas", "owners",
    ];

    /// <summary>"None of these": chosen alone.</summary>
    public const string None = "none";

    /// <summary>"Something else", which the person wrote in.</summary>
    public const string Other = "other";

    /// <summary>"What I wrote in the first question."</summary>
    public const string Written = "written";

    public const int LongText = 4000;
    public const int ShortText = 200;

    /// <summary>
    /// The answers as they will be kept, or null where they aren't a set the
    /// survey's own page could have sent.
    /// </summary>
    public static Answers? Check(Answers? given)
    {
        if (given is null)
        {
            return null;
        }
        var answers = new Answers(
            (given.Wants ?? "").Trim(), [.. (given.Uses ?? []).Distinct()], (given.UsesOther ?? "").Trim(),
            given.MattersMost ?? "", (given.InTheWay ?? "").Trim(), (given.AnythingElse ?? "").Trim());
        if (answers.Wants.Length > LongText || answers.InTheWay.Length > LongText || answers.AnythingElse.Length > LongText
            || answers.UsesOther.Length > ShortText)
        {
            return null;
        }
        var none = answers.Uses.Contains(None);
        if (answers.Uses.Any(u => u != None && !Uses.Contains(u)) || (none && (answers.Uses.Length > 1 || answers.UsesOther.Length > 0)))
        {
            return null;
        }
        var mayMatter = answers.MattersMost switch
        {
            "" => true,
            Other => answers.UsesOther.Length > 0,
            Written => answers.Wants.Length > 0,
            var key => !none && answers.Uses.Contains(key),
        };
        return mayMatter ? answers : null;
    }

    /// <summary>Whether anything at all was answered.</summary>
    public static bool Any(Answers answers) =>
        answers.Wants.Length + answers.Uses.Length + answers.UsesOther.Length + answers.InTheWay.Length + answers.AnythingElse.Length > 0;
}
