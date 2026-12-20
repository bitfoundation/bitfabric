using System.Net;
using Bit.Fabric.LandingPage.Client.Infrastructure;

namespace Bit.Fabric.Tests.Features.Home;

public partial class HomePageSeoTests
{
    /// <summary>
    /// A customer's AI reads LICENSE.md and the site side by side, and found them saying two things once
    /// (bitfabric-internal/specs/product.md, Decisions, 2026-11-29). What a project is, on /pricing, and what happens if bit
    /// Fabric stops issuing licenses, on /terms, are read out of LICENSE.md, so the pages and the license only have to agree:
    /// either can be reworded, as long as the other follows.
    /// </summary>
    [TestMethod]
    public async Task ThePricingAndTermsPages_Should_SayWhatLicenseMdSays()
    {
        var license = Regex.Replace(LicenseMd(), @"\s+", " ");

        var projectDefinition = Regex.Match(license, @"2\. (A project is .*?needs a license of its own\.)");
        var ifLicensingStops = Regex.Match(license, @"5\. (If, for .*?without a license)");
        Assert.IsTrue(projectDefinition.Success, "LICENSE.md no longer defines a project in its clause 2.");
        Assert.IsTrue(ifLicensingStops.Success, "LICENSE.md no longer says in its clause 5 what happens if bit Fabric stops issuing licenses.");

        await using var server = await StartPrerenderingServer();

        var pricing = Regex.Replace(WebUtility.HtmlDecode(WithoutScripts(await GetPage(server, Googlebot, $"/en-US{LandingRoutes.Pricing}"))), @"\s+", " ");
        Assert.Contains(projectDefinition.Groups[1].Value, pricing, "/pricing defines a project differently from LICENSE.md.");

        var terms = Regex.Replace(WebUtility.HtmlDecode(WithoutScripts(await GetPage(server, Googlebot, $"/en-US{LandingRoutes.Terms}"))), @"\s+", " ");
        Assert.Contains(ifLicensingStops.Groups[1].Value, terms, "/terms says something else than LICENSE.md of what happens if bit Fabric stops issuing licenses.");
    }

    /// <summary>The license of every project, LICENSE.md at the root of this repository.</summary>
    private static string LicenseMd()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var license = Path.Combine(folder.FullName, "LICENSE.md");
            if (File.Exists(license) && Directory.Exists(Path.Combine(folder.FullName, "src", "Cli")))
                return File.ReadAllText(license);
        }

        throw new FileNotFoundException("LICENSE.md isn't in a folder above the tests.");
    }
}
