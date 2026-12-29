using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

namespace Boilerplate.Tests.Features.ErrorHandling;

[TestClass]
public class ARequestWithoutAnAnswerTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A server that never answers shows as offline, and the user reads that it can't be reached. A request the app cancelled
    /// itself, for a page that was left, does neither.
    /// </summary>
    [TestMethod]
    public async Task OnlyAServerThatDoesntAnswerIsReported()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var client = server.CreateAppClient();

        List<bool> onlineChanges = [];
        client.Services.GetRequiredService<PubSubService>().Subscribe(ClientAppMessages.IS_ONLINE_CHANGED, async isOnline => onlineChanges.Add((bool)isOnline!));
        var exceptionHandler = client.Services.GetRequiredService<ClientExceptionHandlerBase>();

        var cancelled = await SendToASilentServer(client, timeout: TimeSpan.FromMinutes(1), cancelAfter: TimeSpan.FromMilliseconds(100));
        Assert.IsTrue(exceptionHandler.IgnoreException(cancelled), $"Leaving a page shows an error: {cancelled}");
        Assert.IsEmpty(onlineChanges, "Leaving a page changes the connection's sign.");

        var unanswered = await SendToASilentServer(client, timeout: TimeSpan.FromMilliseconds(100), cancelAfter: TimeSpan.FromMinutes(1));
        Assert.IsInstanceOfType<TransientException>(unanswered);
        Assert.IsFalse(exceptionHandler.IgnoreException(unanswered), "Nobody hears of a server that never answers.");
        Assert.IsFalse(onlineChanges.Single(), "The app says it is online while its server doesn't answer.");
    }

    private static async Task<Exception> SendToASilentServer(AppClient client, TimeSpan timeout, TimeSpan cancelAfter)
    {
        using var invoker = new HttpMessageInvoker(new ExceptionDelegatingHandler(client.Services.GetRequiredService<PubSubService>(),
            client.Services.GetRequiredService<IStringLocalizer<AppStrings>>(),
            client.Services.GetRequiredService<JsonSerializerOptions>(),
            client.Services.GetRequiredService<ClientExceptionHandlerBase>(),
            new SilentHandler())
        { Timeout = timeout });

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(client.Server.WebAppAddress, "api/v1/Test"));
        request.Options.Set(new(RequestOptionNames.LogScopeData), new Dictionary<string, object?>());
        using var leaving = new CancellationTokenSource(cancelAfter);

        return await Assert.ThrowsAsync<Exception>(() => invoker.SendAsync(request, leaving.Token));
    }

    private sealed class SilentHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException();
        }
    }
}
