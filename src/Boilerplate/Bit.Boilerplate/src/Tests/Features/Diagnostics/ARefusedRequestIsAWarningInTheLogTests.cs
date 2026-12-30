using System.Collections.Concurrent;
using Boilerplate.Shared.Features.Identity;
using Microsoft.Extensions.Logging;

namespace Boilerplate.Tests.Features.Diagnostics;

[TestClass]
public class ARefusedRequestIsAWarningInTheLogTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AWrongPassword_Should_BeAWarningThatNamesOnlyWhoTried()
    {
        var cancellationToken = TestContext.CancellationToken;

        using var log = new KeptLog();
        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);
        server.ApiApp.Services.GetRequiredService<ILoggerFactory>().AddProvider(log);

        await using var client = server.CreateAppClient();
        var (email, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        await Assert.ThrowsAsync<KnownException>(() => client.GetController<IIdentityController>().SignIn(new() { Email = email, Password = "not-the-password" }, cancellationToken));

        var (level, identifier) = Assert.ContainsSingle(log.Refusals);

        Assert.AreEqual(LogLevel.Warning, level);
        Assert.AreEqual<object?>(email, identifier);
    }

    private sealed class KeptLog : ILoggerProvider, ISupportExternalScope, ILogger
    {
        private IExternalScopeProvider scopes = new LoggerExternalScopeProvider();

        public ConcurrentQueue<(LogLevel Level, object? Identifier)> Refusals { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public void SetScopeProvider(IExternalScopeProvider scopeProvider) => scopes = scopeProvider;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (exception is not UnauthorizedException) return;

            scopes.ForEachScope((scope, refusals) =>
            {
                if (scope is IDictionary<string, object?> data && data.TryGetValue("Identifier", out var identifier))
                {
                    refusals.Enqueue((logLevel, identifier));
                }
            }, Refusals);
        }

        public void Dispose() { }
    }
}
