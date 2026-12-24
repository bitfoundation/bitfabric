using Boilerplate.Tests.Features.Identity;
using Boilerplate.Shared.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>
/// A public page is prerendered, and cached, as a visitor's, with the profile of the host's tenant. A member of that tenant
/// who opens it sees the same profile, so their app doesn't ask the api for it again.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class AMembersAppKeepsTheProfileOfAVisitorsPageTests : AppPageTest
{
    [TestMethod]
    public async Task AMembersAppKeepsTheProfileOfAVisitorsPage()
    {
        var profileCalls = 0;
        var memberCalls = 0;

        await using var server = new AppTestServer(Context);
        await server.Build(
            configureTestWebAppServices: services =>
            {
                var original = services.Single(service => service.ServiceType == typeof(ITenantController));
                services.Remove(original);
                services.AddTransient(sp =>
                {
                    var real = (ITenantController)ActivatorUtilities.CreateInstance(sp, original.ImplementationType!);
                    var tenantController = A.Fake<ITenantController>(options => options.Wrapping(real));

                    A.CallTo(() => tenantController.GetProfile(A<CancellationToken>._)).ReturnsLazily((CancellationToken token) =>
                    {
                        Interlocked.Increment(ref profileCalls);
                        return real.GetProfile(token);
                    });
                    A.CallTo(() => tenantController.GetCurrentTenant(A<CancellationToken>._)).ReturnsLazily(async (CancellationToken token) =>
                    {
                        var tenant = await real.GetCurrentTenant(token);
                        Interlocked.Increment(ref memberCalls);
                        return tenant;
                    });

                    return tenantController;
                });
            },
            configureTestConfiguration: configuration =>
            {
                configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
                configuration["WebAppRender:PrerenderEnabled"] = "true";
            }).Start(TestContext.CancellationToken);

        // The seeded test account is a member of the tenant an unknown host belongs to.
        await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(Page, server);

        (profileCalls, memberCalls) = (0, 0);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Terms).ToString());
        await Page.WaitForBlazorInteractive();

        // The app asks for the member's tenant right as it would for its profile.
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (Volatile.Read(ref memberCalls) is 0 && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(50, TestContext.CancellationToken);
        }

        Assert.AreNotEqual(0, memberCalls, "The app never learned who is signed in.");
        Assert.AreEqual(1, profileCalls, "The page read the profile once, and the member's app read it again.");
    }
}
