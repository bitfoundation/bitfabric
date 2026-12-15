using DirectN.Extensions.Com;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebView;
using Microsoft.Extensions.FileProviders;
using WebView2;
using WebView2.Utilities;

namespace Boilerplate.Client.Windows.Infrastructure.WebView;

internal sealed class WindowsWebViewManager(IServiceProvider services,
    Dispatcher dispatcher,
    IFileProvider fileProvider,
    JSComponentConfigurationStore jsComponents,
    string hostPageRelativePath,
    Task<IComObject<ICoreWebView2>?> webViewReady)
    : WebViewManager(services, dispatcher, AppOrigin, fileProvider, jsComponents, hostPageRelativePath)
{
    // An IP address spares WebView2 a DNS lookup, and no request to it leaves the app.
    public static readonly Uri AppOrigin = new("https://0.0.0.1/");

    private IComObject<ICoreWebView2>? webView;

    protected override void NavigateCore(Uri absoluteUri)
    {
        _ = Dispatcher.InvokeAsync(async () =>
        {
            webView = await webViewReady;
            webView?.Navigate(absoluteUri.AbsoluteUri);
        });
    }

    protected override void SendMessage(string message) => webView?.PostWebMessageAsString(message, throwOnError: false);

    public void OnMessageReceived(string sourceUri, string message) => MessageReceived(new Uri(sourceUri), message);

    public bool TryGetResponse(string uri, bool allowFallbackOnHostPage, out int statusCode, out string statusMessage, out Stream content, out IDictionary<string, string> headers)
        => TryGetResponseContent(uri, allowFallbackOnHostPage, out statusCode, out statusMessage, out content, out headers);
}
