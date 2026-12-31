using Bit.Fabric.Shared.Features.Identity;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.PushNotification;
using Bit.Fabric.Shared.Infrastructure.Dtos;
using Bit.Fabric.Shared.Infrastructure.Services;
using Bit.Fabric.Tests.Features.Chatbot;
using Bit.Fabric.Tests.Features.Identity;
using Microsoft.AspNetCore.SignalR.Client;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>A device gets project alerts only while its owner is signed in on it (bitfabric-internal/specs/monitoring.md, Alerts).</summary>
public partial class ProjectMonitoringTests
{
    [TestMethod]
    [DataRow(true, DisplayName = "The phone gets the alerts")]
    [DataRow(false, DisplayName = "The phone's owner gets no pushes")]
    public async Task ANewPassword_Should_SayThatTheOtherDevicesAlertsWaitForASignIn(bool getsAlerts)
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var laptop = await SignInWithATeamOfTheirOwn(server);
        var environment = await Connect(laptop.GetController<IMonitoringsController>(), customerApp, "customer.example");
        var email = (await laptop.GetController<IUserController>().GetCurrentUser(TestContext.CancellationToken)).Email!;

        await using var phone = server.CreateAppClient();
        await phone.AuthManager.SignIn(new() { Email = email, Password = TestUsers.Password }, TestContext.CancellationToken);
        await phone.GetController<IUserController>().UpdateSession(new() { NotificationStatus = UserSessionNotificationStatus.Allowed, PlatformType = AppPlatformType.Android }, TestContext.CancellationToken);
        var deviceId = Guid.NewGuid().ToString();
        await phone.GetController<IPushNotificationController>().Subscribe(new() { DeviceId = deviceId, Platform = "fcmV1", PushChannel = deviceId }, TestContext.CancellationToken);

        var incidents = laptop.GetController<IProjectIncidentsController>();
        if (getsAlerts is false)
        {
            var settings = await incidents.GetAlertSettings(environment.Id, TestContext.CancellationToken);
            settings.Routes = [.. settings.Routes.Where(route => route.Channel is not ProjectAlertChannel.Push)];
            await incidents.SaveAlertSettings(settings, TestContext.CancellationToken);
        }

        Assert.AreEqual(getsAlerts, await PushReachesADevice(), "The control: a signed-in phone gets the alert.");

        System.Collections.Concurrent.ConcurrentQueue<string> messages = [];
        await using var tab = await TestVoiceCall.ConnectTab(laptop, TestContext.CancellationToken);
        tab.On<string, Dictionary<string, string?>?, bool>(SharedAppMessages.SHOW_MESSAGE, (message, _) => { messages.Enqueue(message); return true; });

        await laptop.GetController<IUserController>().ChangePassword(new() { OldPassword = TestUsers.Password, NewPassword = "Another-Password-1", ConfirmPassword = "Another-Password-1" }, TestContext.CancellationToken);

        Assert.IsFalse(await PushReachesADevice(), "Signed out, the phone gets none.");

        // Whatever the server sent the tab before this answer has arrived with it.
        await tab.InvokeAsync<string>(SharedAppMessages.GetConnectionId, TestContext.CancellationToken);
        Assert.AreSequenceEqual(getsAlerts ? [AppStrings.MonitoringAlertsNeedSignIn] : [], messages.ToArray());

        async Task<bool> PushReachesADevice()
            => (await incidents.SendTestAlert(environment.Id, TestContext.CancellationToken)).Any(sent => sent is { Channel: ProjectAlertChannel.Push, Succeeded: true });
    }
}
