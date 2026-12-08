namespace Boilerplate.Tests.Features.ForceUpdate;

[TestClass]
public class ForceUpdateTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// An app too old for the api is refused, so it tells its user to update rather than failing in odd ways: one whose
    /// major version is behind the server's, or below the minimum the customer set for its platform, which wins over the
    /// major version rule. The current app is never locked out, and the version headers, which any caller sends, can't
    /// turn a request into a server fault. Sent with a bare HttpClient: the app's own adds these headers to every request.
    /// </summary>
    [TestMethod]
    public async Task ForceUpdate()
    {
        await using (var server = new AppTestServer())
        {
            await server.Build().Start(TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.OK, await StatusOf(server, "alive", "0.0.1", nameof(AppPlatformType.Web)), "The app as it ships is refused by its own server.");

            // An anonymous GET whose real answer is a 404: nothing but the version check could make it anything else.
            var attachment = $"api/v1/Attachment/GetAttachment/{Guid.NewGuid()}/UserProfileImageSmall";

            foreach (var (appVersion, appPlatform) in new (string, string?)[]
            {
                ("1.0.0", null),
                ("1.0.0", "NotAPlatform"),
                ("1.0.0", "999"),
                ("1.0.0", nameof(AppPlatformType.Linux)),
                ("not-a-version", nameof(AppPlatformType.Web)),
                ("1.0.0, 2.0.0", nameof(AppPlatformType.Web)),
                ("", nameof(AppPlatformType.Web)),
                ("1.0.0", "web"),
            })
            {
                Assert.AreEqual(HttpStatusCode.NotFound, await StatusOf(server, attachment, appVersion, appPlatform),
                    $"X-App-Version '{appVersion}' with X-App-Platform '{appPlatform}' turns the request into a server fault.");
            }
        }

        await using (var server = new AppTestServer())
        {
            await server.Build(configureTestConfiguration: configuration =>
            {
                configuration["ServerVersion"] = "2.5.1";
                configuration["SupportedAppVersions:MinimumSupportedWebAppVersion"] = "1.5.0";
                configuration["SupportedAppVersions:MinimumSupportedLinuxAppVersion"] = "2.3.0";
            }).Start(TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.OK, await StatusOf(server, "alive", "2.5.1", nameof(AppPlatformType.Android)), "The current app is refused.");
            Assert.AreEqual(HttpStatusCode.OK, await StatusOf(server, "alive", "2.0.0", nameof(AppPlatformType.Android)), "An app on the server's major version is refused.");
            Assert.AreEqual(HttpStatusCode.BadRequest, await StatusOf(server, "alive", "1.9.9", nameof(AppPlatformType.Android)), "An app a major version behind isn't refused.");

            Assert.AreEqual(HttpStatusCode.OK, await StatusOf(server, "alive", "1.9.9", nameof(AppPlatformType.Web)), "The platform's minimum doesn't win over the major version rule.");
            Assert.AreEqual(HttpStatusCode.BadRequest, await StatusOf(server, "alive", "2.2.0", nameof(AppPlatformType.Linux)), "A Linux app below the Linux minimum isn't refused.");
            Assert.AreEqual(HttpStatusCode.OK, await StatusOf(server, "alive", "2.3.0", nameof(AppPlatformType.Linux)), "A Linux app at the Linux minimum is refused.");

            using var httpClient = server.CreateRawHttpClient();
            using var request = new HttpRequestMessage(HttpMethod.Get, "alive");
            request.Headers.Add("X-App-Version", "1.4.0");
            request.Headers.Add("X-App-Platform", nameof(AppPlatformType.Web));

            using var belowTheMinimum = await httpClient.SendAsync(request, TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.BadRequest, belowTheMinimum.StatusCode, "An app below its platform's minimum isn't refused.");
            Assert.Contains(nameof(ClientNotSupportedException), await belowTheMinimum.Content.ReadAsStringAsync(TestContext.CancellationToken), "The app can't tell it is refused for its version, so it doesn't ask its user to update.");
        }
    }

    private async Task<HttpStatusCode> StatusOf(AppTestServer server, string path, string appVersion, string? appPlatform)
    {
        using var httpClient = server.CreateRawHttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);

        request.Headers.TryAddWithoutValidation("X-App-Version", appVersion);

        if (appPlatform is not null)
        {
            request.Headers.TryAddWithoutValidation("X-App-Platform", appPlatform);
        }

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);

        return response.StatusCode;
    }
}
