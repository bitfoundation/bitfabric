using Boilerplate.Shared.Features.Statistics;

namespace Boilerplate.Client.Core.Components.Common;

/// <summary>
/// The template's downloads on nuget.org and the stars of bit Fabric's and bit platform's repositories on GitHub. They load
/// once the page shows, as none of them matters to search engines, and one that can't be loaded shows a dash.
/// </summary>
public partial class BuiltWithCard
{
    // The template's own package, in two parts so that bit new, which renames the template's name everywhere, leaves it alone.
    private const string PackageId = "Bit.Boiler" + "plate";

    [AutoInject] private IStatisticsController statisticsController = default!;

    private bool isLoading = true;
    private Datum? package;
    private int? bitFabricStars;
    private int? bitPlatformStars;

    private (string IconName, string Label, string Detail, int? Value, string Url)[] Stats =>
    [
        (BitIconName.Download, "Downloads", package is null ? "On nuget.org" : $"Version {package.Version} on nuget.org", package?.TotalDownloads, $"https://www.nuget.org/packages/{PackageId}"),
        (BitIconName.FavoriteStar, "bit Fabric stars", "On GitHub", bitFabricStars, "https://github.com/bitfoundation/bitfabric"),
        (BitIconName.FavoriteStar, "bit platform stars", "On GitHub", bitPlatformStars, "https://github.com/bitfoundation/bitplatform")
    ];

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        // GetNugetStats goes through the app's server, which caches it; GetGitHubStats calls GitHub's API from the client.
        await Task.WhenAll(
            OrNull(async () => package = (await statisticsController.GetNugetStats(PackageId, CurrentCancellationToken)).Data?.FirstOrDefault()),
            OrNull(async () => bitFabricStars = (await statisticsController.GetGitHubStats("bitfabric", CurrentCancellationToken)).StargazersCount),
            OrNull(async () => bitPlatformStars = (await statisticsController.GetGitHubStats("bitplatform", CurrentCancellationToken)).StargazersCount));

        isLoading = false;
        StateHasChanged();
    }

    /// <summary>The numbers are a nicety of the page, so one that can't be loaded shows a dash rather than an error.</summary>
    private static async Task OrNull(Func<Task> load)
    {
        try
        {
            await load();
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
        }
    }
}
