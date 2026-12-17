using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Bit.Cli.Extension;

/// <summary>
/// The boards and pages a Workbench lists, read from its source as a branch has it, without building or running it: the
/// entries of <c>WorkbenchBoardCatalog.Build</c> and <c>WorkbenchPageCatalog.Build</c>, named the way its <c>/api/boards</c>
/// and <c>/api/pages</c> name them, from <c>WorkbenchStrings.resx</c> (bitfabric#826).
/// </summary>
public static partial class WorkbenchCatalogSource
{
    /// <summary>The kinds of board in the order the Workbench groups them, as its <c>WorkbenchBoardKind</c> declares them.</summary>
    private static readonly string[] kinds = ["HowItWorks", "Comparison", "Plan", "Report", "Guide"];

    private static readonly string[] boardParameters = ["Id", "TitleKey", "SummaryKey", "IconName", "ComponentType", "Updated", "Tone", "Kind"];

    private static readonly string[] pageParameters = ["Key", "TitleKey", "DescriptionKey", "IconName", "ComponentType", "CategoryKey", "Showcases", "CaptionKey"];

    /// <summary>One entry of a catalog's list: the arguments of its <c>new(...)</c> and the code of its initializer, if any.</summary>
    public sealed record Entry(IReadOnlyList<string> Arguments, string? Initializer);

    /// <summary>The entries of the list the catalog's <c>Build</c> returns, in their order; none when the source has no such list.</summary>
    public static IReadOnlyList<Entry> Entries(string source)
    {
        var code = WithoutComments(source);
        var build = BuildRegex().Match(code);

        if (build.Success is false)
            return [];

        var start = code.IndexOf('[', build.Index + build.Length);
        return start < 0 ? [] : List(code, start);
    }

    /// <summary>
    /// The constants the entries name, such as <c>DocsStartBoard.Id</c>, which only the rest of the source has the values of.
    /// The Workbench's own types, such as <c>BitIconName.Rocket</c>, aren't among them.
    /// </summary>
    public static IReadOnlyCollection<string> References(IEnumerable<Entry> entries)
        => [.. entries.SelectMany(e => e.Arguments.Select(Unnamed))
                      .Concat(entries.SelectMany(e => VersionEntries(e).SelectMany(v => v.Arguments.Select(Unnamed))))
                      .Select(a => a.Trim())
                      .Where(a => ConstantRegex().IsMatch(a) && a.StartsWith("BitIconName.", StringComparison.Ordinal) is false && a.StartsWith("WorkbenchBoardKind.", StringComparison.Ordinal) is false)
                      .Distinct(StringComparer.Ordinal)];

    /// <summary>
    /// The boards in the order <c>/api/boards</c> lists them: by kind, each kind's newest first and the guides in the order the
    /// catalog lists them. <paramref name="text"/> names a key the way the Workbench's localizer does: its text, else the key
    /// itself; <paramref name="constant"/> is a constant's value, or null when it isn't found.
    /// </summary>
    public static IReadOnlyList<WorkbenchBoard> Boards(IEnumerable<Entry> entries, Func<string, string> text, Func<string, string?> constant)
    {
        var boards = new List<(WorkbenchBoard Board, DateTimeOffset Newest)>();

        foreach (var entry in entries)
        {
            var arguments = Arguments(entry, boardParameters);

            if (Value(arguments.GetValueOrDefault("Id"), constant) is not { Length: > 0 } id)
                continue;

            var title = Value(arguments.GetValueOrDefault("TitleKey"), constant) is { } titleKey ? text(titleKey) : id;
            var summary = Value(arguments.GetValueOrDefault("SummaryKey"), constant) is { } summaryKey ? text(summaryKey) : null;
            var kind = LastName(arguments.GetValueOrDefault("Kind")) ?? kinds[0];
            var version = VersionEntries(entry)
                .Select(v => Version(v, text, constant))
                .OfType<WorkbenchBoardVersion>()
                .MaxBy(v => v.Number);
            var updated = Date(arguments.GetValueOrDefault("Updated"));
            var newest = version?.At ?? (updated is { } day ? new DateTimeOffset(day, TimeOnly.MinValue, TimeSpan.Zero) : DateTimeOffset.MinValue);

            boards.Add((new WorkbenchBoard(id, title, summary, kind.ToLowerInvariant(), LastName(arguments.GetValueOrDefault("IconName")), version, text($"BoardKind{kind}")), newest));
        }

        int Order(string? kind) => Array.FindIndex(kinds, k => string.Equals(k, kind, StringComparison.OrdinalIgnoreCase)) is var index and >= 0 ? index : kinds.Length;

        return [.. boards
            .Select((b, place) => (b.Board, b.Newest, Place: place))
            .GroupBy(b => Order(b.Board.Kind))
            .OrderBy(g => g.Key)
            .SelectMany(g => g.Key == Order("Guide") ? g.OrderBy(b => b.Place) : g.OrderByDescending(b => b.Newest).ThenBy(b => b.Place))
            .Select(b => b.Board)];
    }

    /// <summary>The pages in the order the catalog lists them, as <c>/api/pages</c> does, without a review status: that isn't in git.</summary>
    public static IReadOnlyList<WorkbenchPage> Pages(IEnumerable<Entry> entries, Func<string, string> text, Func<string, string?> constant)
    {
        var pages = new List<WorkbenchPage>();

        foreach (var entry in entries)
        {
            var arguments = Arguments(entry, pageParameters);

            if (Value(arguments.GetValueOrDefault("Key"), constant) is not { Length: > 0 } key)
                continue;

            var title = Value(arguments.GetValueOrDefault("TitleKey"), constant) is { } titleKey ? text(titleKey) : key;
            var group = Value(arguments.GetValueOrDefault("CategoryKey"), constant) is { } categoryKey ? text(categoryKey) : null;

            pages.Add(new WorkbenchPage(key, title, group, null));
        }

        return pages;
    }

    /// <summary>The texts of a .resx file by their keys; none when it can't be read.</summary>
    public static IReadOnlyDictionary<string, string> Strings(string? resx)
    {
        if (string.IsNullOrWhiteSpace(resx))
            return new Dictionary<string, string>();

        try
        {
            return XDocument.Parse(resx).Root?.Elements("data")
                       .Select(d => (Name: (string?)d.Attribute("name"), Value: (string?)d.Element("value")))
                       .Where(d => d.Name is not null && d.Value is not null)
                       .DistinctBy(d => d.Name, StringComparer.Ordinal)
                       .ToDictionary(d => d.Name!, d => d.Value!, StringComparer.Ordinal)
                   ?? new Dictionary<string, string>();
        }
        catch (XmlException)
        {
            return new Dictionary<string, string>();
        }
    }

    /// <summary>
    /// The string constants a line of <c>git grep</c> declares, by the name its class goes by, the file's name, as
    /// "DocsStartBoard.Id" for <c>public const string Id = "docs-start";</c> in DocsStartBoard.razor.cs.
    /// </summary>
    public static IEnumerable<(string Name, string Value)> Constants(string file, string line)
    {
        var type = Path.GetFileName(file).Split('.')[0];

        foreach (Match match in ConstantDeclarationRegex().Matches(line))
        {
            yield return ($"{type}.{match.Groups["name"].Value}", Unescape(match.Groups["value"].Value));
        }
    }

    private static IEnumerable<Entry> VersionEntries(Entry entry)
    {
        if (entry.Initializer is not { } initializer)
            return [];

        var versions = VersionsRegex().Match(initializer);
        return versions.Success ? List(initializer, versions.Index + versions.Length - 1) : [];
    }

    private static WorkbenchBoardVersion? Version(Entry entry, Func<string, string> text, Func<string, string?> constant)
    {
        if (entry.Arguments.Count < 2 || int.TryParse(entry.Arguments[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) is false)
            return null;

        DateTimeOffset? at = Value(entry.Arguments[1], constant) is { } moment
                             && (DateTimeOffset.TryParseExact(moment, "yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact)
                                 || DateTimeOffset.TryParse(moment, CultureInfo.InvariantCulture, DateTimeStyles.None, out exact))
            ? exact : null;
        var note = entry.Arguments.Count > 2 && Value(entry.Arguments[2], constant) is { } noteKey ? text(noteKey) : null;

        return new WorkbenchBoardVersion(number, at, note);
    }

    /// <summary>The arguments by the names of the parameters they go to, whether given in order or by name.</summary>
    private static Dictionary<string, string> Arguments(Entry entry, string[] parameters)
    {
        var named = new Dictionary<string, string>(StringComparer.Ordinal);

        for (var i = 0; i < entry.Arguments.Count; i++)
        {
            var argument = entry.Arguments[i].Trim();

            if (NamedArgumentRegex().Match(argument) is { Success: true } name && parameters.Contains(name.Groups["name"].Value, StringComparer.OrdinalIgnoreCase))
            {
                named[parameters.First(p => string.Equals(p, name.Groups["name"].Value, StringComparison.OrdinalIgnoreCase))] = name.Groups["value"].Value;
            }
            else if (i < parameters.Length)
            {
                named[parameters[i]] = argument;
            }
        }

        return named;
    }

    private static string Unnamed(string argument) => NamedArgumentRegex().Match(argument.Trim()) is { Success: true } name ? name.Groups["value"].Value : argument;

    /// <summary>
    /// The text an argument passes: a string, the key a <c>nameof</c> names, a constant's value or the strings joined by
    /// <c>+</c>; null for anything else.
    /// </summary>
    private static string? Value(string? argument, Func<string, string?> constant)
    {
        if (argument is null)
            return null;

        var parts = Split(argument, 0, argument.Length, '+');
        var value = new StringBuilder();

        foreach (var part in parts.Select(p => p.Trim()))
        {
            if (NameofRegex().Match(part) is { Success: true } nameOf)
            {
                value.Append(nameOf.Groups["name"].Value);
            }
            else if (Literal(part) is { } literal)
            {
                value.Append(literal);
            }
            else if (ConstantRegex().IsMatch(part) && constant(part) is { } resolved)
            {
                value.Append(resolved);
            }
            else
            {
                return null;
            }
        }

        return value.ToString();
    }

    /// <summary>The last name of a member access, as "Guide" of <c>WorkbenchBoardKind.Guide</c>.</summary>
    private static string? LastName(string? argument)
        => argument?.Trim() is { Length: > 0 } name && ConstantRegex().IsMatch(name) ? name[(name.LastIndexOf('.') + 1)..] : null;

    private static DateOnly? Date(string? argument)
    {
        if (argument is null || DateRegex().Match(argument) is not { Success: true } date)
            return null;

        try
        {
            return new DateOnly(int.Parse(date.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(date.Groups[2].Value, CultureInfo.InvariantCulture), int.Parse(date.Groups[3].Value, CultureInfo.InvariantCulture));
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>The entries of the collection that opens at <paramref name="open"/>, a <c>[</c>, each a <c>new(...)</c> with an optional initializer.</summary>
    private static List<Entry> List(string code, int open)
    {
        var entries = new List<Entry>();
        var close = Closing(code, open);
        var i = open + 1;

        while (i < close)
        {
            var end = Next(code, i, close);
            var item = code[i..end].Trim();
            var created = NewRegex().Match(item);
            var arguments = created.Index + created.Length - 1;
            var argumentsEnd = created.Success ? Closing(item, arguments) : item.Length;

            // An entry cut off before its closing bracket, as in a commit made while it was being written, is skipped.
            if (argumentsEnd < item.Length)
            {
                var rest = item[(argumentsEnd + 1)..].Trim();
                var initializer = rest.StartsWith('{') && rest.EndsWith('}') ? rest[1..^1] : null;

                entries.Add(new Entry(Split(item, arguments + 1, argumentsEnd, ','), initializer));
            }

            i = end + 1;
        }

        return entries;
    }

    /// <summary>Where the item that starts at <paramref name="start"/> ends: the next comma outside brackets and strings, or <paramref name="end"/>.</summary>
    private static int Next(string code, int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (LiteralEnd(code, i) is { } literalEnd)
            {
                i = literalEnd - 1;
            }
            else if (code[i] is '(' or '[' or '{')
            {
                i = Closing(code, i);
            }
            else if (code[i] is ',')
            {
                return i;
            }
        }

        return end;
    }

    /// <summary>The parts between <paramref name="start"/> and <paramref name="end"/> split at <paramref name="separator"/> outside brackets and strings.</summary>
    private static List<string> Split(string code, int start, int end, char separator)
    {
        var parts = new List<string>();
        var from = start;

        for (var i = start; i < end; i++)
        {
            if (LiteralEnd(code, i) is { } literalEnd)
            {
                i = literalEnd - 1;
            }
            else if (code[i] is '(' or '[' or '{')
            {
                i = Math.Min(Closing(code, i), end);
            }
            else if (code[i] == separator)
            {
                parts.Add(code[from..i]);
                from = i + 1;
            }
        }

        if (code[from..end].Trim().Length > 0 || parts.Count > 0)
        {
            parts.Add(code[from..end]);
        }

        return parts;
    }

    /// <summary>Where the bracket that opens at <paramref name="open"/> closes, past strings; the end of the code when it doesn't.</summary>
    private static int Closing(string code, int open)
    {
        var depth = 0;

        for (var i = open; i < code.Length; i++)
        {
            if (LiteralEnd(code, i) is { } literalEnd)
            {
                i = literalEnd - 1;
            }
            else if (code[i] is '(' or '[' or '{')
            {
                depth++;
            }
            else if (code[i] is ')' or ']' or '}' && --depth == 0)
            {
                return i;
            }
        }

        return code.Length;
    }

    /// <summary>The source with its comments and preprocessor lines blanked out, its strings kept.</summary>
    private static string WithoutComments(string source)
    {
        var code = new StringBuilder(source.Length);
        var lineStart = true;

        for (var i = 0; i < source.Length; i++)
        {
            if (LiteralEnd(source, i) is { } literalEnd)
            {
                code.Append(source, i, literalEnd - i);
                i = literalEnd - 1;
                lineStart = false;
                continue;
            }

            var lineComment = source[i] is '/' && i + 1 < source.Length && source[i + 1] is '/';
            var directive = source[i] is '#' && lineStart;

            if (lineComment || directive)
            {
                while (i < source.Length && source[i] is not '\n')
                {
                    code.Append(' ');
                    i++;
                }

                if (i < source.Length)
                {
                    code.Append('\n');
                }

                lineStart = true;
                continue;
            }

            if (source[i] is '/' && i + 1 < source.Length && source[i + 1] is '*')
            {
                var close = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
                var end = close < 0 ? source.Length : close + 2;
                code.Append(new string(' ', end - i));
                i = end - 1;
                continue;
            }

            code.Append(source[i]);
            lineStart = source[i] is '\n' || (lineStart && char.IsWhiteSpace(source[i]));
        }

        return code.ToString();
    }

    /// <summary>Where the string or character literal that starts at <paramref name="i"/> ends, just past it; null when none starts there.</summary>
    private static int? LiteralEnd(string code, int i)
    {
        var start = i;

        while (i < code.Length && code[i] is '$' or '@')
        {
            i++;
        }

        if (i >= code.Length || (code[i] is not '"' && (code[i] is not '\'' || i > start)))
            return null;

        var verbatim = code.AsSpan(start, i - start).Contains('@');

        if (code[i] is '\'')
        {
            for (var j = i + 1; j < code.Length; j++)
            {
                if (code[j] is '\\')
                    j++;
                else if (code[j] is '\'' or '\n')
                    return j + 1;
            }

            return code.Length;
        }

        var quotes = 0;

        while (i + quotes < code.Length && code[i + quotes] is '"')
        {
            quotes++;
        }

        if (quotes >= 3)
        {
            var close = code.IndexOf(new string('"', quotes), i + quotes, StringComparison.Ordinal);
            return close < 0 ? code.Length : close + quotes;
        }

        if (quotes == 2)
            return i + 2;

        for (var j = i + 1; j < code.Length; j++)
        {
            if (verbatim)
            {
                if (code[j] is '"')
                {
                    if (j + 1 < code.Length && code[j + 1] is '"')
                        j++;
                    else
                        return j + 1;
                }
            }
            else if (code[j] is '\\')
            {
                j++;
            }
            else if (code[j] is '"' or '\n')
            {
                return j + 1;
            }
        }

        return code.Length;
    }

    /// <summary>The text of a string literal that is the whole of <paramref name="part"/>; null when it isn't one.</summary>
    private static string? Literal(string part)
    {
        if (part.Length < 2 || LiteralEnd(part, 0) != part.Length || part.EndsWith('"') is false)
            return null;

        var prefix = part.TakeWhile(c => c is '$' or '@').Count();
        var verbatim = part[..prefix].Contains('@');
        var body = part[prefix..];

        if (body.StartsWith("\"\"\"", StringComparison.Ordinal))
        {
            var quotes = body.TakeWhile(c => c is '"').Count();
            return body[quotes..^quotes].Trim();
        }

        body = body[1..^1];
        return verbatim ? body.Replace("\"\"", "\"", StringComparison.Ordinal) : Unescape(body);
    }

    private static string Unescape(string text)
    {
        if (text.Contains('\\') is false)
            return text;

        try
        {
            return Regex.Unescape(text);
        }
        catch (ArgumentException)
        {
            return text;
        }
    }

    // The method itself, not a call of it such as "Pages => pages ??= Build();".
    [GeneratedRegex(@"\bBuild\s*\(\s*\)\s*(?:=>|\{)")]
    private static partial Regex BuildRegex();

    [GeneratedRegex(@"^new\s*(?:[\w.]+\s*)?\(")]
    private static partial Regex NewRegex();

    [GeneratedRegex(@"\bVersions\s*=\s*\[")]
    private static partial Regex VersionsRegex();

    [GeneratedRegex(@"^nameof\s*\(\s*(?:[\w.]+\.)?(?<name>\w+)\s*\)$")]
    private static partial Regex NameofRegex();

    [GeneratedRegex(@"^[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)+$")]
    private static partial Regex ConstantRegex();

    [GeneratedRegex(@"^(?<name>[A-Za-z_]\w*)\s*:(?!:)\s*(?<value>[\s\S]+)$")]
    private static partial Regex NamedArgumentRegex();

    [GeneratedRegex(@"\(\s*(\d{4})\s*,\s*(\d{1,2})\s*,\s*(\d{1,2})\s*\)")]
    private static partial Regex DateRegex();

    [GeneratedRegex(@"\bconst\s+string\s+(?<name>\w+)\s*=\s*""(?<value>(?:[^""\\]|\\.)*)""")]
    private static partial Regex ConstantDeclarationRegex();
}
