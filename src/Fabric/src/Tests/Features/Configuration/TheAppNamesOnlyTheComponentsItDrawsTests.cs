namespace Bit.Fabric.Tests.Features.Configuration;

/// <summary>
/// Publishing keeps the styles and the code of every bit BlazorUI component the app names, so <c>AppBitParams</c> sets
/// the defaults of those a page draws alone. The others' are in the Workbench's <c>WorkbenchComponentLooks</c>.
/// </summary>
[TestClass, TestCategory("FastTest")]
public class TheAppNamesOnlyTheComponentsItDrawsTests
{
    // Drawn without their name in the app's code: BitLoading's defaults are every loader's, BitMessageBoxService shows the
    // message box, and the AI chat writes its answers in the markdown viewer.
    private static readonly string[] drawnByTheLibrary = ["BitLoading", "BitMessageBox", "BitMarkdownViewer"];

    [TestMethod]
    public void EveryComponentWithDefaults_Should_BeDrawnByTheApp()
    {
        var client = Path.Combine(FindSrcDirectory(), "Client");
        var sources = Directory.EnumerateFiles(client, "*.*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".razor" or ".cs")
            .Where(file => Path.GetRelativePath(client, file).Split(Path.DirectorySeparatorChar).Any(folder => folder is "obj" or "bin") is false)
            .ToLookup(file => file.EndsWith("AppBitParams.razor.cs", StringComparison.Ordinal), File.ReadAllText);

        var named = sources[true].SelectMany(source => Regex.Matches(source, @"\bnew (Bit\w+)Params\b").Select(match => match.Groups[1].Value))
            .Where(name => name.StartsWith("BitAi", StringComparison.Ordinal) is false)
            .Except(["BitDeferred", .. drawnByTheLibrary])
            .ToArray();

        Assert.Contains("BitOtpInput", named, "No defaults were read: the test, not the app, is broken.");

        var app = string.Join('\n', sources[false]);
        var undrawn = named.Where(name => Regex.IsMatch(app, $@"\b{name}\b") is false).ToArray();

        Assert.IsEmpty(undrawn, $"No page draws these, so their defaults belong in WorkbenchComponentLooks: {string.Join(", ", undrawn)}");
    }

    private static string FindSrcDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Shared", "appsettings.json")) && Directory.Exists(Path.Combine(directory.FullName, "Server")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException($"No src directory was found above {AppContext.BaseDirectory}.");
    }
}
