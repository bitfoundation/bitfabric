using System.Xml.Linq;

namespace Boilerplate.Tests.Internal.Features.Template;

[TestClass, TestCategory(TestCategories.TemplateServer)]
public class SiteMapIndexTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The sitemap index is built from a <c>List&lt;string&gt;</c> rather than from one xml literal with template
    /// directives inside it, because a directive is line based: the engine would strip it from a generated project, but
    /// in this repo's own tree - where no engine runs - those lines are ordinary string content and would be served as
    /// character data inside <c>&lt;sitemapindex&gt;</c>, which the sitemaps.org schema does not allow. This test is
    /// therefore only ever red in the template's own tree, which is exactly where that mistake can be made.
    /// </summary>
    [TestMethod]
    public async Task SiteMapIndex_Should_ContainNoTemplateDirectives()
    {
        await using var server = new AppTestServer();

        await server.Build().Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        var httpClient = client.HttpClient;

        var siteMapIndex = await httpClient.GetStringAsync("sitemap_index.xml", TestContext.CancellationToken);

        // Non-vacuity first: the document has to actually list the sitemap, or the assertions below prove nothing.
        Assert.Contains($"<loc>{new Uri(server.WebAppAddress, "sitemap.xml")}</loc>", siteMapIndex);

        //-:cnd:noEmit
        // Conditional processing is off for these two lines. The template engine scans for the text
        // "#if" without regard for C# string literals, and with no condition after it the expression
        // parser throws and aborts the whole `dotnet new` run - and TemplateConfigurationTests holds every
        // file of the tree to that, this one included. Do not remove the markers.
        Assert.DoesNotContain("#if", siteMapIndex);
        Assert.DoesNotContain("#endif", siteMapIndex);
        //+:cnd:noEmit

        var strayText = XDocument.Parse(siteMapIndex).Root!.Nodes()
            .OfType<XText>()
            .Select(text => text.Value.Trim())
            .Where(text => string.IsNullOrWhiteSpace(text) is false)
            .ToArray();

        Assert.IsEmpty(strayText, $"<sitemapindex> may only contain <sitemap> elements, but it also carries: {string.Join(" | ", strayText)}");
    }
}
