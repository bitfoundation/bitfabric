namespace Bit.Fabric.Client.Core.Components;

public partial class Routes : ComponentBase, IDisposable
{
    [Parameter] public Type? Layout { get; set; }

    [AutoInject] private PubSubService pubSubService { get; set; } = default!;
    [AutoInject] private IBrouter brouter { get; set; } = default!;

    /// <summary>
    /// The @key of the whole component tree: bumping it throws the current tree away and builds a fresh one. A plain
    /// counter rather than the value behind the restart, so anything can ask for one without this component knowing
    /// what changed, and two different changes never collide on the same key.
    /// </summary>
    private int softRestartKey = 1;
    private Action? unsubscribeSoftRestart;

    protected override void OnInitialized()
    {
        // Here rather than in AppClientCoordinator, which every soft restart builds again.
        if (RendererInfo.IsInteractive)
        {
            SiteMetrics.AppSessionStarted();
        }

        unsubscribeSoftRestart = pubSubService.Subscribe(ClientAppMessages.SOFT_RESTART, _ => InvokeAsync(() =>
        {
            brouter.ClearLoaderCache();

            softRestartKey++;
            StateHasChanged();
        }));

        base.OnInitialized();
    }

    public void Dispose()
    {
        unsubscribeSoftRestart?.Invoke();
        unsubscribeSoftRestart = null;
        GC.SuppressFinalize(this);
    }

    [AutoInject]
    IServiceProvider? serviceProvider
    {
        set
        {
            if (value is not null)
            {
                currentServiceProvider = value;
                ServiceProviderReady.TrySetResult();
            }
        }
        get;
    }
    private static IServiceProvider? currentServiceProvider
    {
        get
        {
            if (AppPlatform.IsBlazorHybridOrBrowser is false)
                throw new InvalidOperationException();

            return field;
        }
        set;
    }
    private static TaskCompletionSource ServiceProviderReady = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Android can close the app's window and keep its process. A link that opens the next window calls this first, to wait
    /// for that window's pages instead of opening in the ones that are gone.
    /// </summary>
    public static void WaitForNewWindow() => ServiceProviderReady = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static bool startedByLink;

    /// <summary>
    /// Whether a link to another page started the app. The start page, where the app opens, asks this once: its own way on
    /// would take the link's page away.
    /// </summary>
    public static bool TakeStartedByLink() => Interlocked.Exchange(ref startedByLink, false);

    public static async Task OpenUniversalLink(string url, bool forceLoad = false, bool replace = false)
    {
        if (Uri.IsAppRelativeUrl(url, requireLeadingSlash: false) is false)
        {
            url = PageUrls.Home;
        }

        if (ServiceProviderReady.Task.IsCompleted is false && new Uri(new Uri("https://app"), url).GetPath() is not PageUrls.Home)
        {
            startedByLink = true;
        }

        await ServiceProviderReady.Task;

        var navigationManager = currentServiceProvider!.GetRequiredService<NavigationManager>();

        var culture = CultureInfoManager.InvariantGlobalization ? null : navigationManager.ToAbsoluteUri(url).GetCulture();

        navigationManager.NavigateTo(url, forceLoad, replace);

        if (string.IsNullOrWhiteSpace(culture) is false
            && string.Equals(culture, CultureInfo.CurrentUICulture.Name, StringComparison.InvariantCultureIgnoreCase) is false)
        {
            await currentServiceProvider!.GetRequiredService<CultureService>().ChangeCulture(culture);
        }
    }
}

/// <summary>
/// This class is only a workaround for limitations we faced in razor files inside .NET project templates.
/// You could simply delete it in your own project and use the base class directly in AppRoutes.razor file.
/// </summary>
public class AppRouter :
    global::Bit.Brouter.Brouter
{ }
