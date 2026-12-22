using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.PushNotification;

/// <summary>
/// Push is the one feature whose whole delivery path is third party - VAPID and the browser's push service, FCM, APNS -
/// and none of it exists in process, so <c>Boilerplate.Tests</c> asserts what happens up to the send: the row, the job
/// a push request becomes, run against a stand-in sender, and the toggle recorded while the browser DENIES the permission.
/// <para>
/// What a deployment adds is whether it holds the keys at all. The delivery itself is the device's half, and belongs to
/// <c>AndroidPushNotificationTests</c>.
/// </para>
/// </summary>
[TestClass, TestCategory(TestCategories.Api), Retry(2)]
public class PushNotificationSubscriptionTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Nothing else notices a deployment that came back from a redeploy without its push keys: subscribing still
    /// answers 204, the row is still written, the job still runs, and no notification is ever delivered again.
    /// </summary>
    [TestMethod]
    public async Task TheDeployment_Should_HoldTheKeysEveryPlatformIsDeliveredWith()
    {
        DeployedApiClientProvider.SkipWithoutGlobalAdminCredentials();

        var apiClient = await DeployedApiClientProvider.GetGlobalApiClient(TestContext.CancellationToken);

        var info = await apiClient.McpClient!.GetDeploymentInfo(TestContext.CancellationToken);

        // DevMcpJson serializes with the web defaults, so the tool's payload is camelCase.
        var capabilities = info["capabilities"]
            ?? throw new AssertFailedException($"GetDeploymentInfo reported no capabilities at all: {info.ToJsonString()}");

        var webPushVapid = capabilities["webPushVapid"];
        var firebase = capabilities["firebase"];

        Assert.IsNotNull(webPushVapid, $"GetDeploymentInfo reports no webPushVapid capability, so this build has push compiled out: {capabilities.ToJsonString()}");
        Assert.IsNotNull(firebase, $"GetDeploymentInfo reports no firebase capability, so this build has push compiled out: {capabilities.ToJsonString()}");

        Assert.IsTrue(webPushVapid.GetValue<bool>(),
            "The deployment has no Web Push VAPID private key, so no browser or PWA subscription can be delivered to.");

        Assert.IsTrue(firebase.GetValue<bool>(),
            "The deployment has no Firebase private key, so no Android subscription can be delivered to.");
    }
}
