using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

namespace Boilerplate.Tests.Features.ErrorHandling;

// DoNotParallelize: only an installed or browser app outside Development sends a request again, which the whole process is here.
[TestClass, DoNotParallelize]
public class AFailedReadIsSentAgainTests
{
    private readonly string environment = AppEnvironment.Current;

    public TestContext TestContext { get; set; } = default!;

    [TestInitialize]
    public void BecomeAnInstalledApp()
    {
        AppPlatform.IsBlazorHybrid = true;
        AppEnvironment.Set(Environments.Production);
    }

    [TestCleanup]
    public void BecomeTheTestsAgain()
    {
        AppPlatform.IsBlazorHybrid = false;
        AppEnvironment.Set(environment);
    }

    /// <summary>Only a read that didn't reach the server is worth another try; what the server answered it would answer again.</summary>
    [TestMethod]
    public async Task OnlyAReadTheServerDidntAnswer_Should_BeSentAgain()
    {
        Assert.AreEqual(2, await Send(HttpMethod.Get, new TransientException("The connection was lost.", new HttpRequestException())));
        Assert.AreEqual(1, await Send(HttpMethod.Post, new TransientException("The connection was lost.", new HttpRequestException())));
        Assert.AreEqual(1, await Send(HttpMethod.Get, new TransientException("The time limit ended.")));
        Assert.AreEqual(1, await Send(HttpMethod.Get, new UnknownException()));
        Assert.AreEqual(1, await Send(HttpMethod.Get, new ResourceNotFoundException()));
    }

    /// <summary>How often a request goes out whose first try ends in <paramref name="error"/>.</summary>
    private async Task<int> Send(HttpMethod method, Exception error)
    {
        var server = new FailsOnceHandler(error);
        using var invoker = new HttpMessageInvoker(new RetryDelegatingHandler(server));

        using var request = new HttpRequestMessage(method, "https://api.example.com");
        request.Options.Set(new(RequestOptionNames.LogScopeData), new Dictionary<string, object?>());

        try
        {
            using var response = await invoker.SendAsync(request, TestContext.CancellationToken);
        }
        catch (Exception exp) when (exp == error) { }

        return server.Requests;
    }

    private sealed class FailsOnceHandler(Exception error) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => ++Requests is 1 ? throw error : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }
}
