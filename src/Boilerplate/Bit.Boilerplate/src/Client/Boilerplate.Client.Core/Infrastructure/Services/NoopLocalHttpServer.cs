namespace Boilerplate.Client.Core.Infrastructure.Services;

// Check out Client.web/wwwroot/web-interop-app.html's comments.
public partial class NoOpLocalHttpServer : ILocalHttpServer
{
    public int EnsureStarted() => -1;

    public int Port => -1;

    public string? CreateExternalSignInNonce() => null;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
