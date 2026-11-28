namespace Boilerplate.Shared.Features.Diagnostic;

/// <summary>
/// How this deployment renders and caches its pages, for a monitor that judges whether they fit the app: the body of
/// <c>/healthz/settings/v1</c> (See MapAppHealthChecks), read with the same token as <c>/healthz/v1</c>. Never a
/// secret: a credential is only whether it is set. Its names and meanings stay as they are for as long as <c>v1</c>
/// is served; a change that would break a monitor reading them is a <c>v2</c> next to it.
/// <para>
/// Each server process answers for itself. A standalone api renders nothing, so its answer leaves the rendering
/// values null; Server.Web, which renders the pages, serves the same address for its own.
/// </para>
/// </summary>
public class MonitorSettingsDto
{
    /// <summary>
    /// <c>BlazorServer</c>, <c>BlazorWebAssembly</c>, <c>BlazorAuto</c> or <c>BlazorSsr</c> (static server rendering);
    /// null where this process renders no pages.
    /// </summary>
    public string? BlazorMode { get; set; }

    /// <summary>Whether a page's first response is its rendered html; null where this process renders no pages.</summary>
    public bool? PrerenderEnabled { get; set; }

    /// <summary>Whether this server keeps responses the app marks cacheable in its own output cache.</summary>
    public bool OutputCachingEnabled { get; set; }

    /// <summary>Whether this server lets a CDN in front of it, such as Cloudflare, keep the pages it marks cacheable.</summary>
    public bool CdnEdgeCachingEnabled { get; set; }

    /// <summary>
    /// Whether the app can purge Cloudflare's edge cache when the data behind a cached page changes: its api token and
    /// at least one zone id are set. Without it, a page kept at the edge stays stale until it expires.
    /// </summary>
    public bool CloudflareCachePurgeConfigured { get; set; }

    /// <summary>
    /// Where the service worker's list of the files it caches is, relative to the front end's address: every file the
    /// browser fetches to run the app, the WebAssembly ones included, with its hash. Null where this process serves no
    /// front end.
    /// </summary>
    public string? ServiceWorkerAssetsUrl { get; set; }
}
