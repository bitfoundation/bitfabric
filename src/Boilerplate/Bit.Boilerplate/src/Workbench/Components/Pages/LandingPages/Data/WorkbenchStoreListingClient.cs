using Boilerplate.LandingPage.Client.Infrastructure.Services;

namespace Boilerplate.Workbench.Components.Pages.LandingPages.Data;

/// <summary>The App Store's rating of a landing page's app: a sample one instead of Apple's own, so a site shows its stars as soon as it names its app.</summary>
public class WorkbenchStoreListingClient : IStoreListingClient
{
    public Task<StoreListing?> GetAppStoreListingAsync(string appleAppId, CancellationToken cancellationToken) =>
        Task.FromResult<StoreListing?>(new() { AverageRating = 4.7, RatingCount = 1204, Url = $"https://apps.apple.com/app/id{appleAppId}" });
}
