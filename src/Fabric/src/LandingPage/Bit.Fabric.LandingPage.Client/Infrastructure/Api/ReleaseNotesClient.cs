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

    /// <summary>What an answer may take: the server waits for it while it makes a page, and a page without it is better than none.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    /// <summary>The stories last read: they change with a release, and every move to the home page or the wizard asks for them again.</summary>
    private (string? Language, ReleaseStoriesDto Stories)? kept;

    public async Task<ReleaseVersionDto[]> GetVersions(CancellationToken cancellationToken)
    {
        using var limited = Limited(cancellationToken);

        return await api.GetFromJsonAsync($"{Route}/GetVersions/", LandingApiJsonContext.Default.ReleaseVersionDtoArray, limited.Token) ?? [];
    }

    public async Task<ReleaseNotesDto?> GetNotes(string version, string? language, CancellationToken cancellationToken)
    {
        using var limited = Limited(cancellationToken);
        using var response = await api.GetAsync($"{Route}/GetNotes/{Uri.EscapeDataString(version)}?language={Uri.EscapeDataString(language ?? "")}", limited.Token);

        if (response.StatusCode is HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync(LandingApiJsonContext.Default.ReleaseNotesDto, limited.Token);
    }

    public async Task<ReleaseStoriesDto?> GetStories(string? language, CancellationToken cancellationToken)
    {
        if (kept is { } last && last.Language == language)
            return last.Stories;

        using var limited = Limited(cancellationToken);
        var stories = await api.GetFromJsonAsync($"{Route}/GetStories/?language={Uri.EscapeDataString(language ?? "")}", LandingApiJsonContext.Default.ReleaseStoriesDto, limited.Token);
        kept = stories is null ? null : (language, stories);

        return stories;
    }

    private static CancellationTokenSource Limited(CancellationToken cancellationToken)
    {
        var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(Limit);

        return limited;
    }
}
