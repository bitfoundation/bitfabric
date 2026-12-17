using Bit.BevTools;
using Boilerplate.Tests.Features.Identity;

namespace Boilerplate.Tests.Features.Diagnostics;

/// <summary>
/// One process serves every user on Blazor Server, and BevTools shows whoever opens it the server side objects of their
/// circuit, so outside Development it opens there only for a user who holds DevTools_Use. An AppClient's services are a
/// scope of the web app's container, as a Blazor Server circuit's are.
/// </summary>
// DoNotParallelize: its server runs as Production, and the environment is one for the whole process.
[TestClass, DoNotParallelize]
public class BevToolsOnBlazorServerTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task BevToolsOnBlazorServer_Should_OpenOnlyForAUserWhoHoldsDevToolsUse()
    {
        await using var server = new AppTestServer { EnvironmentName = Environments.Production };
        await server.Build().Start(TestContext.CancellationToken);

        await using var member = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(member, TestContext.CancellationToken);
        var membersBevTools = member.Services.GetRequiredService<BevToolsLoader>();

        Assert.IsFalse(await membersBevTools.OpenAsync(), "A member without DevTools_Use opened BevTools, which shows them the server side objects of their circuit.");
        Assert.IsFalse(membersBevTools.IsActive, "BevTools runs in the circuit of a member it refused.");
        Assert.IsFalse(string.IsNullOrEmpty(membersBevTools.Problem), "The member isn't told why BevTools didn't open, which AppDevTools shows in a snack bar.");

        await using var admin = server.CreateAppClient();
        var (_, adminId) = await TestAccountUtils.CreateAndSignIn(admin, TestContext.CancellationToken);
        await using var globalAdmin = await TestAccountUtils.MakeGlobalAdmin(admin, adminId, TestContext.CancellationToken);

        Assert.IsTrue(await admin.Services.GetRequiredService<BevToolsLoader>().IsAuthorizedAsync(), "A global admin, who holds DevTools_Use, can't open BevTools on Blazor Server.");
    }
}
