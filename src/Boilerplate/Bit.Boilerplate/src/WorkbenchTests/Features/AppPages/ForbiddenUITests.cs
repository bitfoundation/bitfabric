//+:cnd:noEmit
//#if (module == "Admin")
using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The not-authorized page as a signed-in user without permission gets it, on a Workbench that refuses the demo user the dashboard, as no demo user is refused anything otherwise.</summary>
[TestClass, TestCategory("UITest")]
public class ForbiddenUITests : AppViewPageTest
{
    private static readonly Lazy<Task<WorkbenchTestServer>> server = new(StartServer);

    private ILocator Forbidden => View().GetByRole(AriaRole.Heading, new() { Name = AppStrings.ForbiddenException, Exact = true });

    private ILocator Figures => View().GetByRole(AriaRole.Heading, new() { Name = AppStrings.DashboardRevenueByMonth, Exact = true });

    protected override Task<WorkbenchTestServer> ServerToTest => server.Value;

    private static Task<WorkbenchTestServer> StartServer()
    {
        return new WorkbenchTestServer().Start(services => services.AddAuthorizationCore(options =>
        {
            options.AddPolicy(AuthPolicies.PRIVILEGED_ACCESS, policy => policy.RequireAssertion(context => context.User.IsInRole(AppRoles.Members) is false));
            //#if (multitenant == true)
            options.AddPolicy(AuthPolicies.TENANT_SELECTED, policy => policy.RequireAssertion(context => context.User.IsInRole(AppRoles.Members) is false));
            //#endif
        }));
    }

    [ClassCleanup]
    public static async Task StopServer()
    {
        if (server.IsValueCreated)
        {
            await (await server.Value).DisposeAsync();
        }
    }

    [TestMethod]
    public async Task AUserWithoutPermission_Should_SeeWhoTheyAreAndNotThePageAndBeOfferedToSignInAsSomeoneElse()
    {
        await OpenWorkbench("dashboard", "?user=2");

        await Expect(Forbidden).ToBeVisibleAsync();
        await Expect(View().GetByText(AppStrings.YouAreSignedInAs)).ToContainTextAsync(WorkbenchDemoUsers.All[2].Email);
        await Expect(Figures).ToHaveCountAsync(0);

        await Press(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.SignInAsDifferentUser, Exact = true }));

        await Expect(View().GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText, Exact = true })).ToBeVisibleAsync();

        await OpenWorkbench("dashboard", "?user=1");

        await Expect(Figures).ToBeVisibleAsync();
        await Expect(Forbidden).ToHaveCountAsync(0);
    }
}
//#endif
