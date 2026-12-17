using Bit.Fabric.Server.Shared.Features.ReleaseNotes;
using Bit.Fabric.Shared.Features.ReleaseNotes;
using Bit.Fabric.Shared.Features.ReleaseNotes.Dtos;

namespace Bit.Fabric.Server.Api.Features.ReleaseNotes;

/// <summary>
/// bit Fabric's release notes, for anyone, from <see cref="ReleaseNotesCatalog"/> and <see cref="ReleaseStoriesCatalog"/>: what
/// the site's page per version and its stories show. They change only with a deployment, so they are kept as long as a page is.
/// </summary>
[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]"), AllowAnonymous]
public partial class ReleaseNotesController : AppControllerBase, IReleaseNotesController
{
    [HttpGet]
    [AppResponseCache(SharedMaxAge = 3600 * 24, MaxAge = 60 * 5, UserAgnostic = true)]
    public Task<ReleaseVersionDto[]> GetVersions(CancellationToken cancellationToken)
        => Task.FromResult<ReleaseVersionDto[]>([.. ReleaseNotesCatalog.All.Select(ReleaseNotesCatalog.ToVersionDto)]);

    [HttpGet("{version}")]
    [AppResponseCache(SharedMaxAge = 3600 * 24, MaxAge = 60 * 5, UserAgnostic = true)]
    public Task<ReleaseNotesDto> GetNotes(string version, string? language, CancellationToken cancellationToken)
    {
        var notes = ReleaseNotesCatalog.Find(version)
            ?? throw new ResourceNotFoundException().WithData("Reason", "No release notes for this version.");

        return Task.FromResult(ReleaseNotesCatalog.ToNotesDto(notes, language));
    }

    [HttpGet]
    [AppResponseCache(SharedMaxAge = 3600 * 24, MaxAge = 60 * 5, UserAgnostic = true)]
    public Task<ReleaseStoriesDto> GetStories(string? language, CancellationToken cancellationToken)
        => Task.FromResult(ReleaseStoriesCatalog.ToDto(language));

    [HttpGet("{version}")]
    [AppResponseCache(SharedMaxAge = 3600 * 24, MaxAge = 60 * 5, UserAgnostic = true)]
    public Task<PackageCapsDto> GetPackageCaps(string version, CancellationToken cancellationToken)
        => Task.FromResult(PackageCapsCatalog.Find(version)
            ?? throw new ResourceNotFoundException().WithData("Reason", "No package caps for this version."));
}
