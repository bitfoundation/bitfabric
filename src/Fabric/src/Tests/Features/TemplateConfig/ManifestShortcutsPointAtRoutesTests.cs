using System.Reflection;
using System.Text.Json;

namespace Bit.Fabric.Tests.Features.TemplateConfig;

/// <summary>
/// Every url advertised in the PWA manifest's <c>shortcuts</c> has to be a route the app actually serves.
/// <para>
/// This is invisible during development by construction: manifest shortcuts are the browser's jump list, reachable
/// only after the PWA is installed, so nothing in a normal run - or in any other test in this suite - ever navigates
/// to one. The <c>Profile</c> shortcut pointed at <c>/profile</c> for as long as it took to notice, which is a route
/// that has not existed since the standalone profile page was folded into <c>SettingsPage</c>'s accordion; tapping it
/// landed on "page not found" in 100% of generated projects.
/// </para>
/// <para>
/// The manifest is read as source, and in the template's own tree every conditional branch in it at once - the
/// <c>offlineDb</c>, <c>sample</c> and <c>module</c> shortcuts included - since <c>PageUrls</c>' own conditionals are C#
/// comments too and its tree compiles every constant.
/// </para>
/// </summary>
[TestClass]
public class ManifestShortcutsPointAtRoutesTests
{
    [TestMethod, TestCategory("FastTest")]
    public void ManifestShortcutsPointAtRoutes()
    {
        var manifest = ReadProjectFile("src/Client/Bit.Fabric.Client.Web/wwwroot/manifest.json");

        // The template engine's .json handling uses `//` comments for its conditionals, so the JSON reader has to skip
        // them - which conveniently leaves every branch's shortcut in the document.
        using var document = JsonDocument.Parse(manifest, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });

        Assert.IsTrue(document.RootElement.TryGetProperty("shortcuts", out var shortcuts),
            "manifest.json has no shortcuts array. If shortcuts were removed deliberately, delete this test with them.");

        var knownUrls = KnownPageUrls();
        var checkedAny = false;

        foreach (var shortcut in shortcuts.EnumerateArray())
        {
            var url = shortcut.GetProperty("url").GetString()!;
            var name = shortcut.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : url;
            checkedAny = true;

            Assert.Contains(url, knownUrls,
                $"The manifest's \"{name}\" shortcut points at {url}, which is not a route this app serves. " +
                $"An installed PWA offers it in the jump list and it lands on the not-found page. Known routes: " +
                $"{string.Join(", ", knownUrls.OrderBy(u => u, StringComparer.Ordinal))}");
        }

        Assert.IsTrue(checkedAny, "The shortcuts array is empty, so this test asserted nothing.");
    }

    /// <summary>
    /// Every route of the app's own pages, since <see cref="PageUrls"/> holds the site's too, plus the <c>/settings/{Section}</c> urls that
    /// <c>SettingsPage</c>'s optional route segment serves - which is where the profile, account, two-factor and
    /// session screens actually live.
    /// </summary>
    private static HashSet<string> KnownPageUrls()
    {
        var urls = new[] { typeof(Client.Core.Components.Routes).Assembly, typeof(Client.Web.Program).Assembly }
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(page => page.GetCustomAttributes<RouteAttribute>())
            .Select(route => route.Template)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var section in typeof(PageUrls.SettingsSections).GetFields(BindingFlags.Public | BindingFlags.Static)
                                                                 .Where(field => field.FieldType == typeof(string)))
        {
            urls.Add($"{PageUrls.Settings}/{(string)section.GetValue(null)!}");
        }

        return urls;
    }

    private static string ReadProjectFile(string relativePath)
    {
        var path = Path.Combine(GetSolutionRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));

        Assert.IsTrue(File.Exists(path), $"{relativePath} does not exist. If the file moved, point this test at its new home rather than deleting the assertion.");

        return File.ReadAllText(path);
    }

    /// <summary>The folder that holds the solution and its <c>src</c> folder, above the test binaries.</summary>
    private static string GetSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null &&
               (Directory.Exists(Path.Combine(directory.FullName, "src")) is false ||
                Directory.EnumerateFiles(directory.FullName, "*.sln*").Any() is false))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            Assert.Inconclusive("No solution file with a src folder above the test binaries, so there is no manifest to read.");
            return default!;
        }

        return directory.FullName;
    }
}
