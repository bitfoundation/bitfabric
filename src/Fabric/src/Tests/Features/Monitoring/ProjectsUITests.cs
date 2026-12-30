namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// The projects page and a project's page need sign-in (bitfabric-internal/specs/monitoring.md, The projects page): someone
/// signed out, such as one opening an alert's link, is asked to sign in on the page they opened, which they come back to.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class ProjectsUITests : AppPageTest
{
    [TestMethod]
    public async Task ASignedOutVisitor_Should_BeAskedToSignIn()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        foreach (var page in new[] { PageUrls.Projects, $"{PageUrls.Projects}/{Guid.NewGuid()}" })
        {
            await Page.GotoAsync(new Uri(server.WebAppAddress, page).ToString());

            await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = AppStrings.NotAuthorizedSignedOutTitle })).ToBeVisibleAsync();
            await Expect(Page).ToHaveURLAsync(new Regex($"{Regex.Escape(page)}$"));
        }
    }
}
