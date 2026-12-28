using System.Reflection;
using Bit.Fabric.Shared.Features.Diagnostic;
using Bit.Fabric.Shared.Features.PushNotification;
using Bit.Fabric.Shared.Infrastructure.Services;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace Bit.Fabric.Tests.Features.PushNotification;

/// <summary>Where a tap on what the api sends leads: a page of the app, not one of the site's.</summary>
[TestClass]
public class NotificationsLeadToPagesOfTheAppTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task EveryPushAndTestMessage_Should_LeadToAPageOfTheApp()
    {
        var cancellationToken = TestContext.CancellationToken;
        var pushSender = new FakePushSender();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: pushSender.ReplaceIn).Start(cancellationToken);

        Dictionary<string, string?> ledTo = [];

        await using var client = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        var deviceId = $"push-test-{Guid.NewGuid():N}";
        var pushes = client.GetController<IPushNotificationController>();
        await pushes.Subscribe(new() { DeviceId = deviceId, Platform = "fcmV1", PushChannel = deviceId }, cancellationToken);

        await client.GetController<IUserController>().SetNotificationEnabled(true, cancellationToken);
        ledTo["UserController's welcome push"] = await NextPage(1);

        await pushes.TestPushNotificationSetup(new() { DeviceId = deviceId, Platform = "fcmV1", PushChannel = deviceId }, cancellationToken);
        ledTo["PushNotificationController's welcome push"] = await NextPage(2);

        Assert.IsTrue(await client.GetController<IDiagnosticController>().SendTestPushNotification(deviceId, cancellationToken));
        ledTo["the diagnostic page's test push"] = await NextPage(3);

        await using var tab = new HubConnectionBuilder().WithUrl(new Uri(server.ApiAppAddress, "app-hub"), options => options.Transports = HttpTransportType.WebSockets).Build();
        tab.On<string, Dictionary<string, string?>?, bool>(SharedAppMessages.SHOW_MESSAGE, (_, data) =>
        {
            ledTo["the diagnostic page's test message"] = data?["pageUrl"];
            return true;
        });
        await tab.StartAsync(cancellationToken);
        await client.GetController<IDiagnosticController>().PerformDiagnostic(tab.ConnectionId, null, cancellationToken).ToArrayAsync(cancellationToken);

        var routes = AppRoutes();

        Assert.HasCount(4, ledTo);
        Assert.AreEqual("", string.Join(", ", ledTo.Where(sent => routes.Contains(sent.Value!) is false).Select(sent => $"{sent.Key} leads to {sent.Value}")), "The app has no such page.");

        async Task<string?> NextPage(int count)
        {
            await pushSender.WaitForPush(_ => pushSender.Sent.Count(push => push.PushChannel == deviceId) >= count, cancellationToken);

            return $"{pushSender.Sent.Where(push => push.PushChannel == deviceId).Last().Payload.Parameters["pageUrl"]}".Split('?')[0];
        }
    }

    /// <summary>The routes of the app's own pages that need no value, an optional one left out.</summary>
    private static HashSet<string> AppRoutes() => [.. new[] { typeof(Client.Core.Components.Routes).Assembly, typeof(Client.Web.Program).Assembly }
        .SelectMany(assembly => assembly.GetTypes())
        .SelectMany(page => page.GetCustomAttributes<Microsoft.AspNetCore.Components.RouteAttribute>())
        .Select(route => Regex.Replace(route.Template, @"/\{\w+\?\}$", ""))
        .Where(template => template.Contains('{') is false)];
}
