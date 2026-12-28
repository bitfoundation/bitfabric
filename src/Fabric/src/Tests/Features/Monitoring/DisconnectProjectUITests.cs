using Bit.Fabric.Server.Api.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Tests.Features.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// Disconnecting an app in a real browser (bitfabric-internal/specs/monitoring.md, Connecting a project), with a stand-in
/// for the customer's app.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class DisconnectProjectUITests : AppPageTest
{
    private readonly FakeCustomerApp customerApp = new();

    [TestMethod]
    public async Task ADoubleClickOnDisconnect_Should_OnlyAsk()
    {
        await using var server = await StartServer(Context);
        var shop = await SignInWithAConnectedApp(server);
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.ProjectEnvironment(shop.ProjectId, shop.Id)}?tab=settings").ToString());
        await Page.WaitForBlazorInteractive();

        // As a hand does it: the page has already changed when the second click comes, which lands where the first did.
        var disconnect = (await Page.GetByRole(AriaRole.Button, new() { Name = "Disconnect", Exact = true }).BoundingBoxAsync())!;
        var confirm = Page.GetByRole(AriaRole.Button, new() { Name = "Yes, disconnect Customer app" });
        await Page.Mouse.ClickAsync(disconnect.X + 20, disconnect.Y + disconnect.Height / 2);
        await Expect(confirm).ToBeVisibleAsync();
        await Page.Mouse.ClickAsync(disconnect.X + 20, disconnect.Y + disconnect.Height / 2);

        // The keyboard's place is still that button, with the question next.
        await Page.Keyboard.PressAsync("Tab");
        await Expect(confirm).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(confirm).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Disconnect", Exact = true })).ToBeEnabledAsync(new() { Timeout = 5_000 });
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Disconnect", Exact = true })).ToBeFocusedAsync();
    }

    private async Task<AppTestServer> StartServer(IBrowserContext? browser = null)
    {
        var server = new AppTestServer(browser);
        await server.Build(configureTestServices: services => services.AddHttpClient(MonitoringHttp.ClientName).AddHttpMessageHandler(() => new FakeCustomerApp.Handler(customerApp)))
                    .Start(TestContext.CancellationToken);
        return server;
    }

    /// <summary>
    /// A new user in a new team, signed in in the browser, whose session enters the team used last. The team, and the app it
    /// has connected, are made over a server of their own, since an AppClient needs one no browser drives.
    /// </summary>
    private async Task<MonitoringDto> SignInWithAConnectedApp(AppTestServer server)
    {
        await using var preparing = await StartServer();
        await using var client = preparing.CreateAppClient();
        var email = await TestUsers.SignUp(preparing, TestContext.CancellationToken);
        await client.AuthManager.SignIn(new() { Email = email, Password = TestUsers.Password }, TestContext.CancellationToken);
        var team = await client.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}"[..20], Title = "Test team" }, TestContext.CancellationToken);
        Assert.IsTrue(await client.AuthManager.SwitchTenant(team.Id, TestContext.CancellationToken));

        var monitorings = client.GetController<IMonitoringsController>();
        var start = await monitorings.StartConnect(new() { Address = "customer.example" }, TestContext.CancellationToken);
        var authorize = QueryHelpers.ParseQuery(new Uri(start.AuthorizeUrl!).Query);
        customerApp.Challenge = authorize["code_challenge"];
        var connected = await monitorings.CompleteConnect(new() { State = authorize["state"], Code = "approved", Iss = customerApp.Server }, TestContext.CancellationToken);

        await new TestUser(default, email, TestUsers.Password).SignIn(Page, server);

        return connected;
    }
}
