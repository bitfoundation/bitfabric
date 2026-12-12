namespace Bit.Fabric.Shared.Features.Diagnostic;

/// <summary>
/// What is on and off in this deployment, for bit Fabric: the body of <c>/bitfabric/v1/settings</c> (See
/// <see cref="BitFabricPaths"/>), read with the same token as the health report. Never a secret: a credential is only
/// whether it is set. Its names and meanings stay as they are for as long as <c>v1</c> is served; a change that would
/// break a reader is a <c>v2</c> next to it. Every project made from the template has every field, whichever options it
/// was created with, so bit Fabric reads them all with one shape.
/// <para>
/// Each server process answers for itself. A standalone api renders nothing, so its <see cref="Rendering"/> values are
/// null; Server.Web serves the same address for its own, and the values only the api knows are null there.
/// </para>
/// </summary>
public class BitFabricSettingsDto
{
    public BitFabricTemplateSettingsDto Template { get; set; } = new();

    public BitFabricDeploymentSettingsDto Deployment { get; set; } = new();

    public BitFabricRenderingSettingsDto Rendering { get; set; } = new();

    public BitFabricCachingSettingsDto Caching { get; set; } = new();

    public BitFabricSecuritySettingsDto Security { get; set; } = new();

    public BitFabricLanguagesSettingsDto Languages { get; set; } = new();

    public BitFabricAppsSettingsDto Apps { get; set; } = new();

    public BitFabricTelemetrySettingsDto Telemetry { get; set; } = new();
}

/// <summary>What the project's <c>bit.json</c> records, as the build found it.</summary>
public class BitFabricTemplateSettingsDto
{
    /// <summary>The bit Bit.Fabric version the project was made from or last upgraded to; null when the build found no bit.json.</summary>
    public string? Version { get; set; }

    /// <summary>
    /// The options the project was created with, as <c>bit.json</c> names them and their values, such as
    /// <c>"multitenant": "True"</c>, <c>"signalR": "True"</c> or <c>"database": "PostgreSQL"</c>.
    /// </summary>
    public Dictionary<string, string> Options { get; set; } = [];
}

/// <summary>The build this instance runs. Under scale-out each instance answers for itself.</summary>
public class BitFabricDeploymentSettingsDto
{
    public string? Environment { get; set; }

    /// <summary>The app's version, as <c>Directory.Build.props</c> sets it.</summary>
    public string? ApplicationVersion { get; set; }

    /// <summary>The commit the build was made from; null for a Debug build, which leaves it out.</summary>
    public string? Commit { get; set; }

    /// <summary>When this instance started, in UTC: a deployment starts every instance anew, and so does a restart.</summary>
    public DateTimeOffset StartedAt { get; set; }

    /// <summary>The .NET the process runs on, such as <c>11.0.0</c>.</summary>
    public string? DotnetVersion { get; set; }
}

public class BitFabricRenderingSettingsDto
{
    /// <summary>
    /// <c>BlazorServer</c>, <c>BlazorWebAssembly</c>, <c>BlazorAuto</c> or <c>BlazorSsr</c> (static server rendering);
    /// null where this process renders no pages.
    /// </summary>
    public string? BlazorMode { get; set; }

    /// <summary>Whether a page's first response is its rendered html; null where this process renders no pages.</summary>
    public bool? PrerenderEnabled { get; set; }

    /// <summary>
    /// Where the service worker's list of the files it caches is, relative to the front end's address: every file the
    /// browser fetches to run the app, the WebAssembly ones included, with its hash. Null where this process serves no
    /// front end.
    /// </summary>
    public string? ServiceWorkerAssetsUrl { get; set; }
}

public class BitFabricCachingSettingsDto
{
    /// <summary>Whether this server keeps responses the app marks cacheable in its own output cache.</summary>
    public bool OutputCachingEnabled { get; set; }

    /// <summary>Whether this server lets a CDN in front of it, such as Cloudflare, keep the pages it marks cacheable.</summary>
    public bool CdnEdgeCachingEnabled { get; set; }

    /// <summary>
    /// Whether the app can purge Cloudflare's edge cache when the data behind a cached page changes: its api token and
    /// at least one zone id are set. Without it, a page kept at the edge stays stale until it expires.
    /// </summary>
    public bool CloudflareCachePurgeConfigured { get; set; }
}

public class BitFabricSecuritySettingsDto
{
    /// <summary>The Strict-Transport-Security header this server sends over https; null when it sends none.</summary>
    public string? StrictTransportSecurity { get; set; }

    /// <summary>
    /// The Content-Security-Policy header this server sends with a response that sets none of its own. The app's pages
    /// add a stricter one in their html (See the ContentSecurityPolicy component).
    /// </summary>
    public string? ContentSecurityPolicy { get; set; }

    /// <summary>The rate limit policies this server's endpoints are under, such as <c>identity</c>; empty when none is.</summary>
    public string[] RateLimitPolicies { get; set; } = [];

    /// <summary>Whether every signed-in request needs a session that signed in with two factor.</summary>
    public bool TwoFactorRequired { get; set; }

    /// <summary>Whether users can sign in with a passkey; null where this process serves no sign-in.</summary>
    public bool? PasskeysEnabled { get; set; }

    /// <summary>Whether anyone can create an account; null where this process serves no sign-in.</summary>
    public bool? SignUpOpen { get; set; }
}

public class BitFabricLanguagesSettingsDto
{
    /// <summary>The cultures the app is offered in, such as <c>en-US</c>; empty when it runs culture-invariant.</summary>
    public string[] Supported { get; set; } = [];

    public string? Default { get; set; }
}

/// <summary>The app's native apps, as the deployment knows them.</summary>
public class BitFabricAppsSettingsDto
{
    /// <summary>The app's id on the App Store, the number in <c>apps.apple.com/app/id...</c>; null when it isn't set.</summary>
    public string? AppStoreId { get; set; }

    /// <summary>The app's package name on Google Play, such as <c>com.example.app</c>; null when it isn't set.</summary>
    public string? GooglePlayId { get; set; }

    /// <summary>The app's product id on the Microsoft Store; null when it isn't set.</summary>
    public string? MicrosoftStoreId { get; set; }

    /// <summary>
    /// Below these, an app is told to update before it may go on (See ForceUpdate); null where no app can be below it,
    /// and where this process serves no api.
    /// </summary>
    public string? MinimumAndroidVersion { get; set; }

    public string? MinimumIosVersion { get; set; }

    public string? MinimumMacOSVersion { get; set; }

    public string? MinimumWindowsVersion { get; set; }

    /// <summary>Null here, since bit Fabric has no Linux app; a project made from the template may have one.</summary>
    public string? MinimumLinuxVersion { get; set; }

    public string? MinimumWebVersion { get; set; }
}

public class BitFabricTelemetrySettingsDto
{
    /// <summary>
    /// The share of ordinary logs and fast successful spans this server exports, between 0 and 1. Unexpected errors and
    /// spans slower than a second are always exported.
    /// </summary>
    public double SamplingRatio { get; set; }

    /// <summary>
    /// How many logs the Aspire dashboard next to the deployment keeps, dropping the oldest first: it keeps a number of
    /// them rather than a period. Null without a dashboard.
    /// </summary>
    public int? DashboardMaxLogCount { get; set; }

    /// <summary>How many traces the Aspire dashboard keeps, dropping the oldest first; null without a dashboard.</summary>
    public int? DashboardMaxTraceCount { get; set; }

    public bool OtlpExporterConfigured { get; set; }

    public bool AzureMonitorConfigured { get; set; }

    public bool SentryConfigured { get; set; }
}
