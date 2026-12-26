namespace Boilerplate.Tests.Internal.Features.Template;

/// <summary>A new project's landing page shows samples, whose links have to be made its own. One that led to our demos would look right and take its visitors there.</summary>
[TestClass, TestCategory(TestCategories.Template)]
public class LandingSampleAddressTests
{
    private static readonly Regex ownAddress = new(@"bitfabric\.co|bitplatform|6450611349", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [TestMethod]
    public void TheLandingPageSamples_Should_NotLeadToOurOwnApps()
    {
        var pages = Path.Combine(TemplateTree.Root, "src", "LandingPage", "Boilerplate.LandingPage.Client", "Components", "Pages");

        // The gallery names the address its Lighthouse scores were measured at, and goes with the samples
        string[] files = [.. Directory.EnumerateFiles(pages, "*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".razor" or ".resx")
            .Where(file => Path.GetFileName(Path.GetDirectoryName(file)) is not "Gallery")];

        Assert.IsGreaterThan(50, files.Length, "The scan isn't reaching the samples.");
        Assert.IsEmpty(files.Where(file => ownAddress.IsMatch(File.ReadAllText(file))).Select(Path.GetFileName));
    }
}
