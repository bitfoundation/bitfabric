using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Shared.Features.Statistics;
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
        Assert.IsNotInstanceOfType<KnownException>(cancelled, "A page that shows its request's errors itself shows one for being left.");
        Assert.IsEmpty(onlineChanges, "Leaving a page changes the connection's sign.");

        var unanswered = await SendToASilentServer(client, timeout: TimeSpan.FromMilliseconds(100), cancelAfter: TimeSpan.FromMinutes(1));
        Assert.IsInstanceOfType<TransientException>(unanswered);
        Assert.IsFalse(exceptionHandler.IgnoreException(unanswered), "Nobody hears of a server that never answers.");
        Assert.IsFalse(onlineChanges.Single(), "The app says it is online while its server doesn't answer.");
    }

    /// <summary>The same limit and message for an answer that stops halfway, while one read item by item takes the time it needs.</summary>
    [TestMethod]
    public async Task AnAnswerThatStopsHalfway_Should_EndLikeNoAnswer()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var client = server.CreateAppClient();

        using var stalled = new HttpMessageInvoker(CreateHandler(client, TimeSpan.FromMilliseconds(100), new HalfwayHandler(new StalledStream())));
        await Assert.ThrowsExactlyAsync<TransientException>(() => stalled.SendAsync(CreateRequest(client, typeof(IStatisticsController), nameof(IStatisticsController.GetNugetStats), typeof(string)), TestContext.CancellationToken));

        using var streamed = await stalled.SendAsync(CreateRequest(client, typeof(IDiagnosticController), nameof(IDiagnosticController.PerformDiagnostic), typeof(string), typeof(string)), TestContext.CancellationToken);
        Assert.IsTrue(streamed.IsSuccessStatusCode);

        using var cutOff = new HttpMessageInvoker(CreateHandler(client, TimeSpan.FromMinutes(1), new HalfwayHandler(new CutOffStream())));
        var error = await Assert.ThrowsExactlyAsync<TransientException>(() => cutOff.SendAsync(CreateRequest(client, typeof(IStatisticsController), nameof(IStatisticsController.GetNugetStats), typeof(string)), TestContext.CancellationToken));
        Assert.IsNotNull(error.InnerException, "The app doesn't ask for an answer again that was cut off.");
    }

    private static ExceptionDelegatingHandler CreateHandler(AppClient client, TimeSpan timeout, HttpMessageHandler transport)
        => new(client.Services.GetRequiredService<PubSubService>(),
            client.Services.GetRequiredService<IStringLocalizer<AppStrings>>(),
            client.Services.GetRequiredService<JsonSerializerOptions>(),
            client.Services.GetRequiredService<ClientExceptionHandlerBase>(),
            transport)
        { Timeout = timeout };

    /// <summary>What the generated client of a controller's interface sends.</summary>
    private static HttpRequestMessage CreateRequest(AppClient client, Type controllerType, string action, params Type[] parameters)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(client.Server.WebAppAddress, "api/v1/Test"));
        request.Options.Set(new(RequestOptionNames.LogScopeData), new Dictionary<string, object?>());
        request.Options.Set(new(RequestOptionNames.IControllerType), controllerType);
        request.Options.Set(new(RequestOptionNames.ActionName), action);
        request.Options.Set(new(RequestOptionNames.ActionParametersInfo), parameters.Append(typeof(CancellationToken)).Select((type, index) => (type, index)).ToDictionary(parameter => $"{parameter.index}", parameter => parameter.type));

        return request;
    }

    private static async Task<Exception> SendToASilentServer(AppClient client, TimeSpan timeout, TimeSpan cancelAfter)
    {
        using var invoker = new HttpMessageInvoker(CreateHandler(client, timeout, new SilentHandler()));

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

    private sealed class HalfwayHandler(Stream body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(body) });
    }

    private sealed class StalledStream : MemoryStream
    {
        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
            => await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
    }

    private sealed class CutOffStream : MemoryStream
    {
        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
            => throw new HttpIOException(HttpRequestError.ResponseEnded);
    }
}
