namespace Boilerplate.Tests.Internal.Features.Template;

/// <summary>
/// Nothing in the build checks a documentation claim against the tree, which is why the same defect keeps coming
/// back: a folder is renamed, a namespace moves, a class is renamed, and the numbered guides plus <c>README.md</c>
/// plus <c>AGENTS.md</c> keep pointing at where things used to be. All of it compiles, and every one of those
/// documents ships verbatim into every generated customer project.
/// </summary>
[TestClass, TestCategory(TestCategories.Template)]
public class DocumentationPathTests
{
    /// <summary>
    /// The documents that ship to the user and are therefore worth holding to this standard. Everything under
    /// <c>.docs/</c>, the auto-opened <c>README.md</c>, the instruction files an AI agent reads before touching
    /// anything, and the two READMEs that sit next to shipped configuration.
    /// </summary>
    private static readonly string[] documentationGlobs =
    [
        ".docs/*.md",
        "README.md",
        "AGENTS.md",
        "CLAUDE.md",
        "GEMINI.md",
        ".github/copilot-instructions.md",
        ".github/agents/*.md",
        ".agents/skills/*/SKILL.md",
        ".claude/skills/*/SKILL.md",
    ];

    /// <summary>
    /// Only two constructs are treated as a path reference: a markdown link destination (<c>](...)</c>) and a
    /// backticked span. Bare prose is deliberately NOT scanned - a sentence like "run it in the src/Tests
    /// directory" would otherwise be read as a path called <c>src/Tests directory</c>, and filenames in this repo
    /// legitimately contain spaces (<c>.docs/00- Wiki.md</c>), so
    /// there is no character class that separates the two.
    /// </summary>
    /// <remarks>
    /// The inner alternation is what makes <c>[Stage 24](/.docs/24-%20...%20(Advanced).md)</c> work. CommonMark
    /// allows balanced parentheses in an unbracketed destination, and a filename may use
    /// them - so a naive <c>[^)]*</c> stops at <c>(Advanced</c> and reports a working link as broken.
    /// </remarks>
    private static readonly Regex linkDestination = new(
        @"]\((?<candidate>[^()\r\n]*(?:\([^()\r\n]*\)[^()\r\n]*)*)\)", RegexOptions.Compiled);

    private static readonly Regex backtickedSpan = new(@"`(?<candidate>[^`\r\n]+)`", RegexOptions.Compiled);

    /// <summary>The top-level directories a repository-relative path can start with.</summary>
    private static readonly string[] repositoryRoots =
        ["src/", ".docs/", ".github/", ".vscode/", ".template.config/",
         ".agents/", ".claude/", ".gemini/", ".cursor/", ".junie/", ".codex/"];

    /// <summary>
    /// Paths that are correctly absent, each for a reason that is not "the documentation is stale". Keep this list
    /// short and keep the reasons in it - an allow-list without reasons becomes the place stale links hide.
    /// </summary>
    private static readonly Dictionary<string, string> pathsThatAreDeliberatelyAbsent = new(StringComparer.OrdinalIgnoreCase)
    {
        // Firebase's own file, downloaded from the Firebase console by whoever enables push notifications.
        ["src/Client/Boilerplate.Client.Maui/Platforms/Android/google-services.json"] = "supplied by the user from the Firebase console",

        // The worked example in the DI guide walks the reader through creating this file.
        ["src/Client/Boilerplate.Client.Core/Infrastructure/Services/FeedbackService.cs"] = "the reader is told to create it; it is the guide's worked example",

        // Created by the test runner on the first `dotnet test`; template.json excludes `**/[Tt]est[Rr]esults/**`.
        ["src/Tests/TestResults"] = "created by the test runner; excluded by template.json",
        ["src/Tests/TestResults/Videos"] = "created by the test runner; excluded by template.json",
    };

    /// <summary>
    /// Every repository path a shipped document points at has to exist. This is the cheap half of the problem and
    /// it is the half that recurs: a single folder rename in <c>src/</c> invalidates a dozen links at once and
    /// nothing anywhere notices.
    /// </summary>
    [TestMethod]
    public void EveryRepositoryPathNamedInDocumentation_Should_ExistOnDisk()
    {
        var templateRoot = TemplateTree.Root;

        List<string> offenders = [];

        foreach (var (file, relativeFile) in EnumerateDocumentation(templateRoot))
        {
            var lines = File.ReadAllLines(file);

            for (var i = 0; i < lines.Length; i++)
            {
                var candidates = linkDestination.Matches(lines[i]).Select(match => (Candidate: match.Groups["candidate"].Value, FromLink: true))
                    .Concat(backtickedSpan.Matches(lines[i]).Select(match => (Candidate: match.Groups["candidate"].Value, FromLink: false)));

                foreach (var (candidate, fromLink) in candidates)
                {
                    if (TryNormalize(candidate, fromLink, out var path) is false)
                        continue;

                    if (pathsThatAreDeliberatelyAbsent.ContainsKey(path))
                        continue;

                    var full = Path.Combine(templateRoot, path.Replace('/', Path.DirectorySeparatorChar));

                    if (File.Exists(full) || Directory.Exists(full))
                        continue;

                    offenders.Add($"{relativeFile}:{i + 1}: {path}");
                }
            }
        }

        Assert.IsEmpty(offenders,
            $"""
             These documents point at paths that do not exist. Every one of them ships into every generated
             project. Fix the path, or - if the file is genuinely the reader's to create, or is removed by
             template.json - add it to `pathsThatAreDeliberatelyAbsent` WITH the reason:
             {string.Join(Environment.NewLine, offenders)}
             """);
    }

    /// <summary>
    /// Turns a link destination or backticked span into a repository-relative path, or rejects it. Rejected:
    /// anything that is not rooted in one of this repository's top-level directories, external URLs (a GitHub
    /// tree URL ends in a path that looks exactly like a local one), scaffolding placeholders, and build output.
    /// </summary>
    private static bool TryNormalize(string candidate, bool fromLink, out string path)
    {
        path = string.Empty;

        candidate = candidate.Trim();

        // A GitHub URL's tail (".../tree/develop/src/ResxTranslator") is a path shape but not a local path.
        if (candidate.Contains("://", StringComparison.Ordinal))
            return false;

        // `{FeatureName}`, `[Feature]`, `<name>` and `*.razor` are placeholders in the guides and skills.
        if (candidate.Contains('{') || candidate.Contains('[') || candidate.Contains('*') || candidate.Contains('<'))
            return false;

        // A link destination may carry an anchor or a title after the path, so it ends at the first
        // space. A backticked span has no such tail - it is the literal path - and several documents
        // name files whose names contain spaces (like .docs/00- Wiki.md), which cutting would turn
        // into a search for `.docs/00-`.
        var cut = fromLink ? candidate.IndexOfAny([' ', '#']) : candidate.IndexOf('#');
        if (cut >= 0)
            candidate = candidate[..cut];

        candidate = Uri.UnescapeDataString(candidate).Replace('\\', '/').TrimStart('/').TrimEnd('/');

        if (repositoryRoots.Any(root => candidate.StartsWith(root, StringComparison.Ordinal)) is false)
            return false;

        // Build output, such as `src/Tests/bin/Debug/net11.0/playwright.ps1`, which a document may tell the reader to run
        // and which only exists after a build.
        if (candidate.Contains("/bin/", StringComparison.Ordinal) || candidate.Contains("/obj/", StringComparison.Ordinal))
            return false;

        path = candidate;
        return true;
    }

    private static IEnumerable<(string File, string RelativeFile)> EnumerateDocumentation(string templateRoot)
    {
        foreach (var glob in documentationGlobs)
        {
            var directory = Path.GetDirectoryName(glob.Replace('/', Path.DirectorySeparatorChar)) ?? string.Empty;
            var pattern = Path.GetFileName(glob);

            // A `*` directory segment (`.agents/skills/*/SKILL.md`) fans out over the matching subdirectories,
            // so a skill added tomorrow is held to this standard without anyone editing the glob list.
            var searchRoots = directory.Contains('*')
                ? ExpandWildcardDirectory(templateRoot, directory)
                : [Path.Combine(templateRoot, directory)];

            foreach (var searchRoot in searchRoots)
            {
                if (Directory.Exists(searchRoot) is false)
                    continue;

                foreach (var file in Directory.EnumerateFiles(searchRoot, pattern, SearchOption.TopDirectoryOnly))
                {
                    yield return (file, Path.GetRelativePath(templateRoot, file).Replace(Path.DirectorySeparatorChar, '/'));
                }
            }
        }
    }

    private static IEnumerable<string> ExpandWildcardDirectory(string templateRoot, string directory)
    {
        IEnumerable<string> roots = [templateRoot];

        foreach (var segment in directory.Split(Path.DirectorySeparatorChar))
        {
            roots = segment == "*"
                ? roots.SelectMany(root => Directory.Exists(root) ? Directory.EnumerateDirectories(root) : [])
                : roots.Select(root => Path.Combine(root, segment));
        }

        return roots;
    }
}
