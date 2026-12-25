//+:cnd:noEmit
using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The not-authorized page as a signed-in user without permission gets it, on a Workbench that refuses the demo user the dashboard, as no demo user is refused anything otherwise.</summary>
[TestClass, TestCategory("UITest")]
public class ForbiddenUITests : AppViewPageTest
{
    private static readonly Lazy<Task<WorkbenchTestServer>> server = new(StartServer);

    //#if (multitenant == true)
    private static string ForbiddenTitle => string.Format(CultureInfo.CurrentCulture, AppStrings.NotAuthorizedOtherTenantTitle, WorkbenchStrings.DemoTenantWillow);
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    private static string ForbiddenTitle => AppStrings.NotAuthorizedAccessTitle;
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    private ILocator Forbidden => View().GetByRole(AriaRole.Heading, new() { Name = ForbiddenTitle, Exact = true });

    private ILocator Figures => View().GetByRole(AriaRole.Heading, new() { Name = AppStrings.DashboardRevenueByMonth, Exact = true });

    protected override Task<WorkbenchTestServer> ServerToTest => server.Value;

    private static Task<WorkbenchTestServer> StartServer()
    {
        return new WorkbenchTestServer().Start(services => services.AddAuthorizationCore(options =>
        {
            options.AddPolicy(AppFeatures.AdminPanel.Dashboard_View, policy => policy.RequireAssertion(context => context.User.IsInRole(AppRoles.Members) is false));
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
