using System.Reflection;

namespace Bit.Fabric.Tests.Features.Culture;

/// <summary>
/// Adding (or removing) a culture touches five lists in five subsystems that cannot share code - an attribute
/// argument must be a constant, the translator's configuration is JSON and a static page has no server to render it -
/// so they are bound together here instead:
/// <list type="number">
/// <item><c>CultureInfoManager.SupportedCultures</c> - what the app itself supports.</item>
/// <item>Android's <c>MainActivity</c> <c>DataPathPrefixes</c> - the culture-prefixed app-link paths, in BOTH the
/// canonical and the lowercased casing. Miss one and every <c>https://your-app/xx-XX/...</c> link - the only form the
/// server mints for that culture (See <c>UseCultureUrlRedirection</c>) - silently opens in the phone's browser
/// instead of the installed app. No error anywhere; it just looks like a marketing problem.</item>
/// <item>The Apple apps' <c>Platforms/Apple/InfoPlist</c> - without a file there, the camera's and the microphone's questions
/// and the system's own words in the app, such as Paste, are in English for that culture.</item>
/// <item><c>Bit.ResxTranslator.json</c>'s <c>SupportedLanguages</c> - without the language there, the CD pipelines
/// deploy that culture with untranslated resources.</item>
/// <item>Client.Web's <c>index.html</c> - the cultures the standalone app can start in, each with only its own ICU data
/// (See <c>CultureService.IsCultureDataLoaded</c>).</item>
/// </list>
/// The repository root is located by <c>Bit.ResxTranslator.json</c> rather than by <c>.template.config</c>, and the
/// MAUI project is found by pattern rather than by name, so neither lookup depends on the template layout.
/// </summary>
[TestClass]
public partial class SupportedCulturesInMainActivityTests
{
    [TestMethod, TestCategory("FastTest"), TestCategory("Localization")]
    public void SupportedCulturesInMainActivity()
    {
        if (CultureInfoManager.InvariantGlobalization)
        {
            Assert.Inconclusive("On an invariant globalization build the culture lists are dormant; there is nothing to keep in step.");
        }

        var repositoryRoot = FindRepositoryRoot();
        var cultureNames = CultureInfoManager.SupportedCultures.Select(sc => sc.Culture.Name).ToArray();

        Assert.IsGreaterThan(0, cultureNames.Length, "SupportedCultures parsed to zero cultures - the rest of this test would be vacuous.");

        // ---- MainActivity's DataPathPrefixes ----

        var mainActivityFile = Directory
            .EnumerateFiles(Path.Combine(repositoryRoot, "src", "Client"), "MainActivity.cs", SearchOption.AllDirectories)
            .SingleOrDefault(file => file.Replace('\\', '/').Contains("/Platforms/Android/", StringComparison.Ordinal));

        Assert.IsNotNull(mainActivityFile, "No Android MainActivity.cs was found under src/Client - the app-link prefixes cannot be verified.");

        var mainActivity = File.ReadAllText(mainActivityFile);
        List<string> missingPrefixes = [];

        foreach (var cultureName in cultureNames)
        {
            // Both casings, because Android matches pathPrefix case-sensitively and links arrive in both forms
            // (the server canonicalizes to /fa-IR, humans type /fa-ir).
            foreach (var prefix in new[] { $"\"/{cultureName}\"", $"\"/{cultureName.ToLowerInvariant()}\"" })
            {
                if (mainActivity.Contains(prefix, StringComparison.Ordinal) is false)
                    missingPrefixes.Add(prefix);
            }
        }

        Assert.IsEmpty(missingPrefixes,
            $"{Path.GetFileName(mainActivityFile)}'s DataPathPrefixes is missing: {string.Join(", ", missingPrefixes)}. " +
            "Without them, culture-prefixed app links of those cultures open in the browser instead of the installed Android app.");

        // ---- The Apple apps' InfoPlist ----

        var infoPlistFolder = Path.Combine(Path.GetDirectoryName(mainActivityFile)!, "..", "Apple", "InfoPlist");

        // zh-Hans for zh-CN and fa for fa-IR, the names Apple's folders have.
        var missingInfoPlists = CultureInfoManager.SupportedCultures
            .Select(sc => $"{sc.Culture.Parent.Name}.strings")
            .Distinct()
            .Where(name => File.Exists(Path.Combine(infoPlistFolder, name)) is false)
            .ToArray();

        Assert.IsEmpty(missingInfoPlists, $"Platforms/Apple/InfoPlist is missing: {string.Join(", ", missingInfoPlists)}.");

        // ---- Bit.ResxTranslator.json's SupportedLanguages ----

        using var translatorConfig = JsonDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, "Bit.ResxTranslator.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });

        var defaultLanguage = translatorConfig.RootElement.GetProperty("DefaultLanguage").GetString();

        var supportedLanguages = translatorConfig.RootElement.GetProperty("SupportedLanguages")
            .EnumerateArray().Select(language => language.GetString()).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missingLanguages = cultureNames
            .Select(cultureName => cultureName.Split('-')[0])
            .Where(language => string.Equals(language, defaultLanguage, StringComparison.OrdinalIgnoreCase) is false)
            .Distinct()
            .Where(language => supportedLanguages.Contains(language) is false)
            .ToArray();

        Assert.IsEmpty(missingLanguages,
            $"Bit.ResxTranslator.json's SupportedLanguages is missing: {string.Join(", ", missingLanguages)}. " +
            "Without them, the CD pipelines deploy those cultures with untranslated resources.");
    }

    /// <summary>A page the same list doesn't cover opens in the phone's browser, unless its link names a culture. The website's pages and a project's public status page stay there.</summary>
    [TestMethod, TestCategory("FastTest")]
    public void EveryPageOfTheApp_Should_OpenInTheAndroidApp()
    {
        var mainActivity = File.ReadAllText(Directory
            .EnumerateFiles(Path.Combine(FindRepositoryRoot(), "src", "Client"), "MainActivity.cs", SearchOption.AllDirectories)
            .Single(file => file.Replace('\\', '/').Contains("/Platforms/Android/", StringComparison.Ordinal)));

        var prefixes = Regex.Matches(mainActivity, @"PageUrls\.(\w+)")
            .Select(match => (string)typeof(PageUrls).GetField(match.Groups[1].Value)!.GetRawConstantValue()!)
            .Where(url => url is not PageUrls.Home)
            .ToArray();

        var missingPages = typeof(Client.Core.Components.Routes).Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>())
            .Select(route => route.Template)
            .Where(url => url.StartsWith('/') && url is not PageUrls.Home && url.StartsWith("/status/") is false && prefixes.Any(url.StartsWith) is false)
            .ToArray();

        Assert.IsEmpty(missingPages, $"MainActivity.cs's DataPathPrefixes is missing: {string.Join(", ", missingPages)}.");
    }

    [TestMethod, TestCategory("FastTest"), TestCategory("Localization")]
    public void EverySupportedCulture_Should_AppearInClientWebIndexHtml()
    {
        if (CultureInfoManager.InvariantGlobalization)
        {
            Assert.Inconclusive("On an invariant globalization build the app loads no ICU data; there is nothing to keep in step.");
        }

        var indexHtmlFile = Directory
            .EnumerateFiles(Path.Combine(FindRepositoryRoot(), "src", "Client"), "index.html", SearchOption.AllDirectories)
            .SingleOrDefault(file => file.Replace('\\', '/').EndsWith(".Client.Web/wwwroot/index.html", StringComparison.Ordinal));

        Assert.IsNotNull(indexHtmlFile, "No Client.Web wwwroot/index.html was found under src/Client - its cultures cannot be verified.");

        var indexHtmlCultures = Regex.Match(File.ReadAllText(indexHtmlFile), "data-cultures=\"([^\"]*)\"").Groups[1].Value.Split(',');

        var missingCultures = CultureInfoManager.SupportedCultures
            .Select(sc => sc.Culture.Name)
            .Except(indexHtmlCultures)
            .ToArray();

        Assert.IsEmpty(missingCultures,
            $"Client.Web's index.html is missing: {string.Join(", ", missingCultures)}. Without them, the standalone app opened in " +
            "those cultures starts with the ICU data of the browser's language, and formats their dates, numbers and text direction without their own.");
    }

    /// <summary>
    /// Walks up from the test binaries to the directory holding <c>Bit.ResxTranslator.json</c> - the repository root
    /// of the template's own tree AND of every generated project, which is what lets this test run in both.
    /// </summary>
    internal static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Bit.ResxTranslator.json")))
                return directory.FullName;
        }

        throw new AssertFailedException("No Bit.ResxTranslator.json above the test binaries; the repository root could not be located.");
    }
}
