using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Escala.Archive;

/// <summary>A few sentences of a document: the page they are on, or the part of a governing document and its name.</summary>
public sealed record Passage(int? Page, string? Anchor, string? Heading, string Body);

/// <summary>Cuts documents into passages, each short enough to be about one thing.</summary>
public static partial class Passages
{
    /// <summary>How long a passage grows before the next one starts, in words.</summary>
    private const int Words = 110;
    private const int Fewest = 6;

    /// <summary>A page's text, as it was read from the document.</summary>
    public static IEnumerable<Passage> OfPage(int? page, string text) =>
        Packed(Blocks(text)).Where(IsProse).Select(body => new Passage(page, null, null, body));

    /// <summary>The lines of a page put back together: one block for each paragraph, heading or item in a list.</summary>
    private static List<string> Blocks(string text)
    {
        var blocks = new List<string>();
        var ended = true;
        foreach (var raw in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var line = Spaces().Replace(raw, " ").Trim();
            if (line.Length == 0)
            {
                ended = true;
                continue;
            }
            if (ended || blocks.Count == 0 || StartsAnew().IsMatch(line))
            {
                blocks.Add(line);
            }
            else
            {
                blocks[^1] += " " + line;
            }
            // A line that stops well short of the margin with its sentence finished closes a paragraph; so does a heading in capitals.
            ended = (line.Length < 80 && line[^1] is '.' or ':' or '?' or '!') || (line.Any(char.IsLetter) && !line.Any(char.IsLower));
        }
        return blocks;
    }

    /// <summary>Blocks gathered up to the length of a passage. One that is longer by itself is cut between sentences.</summary>
    private static IEnumerable<string> Packed(IEnumerable<string> blocks)
    {
        var gathered = new StringBuilder();
        var words = 0;
        foreach (var piece in blocks.SelectMany(Cut))
        {
            var more = Count(piece);
            if (words > 0 && words + more > Words)
            {
                yield return gathered.ToString();
                gathered.Clear();
                words = 0;
            }
            gathered.Append(words == 0 ? "" : "\n").Append(piece);
            words += more;
        }
        if (words > 0)
        {
            yield return gathered.ToString();
        }
    }

    private static IEnumerable<string> Cut(string block)
    {
        if (Count(block) <= Words)
        {
            yield return block;
            yield break;
        }
        var part = new StringBuilder();
        var words = 0;
        foreach (var sentence in BetweenSentences().Split(block).SelectMany(s => s.Split(' ').Chunk(Words).Select(w => string.Join(' ', w))))
        {
            var more = Count(sentence);
            if (words > 0 && words + more > Words)
            {
                yield return part.ToString();
                part.Clear();
                words = 0;
            }
            part.Append(words == 0 ? "" : " ").Append(sentence);
            words += more;
        }
        if (words > 0)
        {
            yield return part.ToString();
        }
    }

    private static int Count(string text) => text.Count(c => c is ' ' or '\n') + 1;

    /// <summary>Whether there is something to read: not a table of figures, the labels on a drawing or a stray line.</summary>
    public static bool IsProse(string body)
    {
        var solid = body.Count(c => !char.IsWhiteSpace(c));
        var said = body.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries);
        return said.Length >= Fewest && body.Count(char.IsLetter) >= solid * 0.75 && said.Count(word => word.Count(char.IsLetter) >= 3) >= said.Length * 0.4;
    }

    /// <summary>
    /// The parts of one of the Association's documents, kept as HTML in the
    /// form the site shows. A passage never crosses from one part to the next,
    /// so each can be opened where it is.
    /// </summary>
    public static IEnumerable<Passage> OfOfficial(string html)
    {
        var open = new Stack<(string Name, Part? Part)>();
        var parts = new List<Part>();
        Part? current = null;
        StringBuilder? heading = null;
        var last = 0;
        void Say(string kept)
        {
            var text = WebUtility.HtmlDecode(kept);
            (heading ?? current?.Text)?.Append(text);
        }
        foreach (Match tag in Tag().Matches(html))
        {
            Say(html[last..tag.Index]);
            last = tag.Index + tag.Length;
            var closing = tag.Groups[1].Length > 0;
            var name = tag.Groups[2].Value.ToLowerInvariant();
            if (name == "section" && !closing)
            {
                var id = Id().Match(tag.Groups[3].Value).Groups[1].Value;
                var number = Number().Match(tag.Groups[3].Value).Groups[1].Value;
                var item = tag.Groups[3].Value.Contains("data-kind=\"item\"", StringComparison.Ordinal);
                // Lettered and numbered items read with the part they are in.
                if (id.Length > 0 && !item)
                {
                    parts.Add(current = new(id, tag.Groups[3].Value.Contains("data-kind=\"provision\"", StringComparison.Ordinal) ? number : "", current));
                }
                open.Push((name, current));
            }
            else if (name == "section" && open.Count > 0)
            {
                open.Pop();
                current = open.Count > 0 ? open.Peek().Part : null;
            }
            else if (name is "h2" or "h3" or "h4" or "h5")
            {
                if (closing && heading is not null && current is not null)
                {
                    var said = Spaces().Replace(heading.ToString(), " ").Trim();
                    if (current.Heading is null)
                    {
                        current.Heading = said;
                    }
                    else
                    {
                        current.Text.Append('\n').Append(said).Append('\n');
                    }
                }
                heading = closing ? null : new();
            }
            else if (name is "p" or "li" or "tr" or "table" or "ul" or "ol")
            {
                current?.Text.Append('\n');
            }
            else if (name is "td" or "th")
            {
                current?.Text.Append(' ');
            }
        }
        foreach (var part in parts)
        {
            var blocks = part.Text.ToString().Split('\n').Select(line => Spaces().Replace(line, " ").Trim()).Where(line => line.Length > 0);
            foreach (var body in Packed(blocks).Where(IsProse))
            {
                yield return new(null, part.Id, part.Name(), body);
            }
        }
    }

    private sealed class Part(string id, string number, Part? within)
    {
        public string Id { get; } = id;
        public string? Heading { get; set; }
        public StringBuilder Text { get; } = new();

        /// <summary>'Section 16.11: Liability', from the nearest heading there is.</summary>
        public string? Name()
        {
            var named = this;
            while (named.Heading is null && named.Within is not null)
            {
                named = named.Within;
            }
            var words = LeadingNumber().Replace(named.Heading ?? "", "").Trim();
            return Join(number.Length > 0 ? $"Section {number}" : "", words);
        }

        private Part? Within { get; } = within;

        private static string? Join(string first, string second) =>
            (first.Length, second.Length) switch { (0, 0) => null, (0, _) => second, (_, 0) => first, _ => $"{first}: {second}" };
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^([•◦▪●○\-–*]\s?|o\s|\(?[0-9]{1,2}[.)]\s|\(?[a-zA-Z][.)]\s|[IVX]{1,5}\.\s)")]
    private static partial Regex StartsAnew();

    [GeneratedRegex(@"(?<=[.?!;])\s+(?=[A-Z(“""0-9])")]
    private static partial Regex BetweenSentences();

    [GeneratedRegex(@"<(/?)([a-zA-Z][a-zA-Z0-9]*)([^>]*)>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\bid=""([^""]+)""")]
    private static partial Regex Id();

    [GeneratedRegex(@"\bdata-num=""([^""]+)""")]
    private static partial Regex Number();

    [GeneratedRegex(@"^((Article|Exhibit)\s+)?[0-9A-Z]{0,3}[0-9.]*\.?\s+(?=\S)")]
    private static partial Regex LeadingNumber();
}
