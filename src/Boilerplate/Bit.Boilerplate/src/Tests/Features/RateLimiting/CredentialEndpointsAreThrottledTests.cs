//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.RateLimiting;

/// <summary>
/// The anonymous endpoints that send codes or check credentials refuse a burst from one caller, or anyone could flood a
/// user's inbox or guess codes at full speed; nothing that doesn't opt in, such as the health probes, is throttled.
/// </summary>
[TestClass]
public class CredentialEndpointsAreThrottledTests
{
    // Sent at once, far more than any sensible limit lets through in one window, or in two if the burst falls on the
    // boundary between them.
    private const int BurstSize = 100;

    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task CredentialEndpointsAreThrottled()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();

        // An address no account has: answered like any other, it sends nothing.
        var served = await SendBurst(() => identityController.SendConfirmEmailToken(new() { Email = $"{Guid.NewGuid()}@example.com" }, cancellationToken));

        Assert.IsGreaterThan(0, served.Count(answered => answered), "The endpoint refused every request, so nothing shows it was throttling rather than broken.");
        Assert.IsLessThan(BurstSize, served.Count(answered => answered), $"A burst of {BurstSize} requests was never throttled.");

        // The calls that take the codes have that limit too.
        (string Name, Func<Task> Call)[] codeCalls =
        [
            (nameof(IIdentityController.ConfirmEmail), () => identityController.ConfirmEmail(new() { Email = $"{Guid.NewGuid()}@example.com", Token = "000000" }, cancellationToken)),
            (nameof(IIdentityController.ConfirmPhone), () => identityController.ConfirmPhone(new() { PhoneNumber = "+12025550123", Token = "000000" }, cancellationToken)),
            (nameof(IIdentityController.ResetPassword), () => identityController.ResetPassword(new() { Email = $"{Guid.NewGuid()}@example.com", Token = "000000", Password = "P@ssw0rdP@ssw0rd", ConfirmPassword = "P@ssw0rdP@ssw0rd" }, cancellationToken))
        ];

        foreach (var (name, call) in codeCalls)
        {
            Assert.Contains(false, await SendBurst(call), $"{name} answered each of {BurstSize} requests.");
        }

        // Right after it, the health probes still answer: a limit on everything would also throttle them, and the Blazor circuit.
        using var httpClient = server.CreateRawHttpClient();

        for (var i = 0; i < BurstSize; i++)
        {
            using var health = await httpClient.GetAsync("health", cancellationToken);
            Assert.AreNotEqual(HttpStatusCode.TooManyRequests, health.StatusCode, $"/health was throttled on request {i + 1}.");
        }
    }

    /// <summary>Accounts are free to make, so signing in to several gives one address no more tries.</summary>
    [TestMethod]
    public async Task AccountsOfOneAddressShareItsLimit()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var firstAccount = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(firstAccount, cancellationToken);
        await using var secondAccount = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(secondAccount, cancellationToken);

        // Fewer from each account than one caller may send in a minute, and together nearly twice as many.
        var served = await Task.WhenAll(new[] { firstAccount, secondAccount }.Select(account =>
            SendBurst(() => account.GetController<IIdentityController>().SendConfirmEmailToken(new() { Email = $"{Guid.NewGuid()}@example.com" }, cancellationToken), 29)));

        Assert.Contains(true, served.SelectMany(answered => answered));
        Assert.Contains(false, served.SelectMany(answered => answered), "Two accounts got a limit each from one address.");
    }

    //#if (notification == true)
    /// <summary>What anyone may send without signing in ends up in emails, their jobs and the database, so none of it is large.</summary>
    [TestMethod]
    [DataRow("PushNotification/Subscribe", "pushChannel")]
    public async Task ALargeAnonymousRequestIsRefused(string endpoint, string field)
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        using var httpClient = server.CreateRawHttpClient();
        using var response = await httpClient.PostAsJsonAsync($"api/v1/{endpoint}", new Dictionary<string, string> { [field] = new('a', 17 * 1024) }, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }
    //#endif

    //#if (multitenant == true)
    /// <summary>Each invitation is an email or a text the app pays for, and anyone can create a tenant to send them from.</summary>
    [TestMethod]
    public async Task InvitingIsThrottled()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (email, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await TestAccountUtils.Elevate(client, email, cancellationToken);
        var tenantController = client.GetController<ITenantController>();
        var tenant = await tenantController.Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await client.AuthManager.SwitchTenant(tenant.Id, cancellationToken));

        // Someone who is in the tenant already: answered without sending anything.
        var served = await SendBurst(() => tenantController.InviteUser(new() { Email = email }, cancellationToken));

        Assert.Contains(true, served, "Every invitation was refused.");
        Assert.Contains(false, served, $"None of {BurstSize} invitations was refused.");
    }
    //#endif

    /// <summary>Each picture costs the server work, and one that replaces another a purge of the CDN's, which are few.</summary>
    [TestMethod]
    public async Task UploadingAPictureIsThrottled()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var client = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);

        // Without a file, so none of them is stored.
        var served = await SendBurst(() => client.HttpClient.PostAsync("api/v1/Attachment/UploadUserProfileImage", new MultipartFormDataContent { { new StringContent(""), "nothing" } }, TestContext.CancellationToken));

        Assert.Contains(true, served, "Every picture was refused.");
        Assert.Contains(false, served, $"None of {BurstSize} pictures was refused.");
    }

    /// <summary>Makes the call <paramref name="size"/> times at once, and returns for each whether it got past the limit.</summary>
    private static Task<bool[]> SendBurst(Func<Task> call, int size = BurstSize) => Task.WhenAll(Enumerable.Range(0, size).Select(async _ =>
    {
        try
        {
            await call();
            return true;
        }
        catch (TooManyRequestsException)
        {
            return false;
        }
        catch (BadRequestException)
        {
            return true;
        }
    }));
}
