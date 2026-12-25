using Bunit;
using Bit.BevTools;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Tests.Features.Identity;
using Boilerplate.Client.Core.Components.Layout.Diagnostic;

namespace Boilerplate.Tests.Features.Diagnostics;

/// <summary>
/// One process serves every user on Blazor Server, and BevTools shows whoever opens it the server side objects of their
/// circuit, so outside Development it opens there only for a user who holds DevTools_Use.
/// </summary>
// DoNotParallelize: its server runs as Production, and the environment is one for the whole process.
[TestClass, DoNotParallelize]
public class BevToolsOnBlazorServerTests
{
    private static readonly TimeSpan timeout = TimeSpan.FromSeconds(10);

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task BevToolsOnBlazorServer_Should_OpenOnlyForAUserWhoHoldsDevToolsUse()
    {
        await using var server = new AppTestServer { EnvironmentName = Environments.Production };
        await server.Build().Start(TestContext.CancellationToken);

        await using var member = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(member, TestContext.CancellationToken);

        await using (var ctx = server.CreateBunitContext())
        {
            TaskCompletionSource refused = new();
            var pubSubService = ctx.Services.GetRequiredService<PubSubService>();
            pubSubService.Subscribe(ClientAppMessages.SHOW_SNACK, async _ => refused.TrySetResult());

            var devTools = await OpenDevTools(ctx, member);

            await refused.Task.WaitAsync(timeout, TestContext.CancellationToken);
            Assert.IsEmpty(devTools.FindComponents<BevToolsPanel>(), "A member without DevTools_Use opened BevTools, which shows them the server side objects of their circuit.");
        }

        await using var admin = server.CreateAppClient();
        var (_, adminId) = await TestAccountUtils.CreateAndSignIn(admin, TestContext.CancellationToken);
        await using var globalAdmin = await TestAccountUtils.MakeGlobalAdmin(admin, adminId, TestContext.CancellationToken);

        await using (var ctx = server.CreateBunitContext())
        {
            var devTools = await OpenDevTools(ctx, admin);

            await devTools.WaitForAssertionAsync(() => Assert.HasCount(1, devTools.FindComponents<BevToolsPanel>(), "A global admin, who holds DevTools_Use, can't open BevTools on Blazor Server."), timeout);
        }
    }

    private static async Task<IRenderedComponent<AppDevTools>> OpenDevTools(BunitContext ctx, AppClient client)
    {
        var user = await client.Services.GetRequiredService<AuthenticationStateProvider>().GetAuthenticationStateAsync();
        var devTools = ctx.Render<AppDevTools>(parameters => parameters.AddCascadingValue(Task.FromResult(user)));

        ctx.Services.GetRequiredService<PubSubService>().Publish(ClientAppMessages.SHOW_DEV_TOOLS);

        return devTools;
    }
}
