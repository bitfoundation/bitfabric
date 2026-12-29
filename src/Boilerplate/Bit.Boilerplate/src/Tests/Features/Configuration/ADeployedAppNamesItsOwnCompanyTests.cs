using System.Net;
using System.Text.RegularExpressions;
using Boilerplate.Server.Api;

namespace Boilerplate.Tests.Features.Configuration;

// DoNotParallelize: its servers run as Production, and the environment is one for the whole process.
[TestClass, DoNotParallelize]
public partial class ADeployedAppNamesItsOwnCompanyTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The privacy notice of a deployed app names the company that runs it, never the one behind the project's template, and
    /// says for how long the activity log is kept.
    /// </summary>
    [TestMethod]
    public async Task TheTermsPageNamesTheConfiguredCompany()
    {
        await using var server = new AppTestServer { EnvironmentName = Environments.Production };
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true")
            .Start(TestContext.CancellationToken);

        using var httpClient = new HttpClient { BaseAddress = server.WebAppAddress };
        var page = await httpClient.GetStringAsync(PageUrls.Terms, TestContext.CancellationToken);
        var text = WhiteSpace().Replace(WebUtility.HtmlDecode(Tag().Replace(page, "")), " ");

        Assert.Contains("The controller of the personal data described here is Test company, 1 Test street, reachable at company@example.com or +1 555 010 0101.", text);
        Assert.Contains("tel:+15550100101", WebUtility.HtmlDecode(page));
        Assert.DoesNotContain("bitplatform.dev", page);

        var auditRetention = server.ApiApp.Services.GetRequiredService<ServerApiSettings>().AuditRetention;
        Assert.MatchesRegex($"Your activity in the app.*?deleted after {auditRetention.TotalDays:0} days", text);
    }

    [TestMethod]
    [DataRow("Company:LegalName", "Your company", "The Company is still the sample one")]
    [DataRow("Company:Email", "you@example.com", "The Company is still the sample one")]
    [DataRow("Company:LegalName", "", "LegalName")]
    [DataRow("Email:DefaultFromEmail", "", "DefaultFromEmail")]
    public async Task TheServerDoesNotStartWithoutTheProjectsOwnDetails(string setting, string value, string message)
    {
        await using var server = new AppTestServer { EnvironmentName = Environments.Production };

        var exception = await Assert.ThrowsAsync<Exception>(async () => await server
            .Build(configureTestConfiguration: configuration => configuration[setting] = value)
            .Start(TestContext.CancellationToken));

        Assert.Contains(message, exception.ToString());
    }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
