using System.Text;
using System.Security.Cryptography;
using AspNet.Security.OAuth.Apple;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.FileProviders.Physical;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Boilerplate.Server.Api.Infrastructure.Services;
using Boilerplate.Server.Api.Features.Identity.Services;
using Boilerplate.Server.Api.Features.Identity.HealthChecks;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Sign in with Apple signs its client secret with a private key: a .p8 file in development, a one-line CD secret on a
/// deployed server. Its health check signs one the way sign-in does, so a key the app can't use shows on the health page
/// before a user meets it.
/// </summary>
[TestClass]
public class AppleSignInKeyTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public async Task AppleSignInKey()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pem = key.ExportPkcs8PrivateKeyPem().ReplaceLineEndings("\r\n");

        // From a .p8 file, as in development: the secret is signed and Apple is asked with it.
        var keyPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.p8");
        await File.WriteAllTextAsync(keyPath, pem, TestContext.CancellationToken);

        try
        {
            var apple = new StandInApple();
            var result = await RunAppleCheck(apple, options => options.UsePrivateKey(_ => new PhysicalFileInfo(new FileInfo(keyPath))));

            Assert.AreEqual(HealthStatus.Healthy, result.Status, result.Exception?.ToString());
            Assert.AreNotEqual(0, apple.RequestCount, "Apple was never asked.");
        }
        finally
        {
            File.Delete(keyPath);
        }

        // From configuration, as on a deployed server: the whole .p8, or only its body on the one line a CD secret holds.
        foreach (var privateKey in (string[])[pem, AppleP8Key.Body(pem)])
        {
            var result = await RunAppleCheck(new StandInApple(), options => options.UsePrivateKey(privateKey, new NullFileProvider()));

            Assert.AreEqual(HealthStatus.Healthy, result.Status, result.Exception?.ToString());
        }

        // Without the key the health page warns, and Apple isn't asked with a secret that couldn't be signed.
        var appleWithoutAKey = new StandInApple();
        var missingKeyPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.p8");
        var withoutAKey = await RunAppleCheck(appleWithoutAKey, options => options.UsePrivateKey(_ => new PhysicalFileInfo(new FileInfo(missingKeyPath))));

        Assert.AreEqual(HealthStatus.Degraded, withoutAKey.Status);
        Assert.AreEqual(0, appleWithoutAKey.RequestCount);
    }

    private async Task<HealthCheckResult> RunAppleCheck(StandInApple apple, Action<AppleAuthenticationOptions> useKey)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.ConfigureHttpClientFactoryForExternalIdentityProviders();
        services.AddHttpClient(AppleAuthenticationDefaults.AuthenticationScheme).ConfigurePrimaryHttpMessageHandler(() => apple);
        services.AddAuthentication().AddApple(options =>
        {
            options.ClientId = "com.example.test";
            options.KeyId = "TESTKEYID1";
            options.TeamId = "TESTTEAM01";
            useKey(options);
        });

        await using var serviceProvider = services.BuildServiceProvider();

        var healthCheck = ActivatorUtilities.CreateInstance<AppleSignInHealthCheck>(serviceProvider);
        var registration = new HealthCheckRegistration("appleSignIn", healthCheck, HealthStatus.Degraded, tags: null);

        return await healthCheck.CheckHealthAsync(new HealthCheckContext { Registration = registration }, TestContext.CancellationToken);
    }

    /// <summary>Apple's endpoints, answering every request as Apple answers a valid one.</summary>
    private sealed class StandInApple : HttpMessageHandler
    {
        private int requestCount;

        public int RequestCount => requestCount;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref requestCount);

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}", Encoding.UTF8, "application/json") });
        }

        // The factory disposes the handler chain with the client, and the test reads the count afterwards.
        protected override void Dispose(bool disposing) { }
    }
}
