using System.Net;

namespace Bit.Fabric.LandingPage.Client.Infrastructure.Api;

/// <summary>bit Fabric's release notes, which the site's release notes page and its "New" pill read from the api.</summary>
public interface IReleaseNotesClient
{
    /// <summary>Every version with release notes, newest first.</summary>
    Task<ReleaseVersionDto[]> GetVersions(CancellationToken cancellationToken);

    /// <summary>A version's notes in <paramref name="language"/>; null for a version without notes.</summary>
    Task<ReleaseNotesDto?> GetNotes(string version, string? language, CancellationToken cancellationToken);

    /// <summary>The stories the site's "New" pill opens, in <paramref name="language"/>.</summary>
    Task<ReleaseStoriesDto?> GetStories(string? language, CancellationToken cancellationToken);
}

// [mirror] the api's release notes contract - keep in sync with:
// - src/Shared/Features/ReleaseNotes/IReleaseNotesController.cs
public sealed class ReleaseNotesClient([FromKeyedServices(LandingApi.HttpClientKey)] HttpClient api) : IReleaseNotesClient
{
    private const string Route = "api/v1/ReleaseNotes";

    public async Task<ReleaseVersionDto[]> GetVersions(CancellationToken cancellationToken)
    {
        return await api.GetFromJsonAsync($"{Route}/GetVersions/", LandingApiJsonContext.Default.ReleaseVersionDtoArray, cancellationToken) ?? [];
    }

    public async Task<ReleaseNotesDto?> GetNotes(string version, string? language, CancellationToken cancellationToken)
    {
        using var response = await api.GetAsync($"{Route}/GetNotes/{Uri.EscapeDataString(version)}?language={Uri.EscapeDataString(language ?? "")}", cancellationToken);

        if (response.StatusCode is HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync(LandingApiJsonContext.Default.ReleaseNotesDto, cancellationToken);
    }

    public Task<ReleaseStoriesDto?> GetStories(string? language, CancellationToken cancellationToken)
    {
        return api.GetFromJsonAsync($"{Route}/GetStories/?language={Uri.EscapeDataString(language ?? "")}", LandingApiJsonContext.Default.ReleaseStoriesDto, cancellationToken);
    }
}
