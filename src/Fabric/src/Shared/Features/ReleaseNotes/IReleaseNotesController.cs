// [mirror] the api's release notes contract - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Client/Infrastructure/Api/ReleaseNotesClient.cs
using Bit.Fabric.Shared.Features.ReleaseNotes.Dtos;

namespace Bit.Fabric.Shared.Features.ReleaseNotes;

/// <summary>
/// bit Fabric's release notes, for anyone: the versions that have them, a version's highlights in English or Persian, and
/// the site's stories (bitfabric-internal/specs/home-page.md, "The release notes").
/// </summary>
[Route("api/v1/[controller]/[action]/")]
public interface IReleaseNotesController : IAppController
{
    /// <summary>Every version with release notes, newest first: a stable version comes after every prerelease of it.</summary>
    [HttpGet]
    Task<ReleaseVersionDto[]> GetVersions(CancellationToken cancellationToken);

    /// <summary>
    /// A version's notes in <paramref name="language"/>, a language or culture name: Persian for fa, English for any other.
    /// A version without notes answers 404.
    /// </summary>
    [HttpGet("{version}{?language}")]
    Task<ReleaseNotesDto> GetNotes(string version, string? language, CancellationToken cancellationToken);

    /// <summary>
    /// The stories the site's "New" pill opens, the most important things of bit Fabric's major version in order, in
    /// <paramref name="language"/>: Persian for fa, English for any other.
    /// </summary>
    [HttpGet("{?language}")]
    Task<ReleaseStoriesDto> GetStories(string? language, CancellationToken cancellationToken);

    /// <summary>
    /// The highest version of each NuGet package a bit Boilerplate version brings, per .NET version, which bit outdated moves a
    /// project's packages from bit Boilerplate no higher than. A version without them answers 404.
    /// </summary>
    [HttpGet("{version}")]
    Task<PackageCapsDto> GetPackageCaps(string version, CancellationToken cancellationToken);
}
