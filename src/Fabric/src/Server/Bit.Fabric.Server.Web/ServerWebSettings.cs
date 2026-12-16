using Bit.Fabric.Client.Core;
using Bit.Fabric.Client.Web;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Options;

namespace Bit.Fabric.Server.Web;

public partial class ServerWebSettings : ClientWebSettings
{
    /// <summary>
    /// Specifies the allowed origins for CORS requests, URLs returned after external sign-in and email confirmation, and permitted origins for Web Auth, as well as forwarded headers middleware in ASP.NET Core.
    /// Each entry may contain the <c>*</c> wildcard (e.g. <c>https://*.myapp.com</c>) so a single entry can trust every tenant subdomain.
    /// </summary>
    public string[] TrustedOrigins { get; set; } = [];
    [Required]
    public WebAppRenderOptions WebAppRender { get; set; } = default!;

    /// <summary>
    /// In a production environment, <see cref="ClientCoreSettings.ServerAddress"/> is usually set to  
    /// a URL like <c>https://api.myproject.com</c>, often secured behind a CDN or firewall.  
    /// However, during pre-rendering or in Blazor Server/Auto mode, the server calls the api itself, and through that
    /// address the api would take the server for the visitor. This setting gives those calls a local address of the api
    /// instead: the app host sets it in the Docker Compose project it publishes. On a host where the app has no fixed
    /// port of its own, such as IIS, give the api's site an http binding on a loopback port and set this to it, e.g.
    /// <c>http://127.0.0.1:8081/</c>.
    /// The calls made over it tell the api the visitor's ip and the scheme and host of <see cref="ClientCoreSettings.ServerAddress"/>,
    /// which the api takes from this server's address once its <c>ForwardedHeaders</c> trusts it, and the host once its
    /// <c>TrustedOrigins</c> lists its own public address.
    /// </summary>
    public string? ServerSideHttpClientBaseAddress { get; set; }

    /// <summary>What the one-line installers at /install.ps1 and /install.sh put on the visitor's computer.</summary>
    [ValidateObjectMembers]
    public InstallOptions Install { get; set; } = new();
}

public partial class InstallOptions
{
    /// <summary>The .NET SDK channel they install when the computer lacks it, the one the template targets.</summary>
    [Required, RegularExpression(@"^\d+\.\d+$")]
    public string SdkChannel { get; set; } = "10.0";

    /// <summary>The bit CLI version they install; empty for the newest one bit Fabric's release notes list that nuget.org has, a preview as well as a release. It goes into the scripts as it is, so only a version's characters are allowed.</summary>
    [RegularExpression(@"^[0-9A-Za-z.\-]*$")]
    public string? BitCliVersion { get; set; }
}

[OptionsValidator]
public partial class ServerWebSettingsValidator : IValidateOptions<ServerWebSettings>
{
}

public partial class WebAppRenderOptions
{
    [EditableSetting(nameof(AppStrings.AppSettingPrerenderEnabled), AppSettingGroup.Advanced, Description = nameof(AppStrings.AppSettingPrerenderEnabledDescription))]
    public bool PrerenderEnabled { get; set; }

    /// <summary>How the service worker loads the app, which App.razor passes to it in its url (See service-worker.published.js).</summary>
    [EditableSetting(nameof(AppStrings.AppSettingServiceWorkerMode), AppSettingGroup.Advanced, Description = nameof(AppStrings.AppSettingServiceWorkerModeDescription))]
    public ServiceWorkerMode ServiceWorkerMode { get; set; }

    public BlazorWebAppMode BlazorMode { get; set; }

    private BlazorWebAppMode EffectiveBlazorMode
    {
        get
        {
            var mode = BlazorMode;

            // When opening an .slnx/.slnf solutions in Visual Studio instead of .sln,
            // you can switch between to `DebugBlazorServer` configuration to have optimized build times during development.
            // If `DebugBlazorServer` is selected, `BlazorMode` will be set to `BlazorServer`
            // regardless of its value in appsettings.json
#if DebugBlazorServer
            mode = BlazorWebAppMode.BlazorServer;
#endif

            return mode;
        }
    }

    public IComponentRenderMode? RenderMode => GetRenderMode(PrerenderEnabled);

    /// <summary>
    /// What <c>?no-prerender</c> renders with: the configured mode, only without pre-rendering. It deliberately does
    /// NOT force WebAssembly - the flag says "skip pre-rendering", not "change how this app runs", and the shipped
    /// service worker requests the app shell with that flag on every published deployment.
    /// </summary>
    public IComponentRenderMode? NoPrerenderRenderMode => GetRenderMode(prerenderEnabled: false);

    private IComponentRenderMode? GetRenderMode(bool prerenderEnabled) => EffectiveBlazorMode switch
    {
        BlazorWebAppMode.BlazorAuto => new InteractiveAutoRenderMode(prerenderEnabled),
        BlazorWebAppMode.BlazorWebAssembly => new InteractiveWebAssemblyRenderMode(prerenderEnabled),
        BlazorWebAppMode.BlazorServer => new InteractiveServerRenderMode(prerenderEnabled),
        BlazorWebAppMode.BlazorSsr => null,
        _ => throw new NotImplementedException(),
    };
}

/// <summary>
/// The modes of bit Bswup's service worker. The modes that fetch the document need <see cref="WebAppRenderOptions.PrerenderEnabled"/>.
/// </summary>
public enum ServiceWorkerMode
{
    /// <summary>Starts at once and downloads what each page needs as it is opened.</summary>
    [Display(Name = nameof(AppStrings.ServiceWorkerModeNoPrerender))]
    NoPrerender,

    /// <summary>Shows the prerendered page on the first visit while the app downloads, and starts at once after that.</summary>
    [Display(Name = nameof(AppStrings.ServiceWorkerModeInitialPrerender))]
    InitialPrerender,

    /// <summary>Shows the prerendered page on every visit while the app starts, at the cost of a prerender each time.</summary>
    [Display(Name = nameof(AppStrings.ServiceWorkerModeAlwaysPrerender))]
    AlwaysPrerender,

    /// <summary>Downloads the whole app first, then runs it, offline too.</summary>
    [Display(Name = nameof(AppStrings.ServiceWorkerModeFullOffline))]
    FullOffline
}

/// <summary>
/// https://learn.microsoft.com/en-us/aspnet/core/blazor/components/render-modes#render-modes
/// </summary>
public enum BlazorWebAppMode
{
    BlazorAuto,
    BlazorServer,
    BlazorWebAssembly,
    /// <summary>
    /// Pre-rendering without interactivity
    /// </summary>
    BlazorSsr,
}
