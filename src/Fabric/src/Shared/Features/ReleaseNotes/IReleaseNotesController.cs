using Bit.Fabric.Shared.Features.ReleaseNotes.Dtos;

namespace Bit.Fabric.Shared.Features.ReleaseNotes;

/// <summary>
/// bit Fabric's release notes, for anyone: the versions that have them, and a version's highlights in English or Persian
/// (bitfabric-internal/specs/home-page.md, "The release notes").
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

    /// <summary>The notes of the newest stable version, as GitHub calls its newest stable release Latest.</summary>
    [HttpGet("{?language}")]
    Task<ReleaseNotesDto> GetLatest(string? language, CancellationToken cancellationToken);

    /// <summary>
    /// The highest version of each NuGet package a bit Boilerplate version brings, per .NET version, which bit outdated moves a
    /// project's packages from bit Boilerplate no higher than. A version without them answers 404.
    /// </summary>
    [HttpGet("{version}")]
    Task<PackageCapsDto> GetPackageCaps(string version, CancellationToken cancellationToken);
}
