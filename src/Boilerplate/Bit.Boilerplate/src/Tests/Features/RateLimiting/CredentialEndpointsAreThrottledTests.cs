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

    /// <summary>Makes the call <see cref="BurstSize"/> times at once, and returns for each whether it got past the limit.</summary>
    private static Task<bool[]> SendBurst(Func<Task> call) => Task.WhenAll(Enumerable.Range(0, BurstSize).Select(async _ =>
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
