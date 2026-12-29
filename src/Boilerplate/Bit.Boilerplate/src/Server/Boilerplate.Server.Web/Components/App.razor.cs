using System.Text.Encodings.Web;
using Boilerplate.Client.Web;
using Boilerplate.Client.Core;
using Boilerplate.Client.Core.Components.Layout;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Rendering;

namespace Boilerplate.Server.Web.Components;

public partial class App
{
    [CascadingParameter] public HttpContext HttpContext { get; set; } = default!;

    [AutoInject] ServerWebSettings serverWebSettings = default!;
    [AutoInject] AbsoluteServerAddressProvider absoluteServerAddress = default!;
    [AutoInject] ClientCoreSettings clientCoreSettings = default!;
    [AutoInject] IConfiguration configuration = default!;

    protected override void OnInitialized()
    {
        base.OnInitialized();

        if (AppEnvironment.IsDevelopment() is false)
        {
            HttpContext.Response.Headers.ContentSecurityPolicy = $"{ContentSecurityPolicy.BuildCspString(clientCoreSettings, absoluteServerAddress, configuration)} frame-ancestors 'self';";
            HttpContext.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin-allow-popups";
        }

        // Not written when the response is headed for a shared cache: a Set-Cookie of ANY name makes a CDN refuse to
        // cache the whole response (Cloudflare answers cf-cache-status: BYPASS), which would cost every pre-rendered
        // page its edge entry. The client persists the same cookie right after boot instead - See
        // CultureService.PersistCurrentCulture.
        if (CultureInfoManager.InvariantGlobalization is false && HttpContext?.IsSharedResponseCacheEnabled() is false)
        {
            HttpContext.Response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
                                                CookieRequestCultureProvider.MakeCookieValue(new(CultureInfo.CurrentUICulture)),
                                                new() { IsEssential = true });
        }
    }

    /// <summary>
    /// Stores the whole app's values the web client reads, as <see cref="SavedAppSettingsService"/> does. Written even when
    /// there are none, so a value reset since the last visit is gone, unless the app fetched them since this page was rendered.
    /// </summary>
    private string SavedClientValuesScript()
    {
        var values = configuration.SavedAppSettings?.ValuesOf<ClientWebSettings>() ?? [];
        var json = JsonSerializer.Serialize(values, AppJsonContext.Default.DictionaryStringString);

        return $"if (!(localStorage.getItem('{SavedAppSettingsService.FetchedOnStorageKey}') > {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()})) localStorage.setItem('{SavedAppSettingsService.StorageKey}', '{JavaScriptEncoder.Default.Encode(json)}');";
    }
}

/// <summary>
/// Streaming pre-rendering improves user experience (UX) and overall application performance. 
/// However, it prevents search engines from indexing pre-rendered dynamic content and is incompatible with response caching.  
/// To mitigate this, conditional logic in App.razor utilizes <see cref="HttpRequestExtensions.IsStreamPrerenderingSuppressed"/>  
/// to disable streaming in those scenarios.
/// </summary>
[StreamRendering(enabled: true)]
public class StreamRenderingEnabledContainer : ComponentBase
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.AddContent(0, ChildContent);
    }
}

/// <summary>
/// <inheritdoc cref="StreamRenderingEnabledContainer"/>
/// </summary>
[StreamRendering(enabled: false)]
public class StreamRenderingDisabledContainer : ComponentBase
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.AddContent(0, ChildContent);
    }
}
