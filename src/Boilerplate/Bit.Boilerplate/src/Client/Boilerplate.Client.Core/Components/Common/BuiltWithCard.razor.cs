using Boilerplate.Shared.Features.Statistics;

namespace Boilerplate.Client.Core.Components.Common;

public partial class BuiltWithCard
{
    // Split, so bit new's rename leaves it alone.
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

        await Task.WhenAll(
            OrNull(async () => package = (await statisticsController.GetNugetStats(PackageId, CurrentCancellationToken)).Data?.FirstOrDefault()),
            OrNull(async () => bitFabricStars = (await statisticsController.GetGitHubStats("bitfabric", CurrentCancellationToken)).StargazersCount),
            OrNull(async () => bitPlatformStars = (await statisticsController.GetGitHubStats("bitplatform", CurrentCancellationToken)).StargazersCount));

        isLoading = false;
        StateHasChanged();
    }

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
