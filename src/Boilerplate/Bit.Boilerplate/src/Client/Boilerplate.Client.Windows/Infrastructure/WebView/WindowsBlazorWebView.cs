using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using DirectN.Extensions.Com;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using WebView2;
using WebView2.Utilities;
using HWND = DirectN.HWND;
using RECT = DirectN.RECT;

namespace Boilerplate.Client.Windows.Infrastructure.WebView;

/// <summary>
/// Shows the app's Razor components in WebView2 through WebView2Aot, whose bindings Native AOT compiles,
/// where Microsoft's WinForms BlazorWebView needs the built-in COM interop Native AOT doesn't have.
/// </summary>
public sealed class WindowsBlazorWebView : Control
{
    private readonly WindowsFormsDispatcher dispatcher;
    private readonly List<(string Selector, Type ComponentType)> rootComponents = [];
    private readonly JSComponentConfigurationStore jsComponents = new();
    private WindowsWebViewManager? manager;
    private IComObject<ICoreWebView2Environment>? environment;
    private IComObject<ICoreWebView2Controller>? controller;
    private IComObject<ICoreWebView2>? webView;
    private CoreWebView2Events? webViewEvents;
    private CoreWebView2ControllerEvents? controllerEvents;
    private Form? parentForm;

    public WindowsBlazorWebView()
    {
        dispatcher = new(this);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public required IServiceProvider Services { get; init; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public required string HostPage { get; init; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color DefaultBackgroundColor { get; init; } = Color.White;

    /// <summary>Whether a link to outside the app opens the program the user has for it, such as the browser or the mail app.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool OpensOutsideLinks { get; init; } = true;

    /// <summary>The web view, once <see cref="WebViewInitialized"/> has been raised.</summary>
    public IComObject<ICoreWebView2>? CoreWebView2 => webView;

    /// <summary>The controller of the web view, once <see cref="WebViewInitialized"/> has been raised.</summary>
    public IComObject<ICoreWebView2Controller>? Controller => controller;

    public event EventHandler<ICoreWebView2PermissionRequestedEventArgs>? PermissionRequested;

    /// <summary>Raised once the web view exists, before it loads the app.</summary>
    public event EventHandler? WebViewInitialized;

    public void AddRootComponent(string selector, Type componentType) => rootComponents.Add((selector, componentType));

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);

        if (controller is not null)
        {
            controller.ParentWindow = new HWND(Handle);
            controller.IsVisible = Visible;
            return;
        }

        if (manager is not null) return;

        var hostPageFullPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, HostPage));
        var contentRootDir = Path.GetDirectoryName(hostPageFullPath)!;
        IFileProvider fileProvider = Directory.Exists(contentRootDir) ? new PhysicalFileProvider(contentRootDir) : new NullFileProvider();

        manager = new WindowsWebViewManager(Services, dispatcher, fileProvider, jsComponents, Path.GetRelativePath(contentRootDir, hostPageFullPath), InitializeWebView());

        foreach (var (selector, componentType) in rootComponents)
        {
            _ = manager.AddRootComponentAsync(componentType, selector, ParameterView.Empty);
        }

        manager.Navigate("/");
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (controller is not null && RecreatingHandle)
        {
            controller.IsVisible = false;
            controller.ParentWindow = HWND.Null;
        }

        base.OnHandleDestroyed(e);
    }

    private async Task<IComObject<ICoreWebView2>?> InitializeWebView()
    {
        try
        {
            WebView2Utilities.Initialize();

            // Named after the executable, so each environment's app keeps its own web storage.
            var userDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), $"{Assembly.GetEntryAssembly()!.GetName().Name}.WebView2");

            environment = await WebView2.Functions.CreateCoreWebView2EnvironmentWithOptionsAsync(null, userDataFolder, null)
                ?? throw new InvalidOperationException("WebView2 returned no environment.");
            // WebView2 paints this color before the first page, instead of white, only if it is set before the controller exists.
            var backgroundColorVariable = Environment.GetEnvironmentVariable("WEBVIEW2_DEFAULT_BACKGROUND_COLOR");
            Environment.SetEnvironmentVariable("WEBVIEW2_DEFAULT_BACKGROUND_COLOR", Color.FromArgb(DefaultBackgroundColor.ToArgb()).Name);
            try
            {
                controller = await environment.CreateCoreWebView2ControllerAsync(new HWND(Handle))
                    ?? throw new InvalidOperationException("WebView2 returned no controller.");
            }
            finally
            {
                Environment.SetEnvironmentVariable("WEBVIEW2_DEFAULT_BACKGROUND_COLOR", backgroundColorVariable);
            }

            controller.DefaultBackgroundColor = new COREWEBVIEW2_COLOR { A = 255, R = DefaultBackgroundColor.R, G = DefaultBackgroundColor.G, B = DefaultBackgroundColor.B };
            controller.Bounds = new RECT(0, 0, Width, Height);
            controller.IsVisible = Visible;

            controllerEvents = new CoreWebView2ControllerEvents(controller.Object);
            controllerEvents.AcceleratorKeyPressed += OnAcceleratorKeyPressed;

            var coreWebView = controller.CoreWebView2 ?? throw new InvalidOperationException("WebView2 returned no web view.");

            using (var settings = coreWebView.Settings)
            {
                if (settings is not null)
                {
                    settings.AreDevToolsEnabled = true;
                    settings.IsStatusBarEnabled = false;
                }
            }

            coreWebView.AddWebResourceRequestedFilter($"{WindowsWebViewManager.AppOrigin}*", COREWEBVIEW2_WEB_RESOURCE_CONTEXT.COREWEBVIEW2_WEB_RESOURCE_CONTEXT_ALL);

            webViewEvents = new CoreWebView2Events(coreWebView.Object);
            webViewEvents.WebResourceRequested += OnWebResourceRequested;
            webViewEvents.NavigationStarting += OnNavigationStarting;
            webViewEvents.NewWindowRequested += OnNewWindowRequested;
            webViewEvents.ContextMenuRequested += OnContextMenuRequested;
            webViewEvents.ProcessFailed += OnProcessFailed;
            // On every load of the page, so the app is back after F5 too.
            webViewEvents.DOMContentLoaded += (_, _) => _ = coreWebView.ExecuteScriptAsync("Blazor.start()");
            webViewEvents.PermissionRequested += (sender, args) => PermissionRequested?.Invoke(this, args);
            webViewEvents.WebMessageReceived += (_, args) => manager?.OnMessageReceived(args.Source!, args.TryGetWebMessageAsString()!);

            await coreWebView.AddScriptToExecuteOnDocumentCreatedAsync("""
                window.external = {
                    sendMessage: message => window.chrome.webview.postMessage(message),
                    receiveMessage: callback => window.chrome.webview.addEventListener('message', e => callback(e.data))
                };
                """);

            webView = coreWebView;

            if (Focused)
            {
                controller.MoveFocus(COREWEBVIEW2_MOVE_FOCUS_REASON.COREWEBVIEW2_MOVE_FOCUS_REASON_PROGRAMMATIC);
            }

            WebViewInitialized?.Invoke(this, EventArgs.Empty);

            return coreWebView;
        }
        catch (Exception exp)
        {
            Services.GetRequiredService<ILogger<WindowsBlazorWebView>>().LogError(exp, "Failed to start WebView2.");
            // Without a handle, the window was closed before the web view was ready.
            if (IsHandleCreated)
            {
                Program.EndFailedStart(exp);
            }
            throw;
        }
    }

    private void OnWebResourceRequested(object? sender, ICoreWebView2WebResourceRequestedEventArgs args)
    {
        using var request = args.Request;
        var requestUri = request?.Uri;
        if (requestUri is null) return;

        var queryStart = requestUri.IndexOf('?', StringComparison.Ordinal);
        if (queryStart >= 0)
        {
            requestUri = requestUri[..queryStart];
        }

        // Document and Other (the DevTools asking for a page's source) may fall back to the host page; a fetch never does.
        var allowFallbackOnHostPage = args.ResourceContext is COREWEBVIEW2_WEB_RESOURCE_CONTEXT.COREWEBVIEW2_WEB_RESOURCE_CONTEXT_DOCUMENT
                                                          or COREWEBVIEW2_WEB_RESOURCE_CONTEXT.COREWEBVIEW2_WEB_RESOURCE_CONTEXT_OTHER;

        if (manager is null || manager.TryGetResponse(requestUri, allowFallbackOnHostPage, out var statusCode, out var statusMessage, out var content, out var headers) is false) return;

        using var response = environment!.CreateWebResourceResponse(new AutoCloseOnReadCompleteStream(content),
            statusCode,
            statusMessage,
            string.Join(Environment.NewLine, headers.Select(header => $"{header.Key}: {header.Value}")));

        args.Response = response;
    }

    private void OnNavigationStarting(object? sender, ICoreWebView2NavigationStartingEventArgs args)
    {
        if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) is false || WindowsWebViewManager.AppOrigin.IsBaseOf(uri)) return;

        args.Cancel = true;
        OpenInBrowser(uri);
    }

    private void OnNewWindowRequested(object? sender, ICoreWebView2NewWindowRequestedEventArgs args)
    {
        args.Handled = true;

        if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri))
        {
            OpenInBrowser(uri);
        }
    }

    // Only where there is text to copy or a field to paste into, as in other desktop apps.
    private void OnContextMenuRequested(object? sender, ICoreWebView2ContextMenuRequestedEventArgs args)
    {
        using var target = args.ContextMenuTarget;
        args.Handled = target is not ({ IsEditable: true } or { HasSelection: true });
    }

    private void OnProcessFailed(object? sender, ICoreWebView2ProcessFailedEventArgs args)
    {
        Services.GetRequiredService<ILogger<WindowsBlazorWebView>>().LogError("A process of WebView2 ended: {Kind}.", args.ProcessFailedKind);

        // The page's own process, without which the window shows nothing.
        if (args.ProcessFailedKind is COREWEBVIEW2_PROCESS_FAILED_KIND.COREWEBVIEW2_PROCESS_FAILED_KIND_RENDER_PROCESS_EXITED)
        {
            webView?.Reload();
        }
    }

    private void OpenInBrowser(Uri uri)
    {
        if (OpensOutsideLinks is false) return;

        try
        {
            using var _ = Process.Start(new ProcessStartInfo { FileName = uri.AbsoluteUri, UseShellExecute = true });
        }
        catch (Win32Exception) { }
    }

    private void OnAcceleratorKeyPressed(object? sender, ICoreWebView2AcceleratorKeyPressedEventArgs args)
    {
        var keyEventArgs = new KeyEventArgs((Keys)args.VirtualKey | ModifierKeys);
        switch (args.KeyEventKind)
        {
            case COREWEBVIEW2_KEY_EVENT_KIND.COREWEBVIEW2_KEY_EVENT_KIND_KEY_DOWN or COREWEBVIEW2_KEY_EVENT_KIND.COREWEBVIEW2_KEY_EVENT_KIND_SYSTEM_KEY_DOWN:
                OnKeyDown(keyEventArgs);
                break;
            case COREWEBVIEW2_KEY_EVENT_KIND.COREWEBVIEW2_KEY_EVENT_KIND_KEY_UP or COREWEBVIEW2_KEY_EVENT_KIND.COREWEBVIEW2_KEY_EVENT_KIND_SYSTEM_KEY_UP:
                OnKeyUp(keyEventArgs);
                break;
        }
        args.Handled = keyEventArgs.Handled;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        controller?.Bounds = new RECT(0, 0, Width, Height);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        controller?.IsVisible = Visible;
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        controller?.MoveFocus(COREWEBVIEW2_MOVE_FOCUS_REASON.COREWEBVIEW2_MOVE_FOCUS_REASON_PROGRAMMATIC, throwOnError: false);
    }

    protected override void OnParentChanged(EventArgs e)
    {
        base.OnParentChanged(e);
        var form = FindForm();
        if (form == parentForm) return;

        parentForm?.LocationChanged -= OnParentFormMoved;
        parentForm = form;
        parentForm?.LocationChanged += OnParentFormMoved;
    }

    private void OnParentFormMoved(object? sender, EventArgs e) => controller?.NotifyParentWindowPositionChanged(throwOnError: false);

    // Paints nothing: WebView2 draws this area, and a WinForms paint under it flashes.
    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void Dispose(bool disposing)
    {
        if (disposing && manager is not null)
        {
            // The Razor components are disposed first, as their disposal may still call the page.
            var disposedManager = manager;
            manager = null;
            _ = dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    await disposedManager.DisposeAsync();
                }
                catch (Exception exp)
                {
                    Services.GetRequiredService<ILogger<WindowsBlazorWebView>>().LogError(exp, "Failed to dispose the Razor components.");
                }
                Dispose(disposing);
            });
            return;
        }

        if (disposing)
        {
            parentForm?.LocationChanged -= OnParentFormMoved;
            webViewEvents?.Dispose();
            controllerEvents?.Dispose();
            controller?.Close(throwOnError: false);
            webView?.Dispose();
            controller?.Dispose();
            environment?.Dispose();
        }

        base.Dispose(disposing);
    }

    private sealed class AutoCloseOnReadCompleteStream(Stream baseStream) : Stream
    {
        public override bool CanRead => baseStream.CanRead;
        public override bool CanSeek => baseStream.CanSeek;
        public override bool CanWrite => baseStream.CanWrite;
        public override long Length => baseStream.Length;
        public override long Position { get => baseStream.Position; set => baseStream.Position = value; }
        public override void Flush() => baseStream.Flush();
        public override long Seek(long offset, SeekOrigin origin) => baseStream.Seek(offset, origin);
        public override void SetLength(long value) => baseStream.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => baseStream.Write(buffer, offset, count);

        public override int Read(byte[] buffer, int offset, int count)
        {
            var bytesRead = baseStream.Read(buffer, offset, count);
            if (bytesRead == 0)
            {
                baseStream.Close();
            }
            return bytesRead;
        }
    }
}
