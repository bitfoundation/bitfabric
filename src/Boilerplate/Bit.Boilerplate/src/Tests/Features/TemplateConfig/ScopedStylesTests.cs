using System.Text;

namespace Boilerplate.Tests.Features.TemplateConfig;

/// <summary>
/// A component's scoped styles (its <c>.razor.scss</c>) reach only the elements written in its own markup. The element of a child component -
/// a Bit component or one of the app's - carries the child's scope, so a rule for a class given to it through <c>Class</c> or <c>Classes</c>
/// needs <c>::deep</c>, and <c>::deep</c> needs an element of the component's own around it. A rule that misses either is dropped without a
/// word: the page still builds and renders, only without that style, and no other test notices.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public partial class ScopedStylesTests
{
    [TestMethod]
    public void ARuleForAClassGivenToAChildComponent_Should_GoThroughDeep_FromAnElementOfTheComponentsOwn()
    {
        var root = Directory.GetParent(AppContext.BaseDirectory);
        while (root is not null && Directory.Exists(Path.Combine(root.FullName, "src", "Shared")) is false)
            root = root.Parent;
        if (root is null)
            Assert.Inconclusive("The source folder is not next to the test run.");

        var offenders = new List<string>();
        var checkedFiles = 0;
        foreach (var scss in Directory.EnumerateFiles(Path.Combine(root.FullName, "src"), "*.razor.scss", SearchOption.AllDirectories)
            .Where(f => new[] { "bin", "obj", "node_modules" }.Any(d => f.Contains($"{Path.DirectorySeparatorChar}{d}{Path.DirectorySeparatorChar}")) is false))
        {
            var razor = scss[..^".scss".Length];
            if (File.Exists(razor) is false)
                continue;

            checkedFiles++;
            foreach (var problem in Check(File.ReadAllText(razor), File.ReadAllText(scss)))
                offenders.Add($"{Path.GetRelativePath(root.FullName, scss)}:{problem}");
        }

        Assert.IsGreaterThan(20, checkedFiles, "Almost no scoped stylesheets were found, so this test would pass vacuously.");
        Assert.IsEmpty(offenders, $"These rules never reach their element:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    [TestMethod]
    public void TheCheck_Should_CatchARuleWithoutDeep_AndADeepWithNothingOfTheComponentsOwnAround()
    {
        const string razor = """
            <div class="grid">
                <BitCard Class="tile" OnClick="@(() => Open(1))"><span class="name">@Name</span></BitCard>
                <BitButton Class="@($"chip{(selected ? " on" : string.Empty)}")" />
            </div>
            <BitText Class="alone">x</BitText>
            """;

        Assert.HasCount(5, Check(razor, ".grid { .tile { height: 1rem; } } .name { color: red; } .chip { color: red; &.on { color: red; } } ::deep .alone { color: red; } .grid form { gap: 1rem; }"),
            "The tile, the chip, the chip that is on, the text with no element of its own around it, and a form a child component renders.");
        Assert.IsEmpty(Check(razor, ".grid { ::deep .tile { height: 1rem; } } .tile .name { color: red; } ::deep .chip { &.on { color: red; } } .grid ::deep .chip { color: red; } .grid ::deep form { gap: 1rem; } div span { color: red; }"));

        // A card at the root whose class comes from C#: nothing in the markup carries the scope ::deep starts from.
        Assert.HasCount(1, Check("""<CascadingValue Value="this"><BitCard Class="@ClassName">@ChildContent</BitCard></CascadingValue>""", "::deep .filter-card { display: grid; }"));

        // A rule that only nests others emits no selector of its own; one that declares, even inside @media, does.
        const string card = """<div><BitCard Class="tile"><span class="name">@Name</span></BitCard></div>""";
        Assert.IsEmpty(Check(card, ".tile { .name { color: red; } }"));
        Assert.HasCount(1, Check(card, ".tile { .name { color: red; } @media (width > 40rem) { gap: 1rem } }"));

        // span.label reaches the span of the component's own; .label alone misses the text the same class is given to.
        Assert.HasCount(1, Check("""<div><span class="label">Owned</span><BitText Class="label">Child</BitText></div>""", "span.label { color: red; } .label { color: red; }"));

        // The text of an attribute selector is not a class the rule requires.
        Assert.IsEmpty(Check("""<div><button data-label="Open .tile">x</button><BitCard Class="tile" /></div>""", """button[data-label="Open .tile"] { color: red; }"""));

        // @at-root leaves .host behind, so its ::deep starts from the top, where the second card has no element of the component's own around it.
        const string cards = """<div class="host"><BitCard Class="tile" /></div><BitCard Class="tile" />""";
        Assert.IsEmpty(Check(cards, ".host { ::deep .tile { color: red; } }"));
        Assert.HasCount(2, Check(cards, ".host { @at-root { ::deep .tile { color: red; } } @at-root ::deep .tile { color: red; } }"));
    }

    /// <summary>What each class of a component's markup is put on.</summary>
    private sealed class ClassUse
    {
        /// <summary>The elements of the markup it is on, which carry the component's scope.</summary>
        public HashSet<string> Tags { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool OnElement => Tags.Count > 0;

        /// <summary>The first child component it is given to, whose element carries the child's scope.</summary>
        public string? Component { get; set; }

        /// <summary>Given to a child component with no element of the markup around it, so <c>::deep</c> has nowhere to start.</summary>
        public bool WithoutElementAround { get; set; }
    }

    private static List<string> Check(string razor, string scss)
    {
        var uses = ReadClasses(razor, out var elements);
        var problems = new List<string>();

        foreach (var (line, selector) in ReadSelectors(scss))
        {
            var parts = Compounds(selector);
            var deep = parts.IndexOf("::deep");

            if (deep < 0)
            {
                // A compound that names an element, such as span.label, reaches the span of the markup that carries the class, though a child component carries it too.
                var type = Regex.Match(parts[^1], @"^[a-z][a-z0-9]*(?![\w-])", RegexOptions.None, TimeSpan.FromSeconds(1)).Value;
                var given = Classes(parts[^1]).FirstOrDefault(n => uses.TryGetValue(n, out var use) && use.Component is not null && (type.Length == 0 || use.Tags.Contains(type) is false));
                if (given is not null)
                {
                    problems.Add($"{line}: {selector} - .{given} is given to <{uses[given].Component}>, whose element has its own scope: the rule needs ::deep");
                    continue;
                }

                // An element the markup never writes, such as the form of an EditForm, is a child component's and carries its scope.
                if (type.Length > 0 && elements.Contains(type) is false)
                    problems.Add($"{line}: {selector} - no <{type}> is written in this component's markup, so a child component renders it with its own scope: the rule needs ::deep");
                continue;
            }

            if (deep > 0)
            {
                var anchor = Classes(parts[deep - 1]).FirstOrDefault(n => uses.TryGetValue(n, out var use) && use is { Component: not null, OnElement: false });
                if (anchor is not null)
                    problems.Add($"{line}: {selector} - ::deep starts from .{anchor}, which is given to <{uses[anchor].Component}>: start it from an element of the component's own");
                continue;
            }

            // ::deep at the top starts from the component's own elements; a markup that writes none (a Bit component at its root) gives it nothing.
            if (elements.Count == 0)
            {
                problems.Add($"{line}: {selector} - the markup writes no element of its own, so ::deep has nowhere to start");
                continue;
            }

            var target = parts.Skip(1).SelectMany(Classes).FirstOrDefault(uses.ContainsKey);
            if (target is not null && uses[target] is { Component: not null, OnElement: false, WithoutElementAround: true } alone)
                problems.Add($"{line}: {selector} - .{target} is given to <{alone.Component}> with no element of the component's own around it, so ::deep has nowhere to start");
        }

        return problems;
    }

    /// <summary>The compounds of a selector, with <c>::deep</c> as one of its own; the combinators are dropped.</summary>
    private static List<string> Compounds(string selector)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        var depth = 0;

        void Flush()
        {
            var part = current.ToString().Trim();
            current.Clear();
            if (part.Length == 0)
                return;
            if (part.StartsWith("::deep", StringComparison.Ordinal))
            {
                parts.Add("::deep");
                part = part["::deep".Length..];
                if (part.Length > 0)
                    parts.Add(part);
                return;
            }
            parts.Add(part);
        }

        foreach (var ch in selector)
        {
            if (ch is '(' or '[') depth++;
            if (ch is ')' or ']') depth--;
            if (depth == 0 && (char.IsWhiteSpace(ch) || ch is '>' or '+' or '~'))
            {
                Flush();
                continue;
            }
            current.Append(ch);
        }
        Flush();

        return parts.Count == 0 ? [""] : parts;
    }

    /// <summary>The classes a compound requires, leaving out those inside <c>:not(...)</c>, <c>:has(...)</c> and the like, and the text of an attribute selector.</summary>
    private static IEnumerable<string> Classes(string compound)
    {
        var outside = Regex.Replace(compound, @"\([^()]*\)|\[[^\]]*\]", "()", RegexOptions.None, TimeSpan.FromSeconds(1));
        return Regex.Matches(outside, @"\.(-?[A-Za-z_][\w-]*)", RegexOptions.None, TimeSpan.FromSeconds(1))
            .Select(m => m.Groups[1].Value)
            .Where(n => n.StartsWith("bit-", StringComparison.Ordinal) is false);
    }

    // ---- The stylesheet: every rule's selectors, resolved against the rules it is nested in.

    /// <summary>A style rule, with its selectors resolved against the rules it is nested in.</summary>
    private sealed class Rule(int line, List<string> selectors)
    {
        public int Line { get; } = line;

        public List<string> Selectors { get; } = selectors;

        /// <summary>Whether it declares anything itself: <c>.tile { .name { ... } }</c> emits <c>.tile .name</c>, never <c>.tile</c>.</summary>
        public bool Declares { get; set; }
    }

    /// <summary>The selectors of the rules that declare something, each with the line it starts on.</summary>
    private static List<(int Line, string Selector)> ReadSelectors(string scss)
    {
        var text = StripScssComments(scss);
        var rules = new List<Rule>();
        // Each open block: the rule its declarations go to (null at the top), and whether it is not a rule at all: a mixin, a font face, keyframes.
        var stack = new Stack<(Rule? Rule, bool Skip)>();
        stack.Push((null, false));
        var prelude = new StringBuilder();
        var preludeStart = -1;

        Rule Add(int line, List<string> selectors)
        {
            var rule = new Rule(line, selectors);
            rules.Add(rule);
            return rule;
        }

        // A declaration, or an @include or @extend that brings some in, makes the rule it is in emit its selectors; a Sass variable does not.
        void EndStatement()
        {
            var statement = prelude.ToString().Trim();
            if (stack.Peek() is ({ } rule, false) && statement.Length > 0 && statement.StartsWith('$') is false
                && (statement.StartsWith('@') is false || Regex.IsMatch(statement, @"^@(include|extend)\b", RegexOptions.None, TimeSpan.FromSeconds(1))))
                rule.Declares = true;
            prelude.Clear();
            preludeStart = -1;
        }

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];

            if (ch == '#' && i + 1 < text.Length && text[i + 1] == '{')
            {
                var end = text.IndexOf('}', i);
                end = end < 0 ? text.Length - 1 : end;
                if (preludeStart < 0) preludeStart = i;
                prelude.Append(text, i, end - i + 1);
                i = end;
                continue;
            }

            if (ch is '"' or '\'')
            {
                var end = text.IndexOf(ch, i + 1);
                end = end < 0 ? text.Length - 1 : end;
                if (preludeStart < 0) preludeStart = i;
                prelude.Append(text, i, end - i + 1);
                i = end;
                continue;
            }

            if (ch == '{')
            {
                var (parent, skip) = stack.Peek();
                var head = prelude.ToString().Trim();
                var line = text[..Math.Max(preludeStart, 0)].Count(c => c == '\n') + 1;

                if (skip)
                {
                    stack.Push((null, true));
                }
                else if (head.StartsWith('@'))
                {
                    var keyword = Regex.Match(head, @"^@([\w-]+)", RegexOptions.None, TimeSpan.FromSeconds(1)).Groups[1].Value;
                    var rest = head[(keyword.Length + 1)..].Trim();
                    if (keyword == "at-root" && rest.StartsWith('(') is false)
                    {
                        // @at-root leaves the rules it is nested in: what it holds, or the selector it names, stands at the top.
                        stack.Push(rest.Length == 0
                            ? (null, false)
                            : (Add(line, [.. SplitTopLevel(rest).SelectMany(o => parent is not null && o.Contains('&') ? parent.Selectors.Select(p => o.Replace("&", p)) : [o])]), false));
                    }
                    else
                    {
                        var transparent = keyword is "media" or "supports" or "container" or "layer" or "include" or "each" or "for" or "if" or "else" or "while" or "at-root";
                        stack.Push(transparent ? (parent, false) : (null, true));
                    }
                }
                else if (head.EndsWith(':'))
                {
                    // A nested property, such as font: { family: ... }, declares for the rule it is in.
                    parent?.Declares = true;
                    stack.Push((null, true));
                }
                else
                {
                    var own = SplitTopLevel(head);
                    stack.Push((Add(line, parent is null
                        ? own
                        : [.. parent.Selectors.SelectMany(p => own.Select(o => o.Contains('&') ? o.Replace("&", p) : $"{p} {o}"))]), false));
                }

                prelude.Clear();
                preludeStart = -1;
                continue;
            }

            if (ch == '}')
            {
                EndStatement();
                if (stack.Count > 1)
                    stack.Pop();
                continue;
            }

            if (ch == ';')
            {
                EndStatement();
                continue;
            }

            if (preludeStart < 0 && char.IsWhiteSpace(ch) is false)
                preludeStart = i;
            prelude.Append(ch);
        }

        return [.. rules.Where(r => r.Declares).SelectMany(r => r.Selectors.Select(s => (r.Line, s)))];
    }

    private static List<string> SplitTopLevel(string selectors)
    {
        var result = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < selectors.Length; i++)
        {
            if (selectors[i] == '(') depth++;
            else if (selectors[i] == ')') depth--;
            else if (selectors[i] == ',' && depth == 0)
            {
                result.Add(selectors[start..i].Trim());
                start = i + 1;
            }
        }
        result.Add(selectors[start..].Trim());
        return [.. result.Where(s => s.Length > 0)];
    }

    /// <summary>Blanks the comments out, keeping the line breaks so the lines stay where they are.</summary>
    private static string StripScssComments(string scss)
    {
        var text = new StringBuilder(scss.Length);
        for (var i = 0; i < scss.Length; i++)
        {
            var ch = scss[i];
            if (ch is '"' or '\'')
            {
                var end = scss.IndexOf(ch, i + 1);
                end = end < 0 ? scss.Length - 1 : end;
                text.Append(scss, i, end - i + 1);
                i = end;
            }
            else if (ch == '/' && i + 1 < scss.Length && scss[i + 1] == '*')
            {
                var end = scss.IndexOf("*/", i + 2, StringComparison.Ordinal);
                end = end < 0 ? scss.Length - 2 : end;
                text.Append(Blank(scss[i..(end + 2)]));
                i = end + 1;
            }
            else if (ch == '/' && i + 1 < scss.Length && scss[i + 1] == '/' && (i == 0 || scss[i - 1] != ':'))
            {
                var end = scss.IndexOf('\n', i);
                end = end < 0 ? scss.Length : end;
                text.Append(' ', end - i);
                i = end - 1;
            }
            else
            {
                text.Append(ch);
            }
        }
        return text.ToString();
    }

    private static string Blank(string text) => new([.. text.Select(c => c == '\n' ? '\n' : ' ')]);

    // ---- The markup: which classes go on its own elements and which are given to child components.

    private static readonly HashSet<string> VoidElements = ["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr"];

    private static Dictionary<string, ClassUse> ReadClasses(string razor, out HashSet<string> elements)
    {
        var text = StripRazor(razor);
        var uses = new Dictionary<string, ClassUse>(StringComparer.Ordinal);
        elements = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var open = new List<string>();
        var i = 0;

        while (i < text.Length)
        {
            if (text[i] != '<' || i + 1 >= text.Length)
            {
                i++;
                continue;
            }

            if (text[i + 1] == '/')
            {
                var (closing, after) = ReadName(text, i + 2);
                var at = open.FindLastIndex(t => t == closing);
                if (at >= 0)
                    open.RemoveRange(at, open.Count - at);
                var end = text.IndexOf('>', after);
                i = end < 0 ? text.Length : end + 1;
                continue;
            }

            // A tag starts with a letter and follows no identifier: List<string> and a < b are not tags.
            if (char.IsLetter(text[i + 1]) is false || (i > 0 && (char.IsLetterOrDigit(text[i - 1]) || text[i - 1] == '_')))
            {
                i++;
                continue;
            }

            var (tag, pos) = ReadName(text, i + 1);
            var isComponent = char.IsUpper(tag[0]) || tag.Contains('.');
            if (isComponent is false)
                elements.Add(tag);
            var selfClosing = false;

            while (pos < text.Length)
            {
                while (pos < text.Length && char.IsWhiteSpace(text[pos]))
                    pos++;
                if (pos >= text.Length)
                    break;
                if (text[pos] == '>')
                {
                    pos++;
                    break;
                }
                if (text[pos] == '/' && pos + 1 < text.Length && text[pos + 1] == '>')
                {
                    selfClosing = true;
                    pos += 2;
                    break;
                }

                var nameStart = pos;
                while (pos < text.Length && char.IsWhiteSpace(text[pos]) is false && text[pos] is not ('=' or '>') && (text[pos] == '/' && pos + 1 < text.Length && text[pos + 1] == '>') is false)
                    pos++;
                var attribute = text[nameStart..pos];
                if (attribute.Length == 0)
                {
                    pos++;
                    continue;
                }

                var afterName = pos;
                while (pos < text.Length && char.IsWhiteSpace(text[pos]))
                    pos++;
                if (pos < text.Length && text[pos] == '=')
                {
                    pos++;
                    while (pos < text.Length && char.IsWhiteSpace(text[pos]))
                        pos++;
                    var words = new StringBuilder();
                    pos = ReadValue(text, pos, words);

                    var lower = attribute.ToLowerInvariant();
                    if (lower == "class" || (isComponent && (lower.EndsWith("class", StringComparison.Ordinal) || lower.EndsWith("classes", StringComparison.Ordinal))))
                    {
                        foreach (var name in words.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                            .Where(w => Regex.IsMatch(w, @"^-?[A-Za-z_][\w-]*[\w]$|^[A-Za-z]$", RegexOptions.None, TimeSpan.FromSeconds(1))))
                        {
                            var use = uses.TryGetValue(name, out var known) ? known : uses[name] = new ClassUse();
                            if (isComponent)
                            {
                                use.Component ??= tag;
                                if (open.Any(t => char.IsLower(t[0]) && t.Contains('.') is false) is false)
                                    use.WithoutElementAround = true;
                            }
                            else
                            {
                                use.Tags.Add(tag);
                            }
                        }
                    }
                }
                else
                {
                    pos = afterName;
                }
            }

            if (selfClosing is false && VoidElements.Contains(tag) is false && tag != "text")
                open.Add(tag);
            i = pos;
        }

        // A markup template in a code block (a RenderFragment property) is written in this component too, so its elements carry its scope.
        var uncommented = Regex.Replace(razor, @"@\*.*?\*@|<!--.*?-->", string.Empty, RegexOptions.Singleline, TimeSpan.FromSeconds(1));
        foreach (Match element in Regex.Matches(uncommented, @"<([a-z][a-z0-9]*)\b", RegexOptions.None, TimeSpan.FromSeconds(1)))
            elements.Add(element.Groups[1].Value);

        return uses;
    }

    private static (string Name, int After) ReadName(string text, int start)
    {
        var end = start;
        while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '.' or '-' or '_' or ':'))
            end++;
        return (text[start..end], end);
    }

    /// <summary>Reads an attribute's value, quoted or not, and collects the words of its markup text and of the C# strings in it.</summary>
    private static int ReadValue(string text, int pos, StringBuilder words)
    {
        if (pos >= text.Length)
            return pos;

        var quote = text[pos] is '"' or '\'' ? text[pos] : '\0';
        if (quote != '\0')
            pos++;

        var depth = 0;
        while (pos < text.Length)
        {
            var ch = text[pos];
            if (depth == 0 && (quote != '\0' ? ch == quote : char.IsWhiteSpace(ch) || ch == '>' || (ch == '/' && pos + 1 < text.Length && text[pos + 1] == '>')))
                return quote != '\0' ? pos + 1 : pos;

            if (depth > 0 && IsStringStart(text, pos))
            {
                words.Append(' ');
                pos = SkipString(text, pos, words);
                words.Append(' ');
                continue;
            }

            if (ch is '(' or '[' or '{') depth++;
            else if (ch is ')' or ']' or '}') depth = Math.Max(0, depth - 1);
            else if (depth == 0) words.Append(ch);
            else words.Append(' ');
            pos++;
        }

        return pos;
    }

    private static bool IsStringStart(string text, int pos)
    {
        var at = pos;
        while (at < text.Length && text[at] is '$' or '@' && at - pos < 2)
            at++;
        return at < text.Length && text[at] == '"';
    }

    /// <summary>Skips a C# string (plain, verbatim or interpolated), collecting its text and the strings in its holes.</summary>
    private static int SkipString(string text, int pos, StringBuilder words)
    {
        var interpolated = false;
        var verbatim = false;
        while (text[pos] is '$' or '@')
        {
            interpolated |= text[pos] == '$';
            verbatim |= text[pos] == '@';
            pos++;
        }
        pos++; // The opening quote.

        while (pos < text.Length)
        {
            var ch = text[pos];
            if (verbatim is false && ch == '\\')
            {
                pos += 2;
                continue;
            }
            if (ch == '"')
            {
                if (verbatim && pos + 1 < text.Length && text[pos + 1] == '"')
                {
                    pos += 2;
                    continue;
                }
                return pos + 1;
            }
            if (interpolated && ch == '{')
            {
                if (pos + 1 < text.Length && text[pos + 1] == '{')
                {
                    pos += 2;
                    continue;
                }
                words.Append(' ');
                pos = SkipHole(text, pos + 1, words);
                words.Append(' ');
                continue;
            }
            words.Append(ch);
            pos++;
        }

        return pos;
    }

    private static int SkipHole(string text, int pos, StringBuilder words)
    {
        var depth = 0;
        while (pos < text.Length)
        {
            if (IsStringStart(text, pos))
            {
                words.Append(' ');
                pos = SkipString(text, pos, words);
                words.Append(' ');
                continue;
            }
            var ch = text[pos];
            if (ch is '(' or '[' or '{') depth++;
            else if (ch is ')' or ']') depth--;
            else if (ch == '}')
            {
                if (depth == 0)
                    return pos + 1;
                depth--;
            }
            pos++;
        }
        return pos;
    }

    /// <summary>Blanks out Razor comments, HTML comments, code blocks and the contents of style and script elements.</summary>
    private static string StripRazor(string razor)
    {
        var text = razor;
        text = Regex.Replace(text, @"@\*.*?\*@", m => Blank(m.Value), RegexOptions.Singleline, TimeSpan.FromSeconds(1));
        text = Regex.Replace(text, @"<!--.*?-->", m => Blank(m.Value), RegexOptions.Singleline, TimeSpan.FromSeconds(1));
        text = Regex.Replace(text, @"(<(style|script)\b[^>]*>)(.*?)(</\2>)", m => m.Groups[1].Value + Blank(m.Groups[3].Value) + m.Groups[4].Value, RegexOptions.Singleline | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));

        foreach (Match block in Regex.Matches(text, @"@(code|functions)\s*\{", RegexOptions.None, TimeSpan.FromSeconds(1)).Reverse())
        {
            var depth = 0;
            var end = block.Index + block.Length - 1;
            for (; end < text.Length; end++)
            {
                if (text[end] == '{') depth++;
                else if (text[end] == '}' && --depth == 0) break;
            }
            end = Math.Min(end, text.Length - 1);
            text = text[..block.Index] + Blank(text[block.Index..(end + 1)]) + text[(end + 1)..];
        }

        return text;
    }
}
