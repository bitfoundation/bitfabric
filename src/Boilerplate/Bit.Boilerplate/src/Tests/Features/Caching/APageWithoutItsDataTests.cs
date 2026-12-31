using Boilerplate.Client.Core.Infrastructure.Services;

namespace Boilerplate.Tests.Features.Caching;

[TestClass]
public class APageWithoutItsDataTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The caches keep only a page that answers 200, so a failed call sets the page's status, also one that isn't logged,
    /// such as a call that was cancelled or timed out.
    /// </summary>
    [TestMethod]
    public async Task APageWithoutItsData_Should_StayOutOfTheCaches()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        foreach (var failure in (Exception[])[new ClientNotSupportedException(), new TimeoutException(), new OperationCanceledException(), new TransientException("")])
        {
            await using var scope = server.WebApp.Services.CreateAsyncScope();
            var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;

            scope.ServiceProvider.GetRequiredService<ClientExceptionHandlerBase>().Handle(failure, ExceptionDisplayKind.None);

            Assert.AreNotEqual(StatusCodes.Status200OK, httpContext.Response.StatusCode, $"A page that lacks what a {failure.GetType().Name} left out answers as a whole one.");
        }
    }
}
