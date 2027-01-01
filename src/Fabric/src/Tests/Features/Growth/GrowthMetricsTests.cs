using Bit.Fabric.LandingPage.Client.Components.Pages;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Compare;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;
using Bit.Fabric.LandingPage.Client.Infrastructure.Services;
using Bit.Fabric.Server.Api.Features.Growth;
using Bunit;

namespace Bit.Fabric.Tests.Features.Growth;

/// <summary>
/// The business numbers the server and the pages report as metrics (bitfabric-internal/specs/growth.md, Business metrics):
/// counted where they happen, and with tags of a fixed set of values only, never anything of a person or a project.
/// </summary>
[TestClass]
public class GrowthMetricsTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod, DoNotParallelize]
    public async Task SigningUpAndIn_Should_BeCounted_WithNothingOfThePerson()
    {
        using var recorder = new MetricRecorder("account.sign_ups", "account.sign_ins");

        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        var email = await TestUsers.SignUp(server, TestContext.CancellationToken);
        await using var client = server.CreateAppClient();
        await client.AuthManager.SignIn(new() { Email = email, Password = TestUsers.Password }, TestContext.CancellationToken);

        Assert.AreEqual(1, recorder.Count("account.sign_ups"), "The one account made.");
        Assert.AreEqual(1, recorder.Count("account.sign_ups", ("account.sign_up.via", GrowthMetrics.ViaForm)), "The sign up page's account.");
        Assert.AreEqual(2, recorder.Count("account.sign_ins"), "Confirming the email signs in, then the password does.");
        Assert.AreEqual(1, recorder.Count("account.sign_ins", ("account.sign_in.method", "email"), ("account.sign_in.two_factor", false)), "The sign-in that confirming the email makes.");
        Assert.AreEqual(1, recorder.Count("account.sign_ins", ("account.sign_in.method", "password"), ("account.sign_in.two_factor", false)), "The sign-in with the password.");

        // None carries an address, a name or an id.
        var localPart = email.Split('@')[0];
        foreach (var tag in recorder.AllTags)
        {
            Assert.DoesNotContain("@", tag);
            Assert.DoesNotContain(localPart, tag);
        }
    }

    /// <summary>A visitor's copy of the line is counted in the browser, by the command and the computer only.</summary>
    [TestMethod, TestCategory("UITest"), Retry(2), DoNotParallelize]
    public async Task CopyingTheLine_Should_BeCounted_WithoutTheProjectsName()
    {
        using var recorder = new MetricRecorder("site.lines_copied");

        await using var server = new LandingTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var state = new NewProjectState();
        state.Restore(key => key is "name" ? "Bluebird" : null);
        state.PickComputer(NewProjectComputer.Linux);

        var cut = ctx.Render<CascadingValue<NewProjectState>>(parameters => parameters
            .Add(p => p.Value, state)
            .AddChildContent<NewProjectLineSteps>(line => line.Add(p => p.Arguments, "new Bluebird --yes").Add(p => p.Name, "Bluebird")));

        ctx.JSInterop.Setup<bool>("BitBlazorUI.Extras.copyToClipboard", _ => true).SetResult(true);
        cut.WaitForElement(".np-line-copy button").Click();

        cut.WaitForAssertion(() => Assert.AreEqual(1, recorder.Count("site.lines_copied", ("site.line.command", "new"), ("site.line.computer", "linux"))));
        Assert.AreEqual(1, recorder.Count("site.lines_copied"), "The one copy.");
        foreach (var tag in recorder.AllTags)
        {
            Assert.DoesNotContain("Bluebird", tag);
        }
    }

    [TestMethod, TestCategory("FastTest")]
    [DataRow(null, "production")]
    [DataRow("Production", "production")]
    [DataRow(" test ", "test")]
    [DataRow("Staging", "staging")]
    [DataRow("Acme EU-West", "other")]
    public void AnEnvironment_Should_BeOneOfFourValues_NotTheTeamsOwnName(string? environment, string expected)
    {
        Assert.AreEqual(expected, GrowthMetrics.EnvironmentOf(environment));
    }

    [TestMethod, TestCategory("FastTest")]
    [DataRow("DomainAndCertificate", "domain_and_certificate")]
    [DataRow("WebAuthn", "web_authn")]
    [DataRow("Sms", "sms")]
    [DataRow("ApprovalWithdrawn", "approval_withdrawn")]
    public void AValue_Should_BeWrittenTheWayOpenTelemetryWritesValues(string value, string expected)
    {
        Assert.AreEqual(expected, GrowthMetrics.SnakeCase(value));
    }

    [TestMethod, TestCategory("FastTest")]
    [DataRow("new Bluebird --yes", "new")]
    [DataRow("setup https://github.com/acme/Bluebird --yes", "setup")]
    [DataRow("Bluebird", "other")]
    public void ALinesCommand_Should_BeKept_WithoutItsProject(string arguments, string expected)
    {
        Assert.AreEqual(expected, LandingMetrics.CommandOf(arguments));
    }

    [TestMethod, TestCategory("FastTest")]
    [DataRow(typeof(HomePage), "/", "/")]
    [DataRow(typeof(PricingPage), "/Pricing/", "/pricing")]
    [DataRow(typeof(ComparePage), "/compare/lovable", "/compare/lovable")]
    [DataRow(typeof(ReleasesPage), "/releases", "/releases")]
    [DataRow(typeof(ReleasesPage), "/releases/11.0.0", "/releases/{Version}")]
    [DataRow(typeof(MissingPage), "/someone@example.com", "/{*path:nonfile}")]
    public void APage_Should_BeCountedByItsRoute_WithNothingTypedIntoItsAddress(Type page, string path, string expected)
    {
        Assert.AreEqual(expected, LandingMetrics.RouteOf(page, path));
    }

    [TestMethod, TestCategory("FastTest")]
    [DataRow(false, false, "server")]
    [DataRow(false, true, "webassembly")]
    [DataRow(true, false, "hybrid")]
    public void ASession_Should_BeToldApartByWhereItRuns(bool isBlazorHybrid, bool isBrowser, string expected)
    {
        Assert.AreEqual(expected, SiteMetrics.RenderModeOf(isBlazorHybrid, isBrowser));
    }
}
