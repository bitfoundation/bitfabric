using System.Xml.Linq;

namespace Boilerplate.Tests.Features.Culture;

[TestClass]
public class TranslationsMatchTheirNeutralFileTests
{
    /// <summary>
    /// A composite-format placeholder: <c>{0}</c>, and the alignment and format forms <c>{0,-10}</c> / <c>{0:N2}</c>. Only the
    /// index matters: a language may reorder them.
    /// </summary>
    private static readonly Regex placeholderRegex = new(@"\{(\d+)(?:,-?\d+)?(?::[^}]*)?\}", RegexOptions.Compiled);

    /// <summary>
    /// Every language of <c>Bit.ResxTranslator.json</c> has every text of its neutral file, with the same placeholders, and
    /// none blank. A deployment translates nothing, and none of it is a compile error: a missing key shows that language's
    /// users English in the middle of a translated screen, a placeholder too many reads as a literal brace or throws on
    /// that page in that language only, and a blank value is a label that isn't there. Every resource family under
    /// <c>src</c> is covered, the ones a customer adds included.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void TranslationsMatchTheirNeutralFile()
    {
        var families = ResourceFamilies().ToArray();
        Assert.Contains(family => Path.GetFileName(family.NeutralFile) is "AppStrings.resx", families, "AppStrings.resx wasn't found, so this test checks nothing.");

        var languages = Languages();
        List<string> failures = [];

        foreach (var (neutralFile, localeFiles) in families)
        {
            var neutral = ValuesOf(neutralFile);
            Assert.IsGreaterThan(0, neutral.Count, $"{Path.GetFileName(neutralFile)} parsed to no keys: the parser, not the resource, is broken.");

            foreach (var (key, values) in neutral)
            {
                failures.AddRange(values.Where(string.IsNullOrWhiteSpace).Select(_ => $"{Path.GetFileName(neutralFile)} :: {key} is blank"));
            }

            failures.AddRange(languages.Select(language => Path.ChangeExtension(neutralFile, $".{language}.resx"))
                .Except(localeFiles, StringComparer.OrdinalIgnoreCase).Select(file => $"{Path.GetFileName(file)} is missing"));

            foreach (var localeFile in localeFiles)
            {
                var locale = ValuesOf(localeFile);
                var name = Path.GetFileName(localeFile);

                failures.AddRange(neutral.Keys.Except(locale.Keys).Order().Select(key => $"{name} misses {key}"));
                failures.AddRange(locale.Keys.Except(neutral.Keys).Order().Select(key => $"{name} declares {key}, which its neutral file doesn't"));

                foreach (var (key, localeValues) in locale)
                {
                    failures.AddRange(localeValues.Where(string.IsNullOrWhiteSpace).Select(_ => $"{name} :: {key} is blank"));

                    if (neutral.TryGetValue(key, out var neutralValues) is false)
                        continue;

                    // A key whose value a template condition picks carries one value per branch, and the branches line up.
                    if (neutralValues.Count != localeValues.Count)
                    {
                        failures.Add($"{name} :: {key} carries {localeValues.Count} value branch(es) where its neutral file carries {neutralValues.Count}");
                        continue;
                    }

                    for (var i = 0; i < neutralValues.Count; i++)
                    {
                        var expected = PlaceholderIndexes(neutralValues[i]);
                        var actual = PlaceholderIndexes(localeValues[i]);

                        if (expected.SetEquals(actual) is false)
                        {
                            failures.Add($"{name} :: {key} uses {{{string.Join(",", actual.Order())}}} where its neutral value uses {{{string.Join(",", expected.Order())}}}: \"{localeValues[i]}\"");
                        }
                    }
                }
            }
        }

        Assert.IsEmpty(failures, $"Translations that no longer match their neutral file:{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
    }

    /// <summary>
    /// The languages the app is translated into: none for a build in English alone.
    /// </summary>
    private static string[] Languages()
    {
        if (CultureInfoManager.InvariantGlobalization)
            return [];

        using var translatorConfig = JsonDocument.Parse(File.ReadAllText(Path.Combine(SupportedCulturesInMainActivityTests.FindRepositoryRoot(), "Bit.ResxTranslator.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });

        return [.. translatorConfig.RootElement.GetProperty("SupportedLanguages").EnumerateArray().Select(language => language.GetString()!)];
    }

    /// <summary>
    /// Each neutral <c>.resx</c> under <c>src</c> with the translations next to it (<c>AppStrings.resx</c> and
    /// <c>AppStrings.fa.resx</c>, ...), found on disk so a new family or language is covered the day it is added.
    /// </summary>
    private static IEnumerable<(string NeutralFile, string[] LocaleFiles)> ResourceFamilies()
    {
        var src = FindSrcDirectory();

        foreach (var neutralFile in Directory.EnumerateFiles(src, "*.resx", SearchOption.AllDirectories)
                     .Where(file => Path.GetRelativePath(src, file).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "bin" or "obj" or "node_modules") is false)
                     .Where(file => Path.GetFileNameWithoutExtension(file).Contains('.') is false))
        {
            var stem = Path.GetFileNameWithoutExtension(neutralFile);

            yield return (neutralFile, Directory.GetFiles(Path.GetDirectoryName(neutralFile)!, $"{stem}.*.resx").Order().ToArray());
        }
    }

    /// <summary>
    /// Key to its values, in document order: normally one, one per branch where a template condition picks the value. The
    /// ResX schema's own example entries sit inside an XML comment, which the reader skips.
    /// </summary>
    private static Dictionary<string, IReadOnlyList<string>> ValuesOf(string file) =>
        XDocument.Load(file).Root!.Elements("data")
            .Where(data => data.Attribute("mimetype") is null && data.Attribute("type") is null)
            .ToDictionary(data => data.Attribute("name")!.Value, data => (IReadOnlyList<string>)data.Elements("value").Select(value => value.Value).ToArray());

    private static HashSet<int> PlaceholderIndexes(string value) => placeholderRegex.Matches(value).Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).ToHashSet();

    private static string FindSrcDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "Shared", "Resources")) && Directory.Exists(Path.Combine(directory.FullName, "Server")))
                return directory.FullName;
        }

        Assert.Inconclusive($"No src directory with Shared/Resources was found above {AppContext.BaseDirectory}.");
        return default!;
    }
}
