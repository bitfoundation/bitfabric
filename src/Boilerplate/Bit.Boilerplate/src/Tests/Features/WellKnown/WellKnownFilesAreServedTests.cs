namespace Boilerplate.Tests.Features.WellKnown;

[TestClass]
public class WellKnownFilesAreServedTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The files under <c>/.well-known/</c> that make links to the site open the installed apps: Android's
    /// <c>assetlinks.json</c>, and Apple's association, which iOS ignores unless it comes as json, and which keeps the
    /// server's own addresses - the api, the jobs dashboard, these files - in the browser. Neither may be a redirect, which
    /// the phones don't follow. A security researcher finds the customer's contact in <c>security.txt</c> once one is set,
    /// in a file that hasn't expired.
    /// </summary>
    [TestMethod]
    public async Task WellKnownFilesAreServed()
    {
        await using (var server = new AppTestServer())
        {
            await server.Build().Start(TestContext.CancellationToken);

            using var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = server.WebAppAddress };

            using (var assetLinks = await httpClient.GetAsync(".well-known/assetlinks.json", TestContext.CancellationToken))
            {
                Assert.AreEqual(HttpStatusCode.OK, assetLinks.StatusCode, $"Android can't tell the app may open the site's links: {(int)assetLinks.StatusCode} {assetLinks.Headers.Location}");

                using var document = JsonDocument.Parse(await assetLinks.Content.ReadAsStringAsync(TestContext.CancellationToken));
                var statements = document.RootElement.EnumerateArray().ToArray();
                Assert.IsNotEmpty(statements, "assetlinks.json names no app.");

                foreach (var statement in statements)
                {
                    var target = statement.GetProperty("target");

                    Assert.Contains("delegate_permission/common.handle_all_urls", statement.GetProperty("relation").EnumerateArray().Select(relation => relation.GetString()).ToArray());
                    Assert.AreEqual("android_app", target.GetProperty("namespace").GetString());
                    Assert.IsFalse(string.IsNullOrWhiteSpace(target.GetProperty("package_name").GetString()), "An app is named without its package.");
                    // Android checks the installed app's signing certificate against these.
                    Assert.IsGreaterThan(0, target.GetProperty("sha256_cert_fingerprints").GetArrayLength(), $"{target.GetProperty("package_name").GetString()} has no certificate fingerprint.");
                }
            }

            using (var association = await httpClient.GetAsync(".well-known/apple-app-site-association", TestContext.CancellationToken))
            {
                Assert.AreEqual(HttpStatusCode.OK, association.StatusCode, $"iOS can't tell the app may open the site's links: {(int)association.StatusCode} {association.Headers.Location}");
                Assert.IsNotNull(association.Content.Headers.ContentType);
                Assert.AreEqual("application/json", association.Content.Headers.ContentType.MediaType, "iOS ignores an association that isn't served as json.");

                using var document = JsonDocument.Parse(await association.Content.ReadAsStringAsync(TestContext.CancellationToken));
                var details = document.RootElement.GetProperty("applinks").GetProperty("details").EnumerateArray().ToArray();
                Assert.IsNotEmpty(details, "The association names no app.");

                var handoff = document.RootElement.GetProperty("activitycontinuation").GetProperty("apps").EnumerateArray().Select(app => app.GetString()).ToArray();

                foreach (var detail in details)
                {
                    var appId = detail.GetProperty("appID").GetString();
                    var paths = detail.GetProperty("paths").EnumerateArray().Select(path => path.GetString()).ToArray();

                    foreach (var serverPath in new[] { "NOT /api/*", "NOT /.well-known/*" })
                    {
                        Assert.Contains(serverPath, paths, $"{appId} opens the server's own {serverPath[4..]}, which an app can't answer.");
                    }

                    Assert.Contains(appId, handoff, $"{appId} isn't offered Handoff.");
                }
            }

            using (var securityTxt = await httpClient.GetAsync(".well-known/security.txt", TestContext.CancellationToken))
            {
                Assert.AreNotEqual(HttpStatusCode.OK, securityTxt.StatusCode, "With no contact set there is nobody to name, yet security.txt is served.");
            }
        }

        await using (var server = new AppTestServer())
        {
            await server.Build(configureTestConfiguration: configuration =>
            {
                configuration["SecurityTxt:Contact:0"] = "mailto:security@contoso.com";
                configuration["SecurityTxt:PreferredLanguages"] = "en, nl";
            }).Start(TestContext.CancellationToken);

            using var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = server.WebAppAddress };
            using var response = await httpClient.GetAsync(".well-known/security.txt", TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "A researcher can't find the customer's security contact.");
            using (var headRequest = new HttpRequestMessage(HttpMethod.Head, ".well-known/security.txt"))
            using (var head = await httpClient.SendAsync(headRequest, TestContext.CancellationToken))
            {
                Assert.AreEqual(HttpStatusCode.OK, head.StatusCode, "A tool that only asks for headers takes it for missing.");
            }

            Assert.IsNotNull(response.Content.Headers.ContentType);
            Assert.AreEqual("text/plain", response.Content.Headers.ContentType.MediaType);

            var fields = (await response.Content.ReadAsStringAsync(TestContext.CancellationToken)).Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Split(": ", 2))
                .ToDictionary(field => field[0], field => field[1]);

            Assert.AreEqual("mailto:security@contoso.com", fields["Contact"]);
            Assert.AreEqual("en, nl", fields["Preferred-Languages"]);

            // RFC 9116: required, and less than a year ahead, or researchers treat the file as stale.
            var expires = DateTimeOffset.Parse(fields["Expires"], CultureInfo.InvariantCulture);
            Assert.IsGreaterThan(DateTimeOffset.UtcNow, expires, "security.txt has expired.");
            Assert.IsLessThan(DateTimeOffset.UtcNow.AddYears(1), expires, "security.txt expires more than a year ahead.");
        }
    }
}
