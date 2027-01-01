//+:cnd:noEmit
namespace Boilerplate.Tests.Internal.Features.Template;

/// <summary>
/// <c>"sourceName": "Boilerplate"</c> makes the template engine rewrite that word everywhere it appears - file names,
/// namespaces, and <b>the inside of string literals</b>, including absolute urls. That is exactly what is wanted for
/// the project's own identifiers and exactly wrong for a url that points at somebody else's host: the emitted project
/// gets <c>https://github.com/bitfoundation/bitfabric/tree/main/src/Contoso</c>, which is a 404.
/// <para>
/// The failure is silent in every way that matters. It compiles, it renders, the link is a decorative badge nobody
/// clicks during development, and it only appears in a <b>generated</b> project - never in this repository, where the
/// url is correct. The author of the defect had even wrapped the region in <c>@*-:cnd:noEmit*@</c> believing it was
/// protected; that pragma toggles <i>conditional processing</i> only and has no bearing on the rename, so the guard
/// read as protection while doing nothing.
/// </para>
/// <para>
/// This is a source scan rather than a generation test on purpose: generating a project takes tens of seconds and
/// proves one configuration, while the property being defended - "no foreign url contains the sourceName" - is a
/// property of the source text and holds for all 22 of them.
/// </para>
/// </summary>
[TestClass, TestCategory(TestCategories.Template)]
public class SourceNameLeakTests
{
    /// <summary>
    /// The value of <c>sourceName</c> in <c>.template.config/template.json</c>.
    /// </summary>
    private const string SourceName = "Boilerplate";

    /// <summary>
    /// Hosts the generated app legitimately owns, where a rewritten <c>Boilerplate</c> is either correct or harmless:
    /// the placeholder web-app url the template tells the user to replace, and localhost.
    /// </summary>
    private static readonly string[] OwnHosts = ["use-your-web-app-url-here.com.invalid", "localhost", "0.0.0.1", "127.0.0.1"];

    private const string LowercaseSourceName = "boilerplate";

    private static readonly string[] ScannedExtensions = [".razor", ".cs", ".html", ".cshtml", ".ts", ".json", ".md", ".yml"];

    private static readonly Regex urlPattern = new(@"https?://[^\s""'<>)\]}\\]+", RegexOptions.Compiled);

    /// <summary>
    /// A path into the bitplatform or bitfabric repository naming the source name in any case, with or without a url
    /// around it: the template itself lives in bitfabric, so a link into its folder is the likeliest one to break.
    /// </summary>
    private static readonly Regex bitRepositoryPathPattern = new($@"bitfoundation/bit(?:platform|fabric)[^\s""'<>)\]}}\\]*{LowercaseSourceName}[^\s""'<>)\]}}\\]*", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    [TestMethod]
    public void NoForeignUrl_Should_ContainTheSourceName()
    {
        var root = TemplateTree.Root;

        var foreignUrls = new List<string>();
        var bitRepositoryPaths = new List<string>();

        foreach (var file in EnumerateSourceFiles(root))
        {
            var lineNumber = 0;
            foreach (var line in File.ReadAllText(file).Split('\n'))
            {
                lineNumber++;

                foreach (Match match in urlPattern.Matches(line))
                {
                    var url = match.Value.TrimEnd('.', ',', ';', ':');

                    // A `name=` value is the label a link gives what it creates, such as the deploy skill's Cloudflare
                    // token: named after the project on purpose.
                    if (Regex.Replace(url, @"([?&])name=[^&]*", "$1").Contains(SourceName, StringComparison.Ordinal) is false) continue;
                    if (Uri.TryCreate(url, UriKind.Absolute, out var uri) is false) continue;
                    if (OwnHosts.Any(h => uri.Host.Equals(h, StringComparison.OrdinalIgnoreCase))) continue;

                    foreignUrls.Add($"{Path.GetRelativePath(root, file)}:{lineNumber} -> {url}");
                }

                foreach (Match match in bitRepositoryPathPattern.Matches(line))
                {
                    bitRepositoryPaths.Add($"{Path.GetRelativePath(root, file)}:{lineNumber} -> {match.Value}");
                }
            }
        }

        Assert.IsEmpty(foreignUrls,
            $"An absolute url pointing at a host the generated app does not own contains the sourceName " +
            $"'{SourceName}', so `dotnet new -n Contoso` will rewrite it and ship a broken link. Either drop the " +
            $"renameable segment from the url or build it from a token that does not match the sourceName. " +
            $"Note that a `cnd:noEmit` pragma does NOT prevent this - it only toggles conditional processing." +
            $"{Environment.NewLine}{string.Join(Environment.NewLine, foreignUrls)}");

        Assert.IsEmpty(bitRepositoryPaths,
            $"A path in the bitplatform or bitfabric repository contains '{SourceName}' in some case, which the template " +
            $"engine rewrites, so `dotnet new -n Contoso` names a folder that doesn't exist there. A symbol that replaces a " +
            $"token with itself doesn't help, the engine drops it: link to a folder whose path doesn't have the word." +
            $"{Environment.NewLine}{string.Join(Environment.NewLine, bitRepositoryPaths)}");
    }

    private static IEnumerable<string> EnumerateSourceFiles(string root)
    {
        return Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                        .Where(f => ScannedExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                        .Where(f => f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") is false)
                        .Where(f => f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") is false)
                        .Where(f => f.Contains($"{Path.DirectorySeparatorChar}node_modules{Path.DirectorySeparatorChar}") is false);
    }
}
