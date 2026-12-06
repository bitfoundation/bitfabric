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

        var served = await Task.WhenAll(Enumerable.Range(0, BurstSize).Select(async _ =>
        {
            try
            {
                // An address no account has: answered like any other, it sends nothing.
                await identityController.SendConfirmEmailToken(new() { Email = $"{Guid.NewGuid()}@example.com" }, cancellationToken);
                return true;
            }
            catch (TooManyRequestsException)
            {
                return false;
            }
        }));

        Assert.IsGreaterThan(0, served.Count(answered => answered), "The endpoint refused every request, so nothing shows it was throttling rather than broken.");
        Assert.IsLessThan(BurstSize, served.Count(answered => answered), $"A burst of {BurstSize} requests was never throttled.");

        // Right after it, the health probes still answer: a limit on everything would also throttle them, and the Blazor circuit.
        using var httpClient = server.CreateRawHttpClient();

        for (var i = 0; i < BurstSize; i++)
        {
            using var health = await httpClient.GetAsync("health", cancellationToken);
            Assert.AreNotEqual(HttpStatusCode.TooManyRequests, health.StatusCode, $"/health was throttled on request {i + 1}.");
        }
    }
}
