// [mirror] loopback interop server - endpoints, auth and static file serving - keep in sync with:
// - src/Client/Boilerplate.Client.Maui/Infrastructure/Services/MauiLocalHttpServer.cs

using System.Net;
using System.Net.Sockets;
using EmbedIO;
using EmbedIO.Actions;

namespace Boilerplate.Client.Windows.Infrastructure.Services;

// Check out Client.web/wwwroot/web-interop-app.html's comments.
public partial class WindowsLocalHttpServer : ILocalHttpServer
{
    [AutoInject] private PubSubService pubSubService;
    [AutoInject] private ClientExceptionHandlerBase exceptionHandler;
    [AutoInject] private ClientWindowsSettings clientWindowsSettings;
    [AutoInject] private AbsoluteServerAddressProvider absoluteServerAddressProvider;

    private int port = -1;
    private WebServer? localHttpServer;

    public int Port => port;

    private string? externalSignInNonce;

    public string? CreateExternalSignInNonce() => externalSignInNonce = Guid.NewGuid().ToString("N");

    /// <summary>True only for the pending sign-in's nonce, and only once: a match clears it, so a replayed callback is refused.</summary>
    private bool ConsumeExternalSignInNonce(string? nonce)
    {
        var expectedNonce = externalSignInNonce;

        if (expectedNonce is null || string.Equals(nonce, expectedNonce, StringComparison.Ordinal) is false)
            return false;

        return ReferenceEquals(Interlocked.CompareExchange(ref externalSignInNonce, null, expectedNonce), expectedNonce);
    }

    public int EnsureStarted()
    {
        if (localHttpServer?.State is WebServerState.Listening or WebServerState.Loading)
            return port is -1 ? throw new InvalidOperationException() : port;

        localHttpServer?.Dispose();

        port = GetAvailableTcpPort();

        var webAppOrigin = clientWindowsSettings.WebAppUrl ?? absoluteServerAddressProvider.GetAddress();

        string[] staticFiles = Directory.Exists(AppContext.BaseDirectory)
            ? Directory.GetFiles(AppContext.BaseDirectory, "*.*", SearchOption.AllDirectories)
            : [];

        async Task GoBackToApp()
        {
            await Application.OpenForms[0]!.InvokeAsync(async (_) =>
            {
                var form = Application.OpenForms[0]!;

                // The browser has the front, and Windows only flashes a window in the background on the taskbar.
                WindowsForeground.BringToFront(form.Handle);
                form.Activate();
            });
        }

        localHttpServer = new WebServer(o => o
            .WithUrlPrefix($"http://localhost:{port}")
            .WithMode(HttpListenerMode.Microsoft))
            .WithCors("/api", webAppOrigin.GetLeftPart(UriPartial.Authority), "content-type", "get,post")
            .WithModule(new ActionModule("/api/ExternalSignInCallback", HttpVerbs.Post, async ctx =>
            {
                if (IsRelativeUrl(ctx.Request.QueryString["urlToOpen"]) is false || ConsumeExternalSignInNonce(ctx.Request.QueryString["nonce"]) is false)
                {
                    ctx.Response.StatusCode = (int)HttpStatusCode.BadRequest;
                    return;
                }

                try
                {
                    await Application.OpenForms[0]!.InvokeAsync(async (_) =>
                    {
                        var urlToOpen = ctx.Request.QueryString["urlToOpen"];
                        pubSubService.Publish(ClientAppMessages.EXTERNAL_SIGN_IN_CALLBACK, urlToOpen);
                    });
                }
                finally
                {
                    await GoBackToApp();
                }
            }))
            .WithModule(new ActionModule("/api/LogError", HttpVerbs.Post, async ctx =>
            {
                exceptionHandler.Handle(new UnknownException(await ctx.GetRequestBodyAsStringAsync()), displayKind: ExceptionDisplayKind.NonInterrupting);

                await GoBackToApp();
            }))
            .OnAny(async ctx =>
            {
                var ctxImplementation = (IHttpContextImpl)ctx;
                var requestFilePath = ctxImplementation.Request.Url.LocalPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                var staticFile = staticFiles.FirstOrDefault(f => f.EndsWith(requestFilePath, StringComparison.OrdinalIgnoreCase));
                if (File.Exists(staticFile) is false)
                {
                    // In development, Blazor employs complex methods to locate files across all installed NuGet packages.
                    // To streamline this, we utilize a web server to serve static files in the development environment.
                    // In production, as all files are deployed to a single folder, we rely on the default file provider.
                    if (AppEnvironment.IsDevelopment())
                    {
                        ctx.Redirect(new Uri(webAppOrigin, requestFilePath).ToString());
                    }
                    else
                    {
                        ctx.Response.StatusCode = (int)HttpStatusCode.NotFound;
                    }
                    return;
                }
                ctx.Response.ContentType = ctx.GetMimeType(Path.GetExtension(staticFile));
                ctx.Response.Headers["Cache-Control"] = "no-cache, max-age=0, must-revalidate, no-store";
                await using var stream = File.OpenRead(staticFile);
                await stream.CopyToAsync(ctx.Response.OutputStream, ctx.CancellationToken);
            });

        localHttpServer.HandleHttpException(async (context, exception) =>
        {
            exceptionHandler.Handle(new HttpRequestException(exception.Message), parameters: new()
            {
                { "StatusCode" , exception.StatusCode },
                { "RequestUri" , context.Request.Url },
            });
        });

        _ = localHttpServer.RunAsync()
            .ContinueWith(task =>
            {
                if (task.Exception is not null)
                {
                    exceptionHandler.Handle(task.Exception);
                }
            });

        return port;
    }

    private static bool IsRelativeUrl(string? url) => Uri.IsAppRelativeUrl(url);

    public async ValueTask DisposeAsync()
    {
        localHttpServer?.Dispose();
    }

    private int GetAvailableTcpPort()
    {
        using TcpListener l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }
}
