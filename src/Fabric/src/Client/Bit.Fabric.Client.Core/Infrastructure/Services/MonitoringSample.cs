using System.Runtime.CompilerServices;
using Bit.Fabric.Client.Samples.Monitoring;
using Microsoft.AspNetCore.Components.WebAssembly.Services;

namespace Bit.Fabric.Client.Core.Infrastructure.Services;

// Each call reads who is signed in as it is then, and keeps nothing, so there's no state to go stale (BL0013).
#pragma warning disable BL0013

/// <summary>
/// The sample project a visitor sees on the projects page and opens with every tab, as a team with no project yet does
/// under "Add your first app" (bitfabric-internal/specs/monitoring.md, The projects page). It is Bit.Fabric.Client.Samples,
/// which the browser downloads the first time it's needed. The monitoring controllers the pages inject hand it their calls
/// while it <see cref="Answers"/> (See MonitoringSampleSwitches), so the pages draw it with their own markup.
/// </summary>
public partial class MonitoringSample
{
    /// <summary>The key the api's own client of each switched controller is registered under.</summary>
    public const string ApiKey = "api";

    /// <summary>The sample project's id: a constant of the samples, so reading it loads nothing.</summary>
    public static readonly Guid ProjectId = Guid.Parse(MonitoringSamples.VisitorProjectId);

    private static readonly string[] assemblies = ["Bit.Fabric.Client.Samples.wasm"];

    [AutoInject] private LazyAssemblyLoader lazyAssemblyLoader = default!;
    [AutoInject] private TimeZoneService timeZoneService = default!;
    [AutoInject] private AuthenticationStateProvider authenticationStateProvider = default!;
    [AutoInject] private NavigationManager navigationManager = default!;

    private readonly SemaphoreSlim loading = new(1, 1);

    /// <summary>The samples' controllers, typed as an object so this class loads nothing of the samples before they're downloaded.</summary>
    private object? controllers;

    /// <summary>Whether the sample answers now: nobody is signed in, or the page open is the sample project's.</summary>
    public async Task<bool> Answers()
        => IsSamplePage() || (await authenticationStateProvider.GetAuthenticationStateAsync()).User.IsAuthenticated() is false;

    /// <summary>
    /// The sample's own page, <c>/projects/&lt;its id&gt;</c>, in any language. A call made where no page is open, such as a
    /// test calling the controllers directly, finds the navigation manager not initialized: it isn't the sample's page then.
    /// </summary>
    public bool IsSamplePage()
    {
        try
        {
            return new Uri(navigationManager.Uri).AbsolutePath.Contains($"{PageUrls.Projects}/{ProjectId}", StringComparison.OrdinalIgnoreCase);
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>One of the sample's own status pages, which the app serves from the sample to anyone (See PublicStatusSwitch).</summary>
    public static bool IsSampleStatusPage(string? slug) => slug is MonitoringSamples.VisitorStatusSlug or MonitoringSamples.VisitorTestStatusSlug;

    /// <summary>The sample's stand-in of <typeparamref name="TController"/>, the samples downloaded first if they aren't yet.</summary>
    public async Task<TController> Get<TController>() where TController : class
    {
        await Load();
        return (TController)ControllerOf(typeof(TController));
    }

    /// <summary>A file the pages download by address from the sample, such as its history as CSV; null for any other address.</summary>
    public async Task<(byte[] Content, string ContentType, string FileName)?> Export(string path)
    {
        await Load();
        return ExportOf(path);
    }

    private async Task Load()
    {
        if (controllers is not null)
            return;

        await loading.WaitAsync();

        try
        {
            if (controllers is not null)
                return;

            if (AppPlatform.IsAot is false)
            {
                await lazyAssemblyLoader.LoadAssembliesAsync(assemblies);
            }

            controllers = Create();
        }
        finally
        {
            loading.Release();
        }
    }

    // The samples' types are named only in the methods below, which run once the samples are downloaded.

    [MethodImpl(MethodImplOptions.NoInlining)]
    private object Create() => new MonitoringSampleControllers(() => timeZoneService.CurrentTimeZone, authenticationStateProvider);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private object ControllerOf(Type controller) => ((MonitoringSampleControllers)controllers!).Get(controller);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private (byte[] Content, string ContentType, string FileName)? ExportOf(string path) => ((MonitoringSampleControllers)controllers!).Export(path);
}
