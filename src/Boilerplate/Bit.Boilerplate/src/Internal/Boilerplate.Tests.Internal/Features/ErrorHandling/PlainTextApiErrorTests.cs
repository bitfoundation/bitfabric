namespace Boilerplate.Tests.Internal.Features.ErrorHandling;

/// <summary>
/// An api action may answer with a plain localized message instead of a problem details json, such as
/// <c>AttachmentController</c>'s image validation errors. The client's <c>ExceptionDelegatingHandler</c> shows it to
/// the user only when the response carries the Request-Id header the api stamps on every response (See
/// <c>UseRequestIdHeader</c>), so a plain text body written by something in front of the api is never mistaken for one.
/// <para>
/// <c>Boilerplate.Tests</c> pins both halves against a test server. What this one asks is whether the header survives
/// the way to a real user: through Cloudflare, which may drop or rewrite the headers of what it passes on.
/// </para>
/// </summary>
[TestClass, TestCategory(TestCategories.Api), Retry(2)]
public class PlainTextApiErrorTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Not only on the error responses: a plain text error never goes through <c>ApiServerExceptionHandler</c>, so the
    /// header has to be on everything the api answers. A query key of its own, so no edge cache answers for the api.
    /// </summary>
    [TestMethod]
    [DataRow(DeployedApps.Sales, DisplayName = "Sales (integrated API)")]
    [DataRow(DeployedApps.AdminPanelApi, DisplayName = "AdminPanelApi (standalone API)")]
    [DataRow(DeployedApps.TodoApi, DisplayName = "TodoApi (standalone API)")]
    public async Task EveryApiResponse_Should_CarryARequestId(string host)
    {
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };

        using var response = await httpClient.GetAsync(new Uri(new Uri(host), $"e2e/route/that-does-not-exist?e2e={Guid.NewGuid()}"), TestContext.CancellationToken);

        Assert.IsTrue(response.Headers.TryGetValues("Request-Id", out var requestId) && string.IsNullOrWhiteSpace(requestId.Single()) is false,
            $"{host} answered {(int)response.StatusCode} without a Request-Id, so the client reads its errors as written by a proxy in front of it.");
    }
}
