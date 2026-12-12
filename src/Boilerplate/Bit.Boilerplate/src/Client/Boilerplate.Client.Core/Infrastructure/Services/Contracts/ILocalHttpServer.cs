namespace Boilerplate.Client.Core.Infrastructure.Services.Contracts;

// Check out Client.web/wwwroot/web-interop-app.html's comments.
public interface ILocalHttpServer : IAsyncDisposable
{
    int EnsureStarted();

    int Port { get; }

    string? CreateExternalSignInNonce();
}
