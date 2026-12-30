using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Bit.Fabric.Server.Api.Features.Growth;
using Bit.Fabric.Server.Api.Features.Licensing.Models;
using Bit.Fabric.Server.Api.Features.Projects;
using Bit.Fabric.Server.Api.Features.Projects.Models;
using Bit.Fabric.Shared.Features.Licensing;
using Bit.Fabric.Shared.Features.Licensing.Dtos;
using Microsoft.AspNetCore.RateLimiting;

namespace Bit.Fabric.Server.Api.Features.Licensing;

/// <summary>
/// Projects' trials and licenses (bitfabric-internal/specs/product.md, A License belongs to a Team). A trial is the
/// codebase's, by the id in its bit.json, and needs no sign-in; a license is a team's, for its project of that id. Every
/// query here names its team itself, ignoring the tenant filter: a trial and a claim come from bit CLI with no session, and
/// the license page and the Licenses page reach every team of the signed-in account, not only the one it is signed into.
/// </summary>
[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
public partial class LicenseController : AppControllerBase, ILicenseController
{
    [AutoInject] private LicenseSigner signer = default!;

    [AutoInject] private ProjectLicenses projectLicenses = default!;

    [AutoInject] private FreeLicenses freeLicenses = default!;

    [HttpPost, AllowAnonymous, EnableRateLimiting(RateLimitOptionsExtensions.LICENSE_TRIAL)]
    public async Task<LicenseResponseDto> Trial(TrialLicenseRequestDto request, CancellationToken cancellationToken)
    {
        var (name, commit) = Validate(request.Project, request.Name, request.Commit);

        if (await DbContext.ProjectTrials.AsNoTracking().FirstOrDefaultAsync(trial => trial.Id == request.Project, cancellationToken) is { } existing)
            return new() { License = existing.Document };

        // A project licensed before it ever had a trial, through the license page and bit license, gets none afterwards.
        if (await DbContext.IssuedLicenses.IgnoreQueryFilters().AnyAsync(license => license.Project!.BitProjectId == request.Project, cancellationToken))
            throw new ConflictException(Localizer[nameof(AppStrings.LicenseProjectAlreadyLicensed)]);

        // A codebase gets one trial, by its first commit, whatever id its bit.json names.
        if (await DbContext.ProjectTrials.AnyAsync(trial => trial.FirstCommit == commit, cancellationToken)
            || await DbContext.IssuedLicenses.IgnoreQueryFilters().AnyAsync(license => license.FirstCommit == commit, cancellationToken))
        {
            // The same project asked twice at once, as a CI matrix's first run does, and the other request saved first.
            if (await DbContext.ProjectTrials.AsNoTracking().FirstOrDefaultAsync(trial => trial.Id == request.Project, cancellationToken) is { } saved)
                return new() { License = saved.Document };

            throw new ConflictException(Localizer[nameof(AppStrings.LicenseRepositoryHadItsTrial)]);
        }

        var now = LicenseSigner.ToSeconds(TimeProvider.GetUtcNow());
        var expires = now.AddDays(AppSettings.Licensing.TrialDays);

        var options = OptionsOf(request.Options);

        var trial = new ProjectTrial
        {
            Id = request.Project,
            Name = name,
            FirstCommit = commit,
            IssuedOn = now,
            ExpiresOn = expires,
            Document = signer.Sign(request.Project, name, commit, LicenseSigner.TrialPlan, holder: "", now, expires),
            // Kept only to count CI's trials apart: the trial above is the same with it or without it.
            Ci = string.IsNullOrWhiteSpace(request.Ci) ? null : request.Ci.Trim(),
            Options = options,
            // Only with the options, which bit CLI sends while its telemetry is on: the country Cloudflare saw the request come from.
            Country = options is null ? null : CountryOf(Request.Headers["cf-ipcountry"]),
            CliVersion = VersionOf(request.CliVersion),
            TemplateVersion = VersionOf(request.TemplateVersion)
        };

        await DbContext.ProjectTrials.AddAsync(trial, cancellationToken);

        try
        {
            await DbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The same project asked twice at once: the first one's trial is the project's.
            DbContext.Entry(trial).State = EntityState.Detached;

            var raced = await DbContext.ProjectTrials.AsNoTracking().FirstOrDefaultAsync(other => other.Id == request.Project, cancellationToken);

            if (raced is null)
                throw;

            return new() { License = raced.Document };
        }

        GrowthMetrics.TrialStarted(trial);

        return new() { License = trial.Document };
    }

    [HttpPost, Authorize]
    public async Task<IssuedLicenseDto> Issue(IssueLicenseRequestDto request, CancellationToken cancellationToken)
    {
        var (name, commit) = Validate(request.Project, request.Name, request.Commit);
        var code = request.Code?.Trim();

        if (string.IsNullOrEmpty(code) is false && OneTimeCode().IsMatch(code) is false)
            throw new BadRequestException(Localizer[nameof(AppStrings.LicenseCodeNotFromBit)]);

        var userId = User.GetUserId();

        // Only a team the account has joined, whichever team it is signed into now.
        var team = await TeamsOf(userId).FirstOrDefaultAsync(team => team.Id == request.TeamId, cancellationToken)
            ?? throw new BadRequestException(Localizer[nameof(AppStrings.LicensePickATeam)]);

        var now = LicenseSigner.ToSeconds(TimeProvider.GetUtcNow());

        var project = await DbContext.Projects.IgnoreQueryFilters()
            .FirstOrDefaultAsync(project => project.TenantId == team.Id && project.BitProjectId == request.Project, cancellationToken);

        // What the business numbers tell of this License (See GrowthMetrics.LicenseIssued): the team's project before it, and
        // the codebase's Trial.
        var newProject = project is null;
        var licensedBefore = project is { } known && await DbContext.IssuedLicenses.IgnoreQueryFilters().AnyAsync(license => license.ProjectId == known.Id, cancellationToken);
        var trial = await DbContext.ProjectTrials.AsNoTracking().FirstOrDefaultAsync(row => row.Id == request.Project, cancellationToken);

        // Every license is free today, so a project licensed before takes none of the account's free licenses.
        if (licensedBefore is false)
        {
            var licenses = await freeLicenses.Allowed(userId, cancellationToken);
            var used = await freeLicenses.Used(userId, cancellationToken);

            // The account's own project in another of its teams is no second one.
            if (licenses is not AppClaimTypes.UNLIMITED_FREE_LICENSES && used.Length >= licenses && used.Contains(request.Project) is false)
                throw new ConflictException(licenses is 1
                    ? Localizer[nameof(AppStrings.LicenseFreeLicenseUsed)]
                    : Localizer[nameof(AppStrings.LicenseFreeLicensesUsed), licenses]);
        }

        if (project is null)
        {
            project = new Project
            {
                Id = Guid.CreateSequentialGuid(),
                TenantId = team.Id,
                Name = name,
                BitProjectId = request.Project,
                CreatedOn = now
            };
            await DbContext.Projects.AddAsync(project, cancellationToken);
        }

        var holder = team.Title ?? "";
        var expires = now.AddDays(AppSettings.Licensing.FreeDays);
        var options = OptionsOf(request.Options);

        var license = new IssuedLicense
        {
            Id = Guid.CreateSequentialGuid(),
            TenantId = team.Id,
            ProjectId = project.Id,
            IssuedByUserId = userId,
            Plan = LicenseSigner.FreePlan,
            FirstCommit = commit,
            IssuedOn = now,
            ExpiresOn = expires,
            Document = signer.Sign(request.Project, name, commit, LicenseSigner.FreePlan, holder, now, expires),
            ClaimCodeHash = string.IsNullOrEmpty(code) ? null : Hash(code),
            ClaimExpiresOn = string.IsNullOrEmpty(code) ? null : now + AppSettings.Licensing.ClaimCodeLifetime,
            CliVersion = VersionOf(request.CliVersion),
            TemplateVersion = VersionOf(request.TemplateVersion),
            Options = options,
            Country = options is null ? null : CountryOf(Request.Headers["cf-ipcountry"])
        };

        await DbContext.IssuedLicenses.AddAsync(license, cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);

        GrowthMetrics.LicenseIssued(license, newProject, licensedBefore, trial);

        return new()
        {
            License = license.Document,
            ProjectName = name,
            Plan = license.Plan,
            Holder = holder,
            IssuedOn = license.IssuedOn,
            ExpiresOn = license.ExpiresOn,
            ProjectId = project.Id
        };
    }

    [HttpGet, Authorize]
    public Task<List<LicenseTeamDto>> GetTeams([FromQuery] Guid? project, CancellationToken cancellationToken)
        => TeamsOf(User.GetUserId(), project).ToListAsync(cancellationToken);

    [HttpGet, Authorize]
    public async Task<List<LicenseDto>> GetLicenses(CancellationToken cancellationToken)
    {
        var now = TimeProvider.GetUtcNow();
        var teams = await TeamsOf(User.GetUserId()).ToDictionaryAsync(team => team.Id, team => team.Title, cancellationToken);
        Guid[] teamIds = [.. teams.Keys];

        var licenses = await DbContext.IssuedLicenses.IgnoreQueryFilters().AsNoTracking()
            .Where(license => teamIds.Contains(license.TenantId))
            .OrderByDescending(license => license.IssuedOn)
            .ThenByDescending(license => license.Id)
            .Select(license => new
            {
                license.Id,
                license.TenantId,
                license.ProjectId,
                ProjectName = license.Project!.Name,
                BitProjectId = license.Project.BitProjectId,
                license.Plan,
                license.FirstCommit,
                license.IssuedOn,
                license.ExpiresOn,
                IssuedBy = license.IssuedBy == null ? null : license.IssuedBy.FullName ?? license.IssuedBy.Email ?? license.IssuedBy.PhoneNumber ?? license.IssuedBy.UserName,
                license.Document
            })
            .ToListAsync(cancellationToken);

        // A renewal takes the place of the license before it; another repository of the project has a first commit, and a license, of its own.
        return [.. licenses.DistinctBy(license => (license.ProjectId, license.FirstCommit)).Select(license => new LicenseDto
        {
            Id = license.Id,
            TeamId = license.TenantId,
            TeamTitle = teams[license.TenantId],
            ProjectId = license.ProjectId,
            ProjectName = license.ProjectName,
            BitProjectId = license.BitProjectId ?? Guid.Empty,
            Plan = license.Plan,
            FirstCommit = license.FirstCommit,
            IssuedOn = license.IssuedOn,
            ExpiresOn = license.ExpiresOn,
            State = ProjectLicenses.StateOf(license.ExpiresOn, now),
            IssuedBy = license.IssuedBy,
            License = license.Document
        })];
    }

    [HttpGet, AllowAnonymous, EnableRateLimiting(RateLimitOptionsExtensions.LICENSE_CLAIM)]
    public async Task<LicenseResponseDto> Claim([FromQuery] string? code, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code) || OneTimeCode().IsMatch(code.Trim()) is false)
            return new();

        var hash = Hash(code.Trim());
        var now = TimeProvider.GetUtcNow();

        var waiting = await DbContext.IssuedLicenses.IgnoreQueryFilters()
            .Where(license => license.ClaimCodeHash == hash && license.ClaimedOn == null)
            .OrderByDescending(license => license.IssuedOn)
            .ToListAsync(cancellationToken);

        if (waiting.Count is 0)
            return new();

        var license = waiting.FirstOrDefault(license => license.ClaimExpiresOn > now);

        // Every license issued with the code is spent with it, the newest given.
        foreach (var spent in waiting)
        {
            spent.ClaimedOn = now;
        }

        await DbContext.SaveChangesAsync(cancellationToken);

        return new() { License = license?.Document };
    }

    /// <summary>
    /// The active teams <paramref name="userId"/> has joined, with what a license names them by: the ones that already hold a
    /// license for <paramref name="project"/> first, then by when they were joined.
    /// </summary>
    private IQueryable<LicenseTeamDto> TeamsOf(Guid userId, Guid? project = null)
        => DbContext.TenantMemberships
            .Where(membership => membership.UserId == userId && membership.AcceptedOn != null && membership.DisabledOn == null && membership.Tenant!.IsActive)
            .OrderByDescending(membership => project != null && DbContext.IssuedLicenses.IgnoreQueryFilters().Any(license => license.TenantId == membership.TenantId && license.Project!.BitProjectId == project))
            .ThenBy(membership => membership.AcceptedOn)
            .ThenBy(membership => membership.Tenant!.Name)
            .Select(membership => new LicenseTeamDto
            {
                Id = membership.TenantId,
                Title = string.IsNullOrEmpty(membership.Tenant!.Title) ? membership.Tenant.Name : membership.Tenant.Title
            });

    private (string Name, string Commit) Validate(Guid project, string? name, string? commit)
    {
        if (project == Guid.Empty)
            throw new BadRequestException(Localizer[nameof(AppStrings.LicenseProjectIdMissing)]);

        commit = commit?.Trim().ToLowerInvariant();

        if (commit is null || CommitSha().IsMatch(commit) is false)
            throw new BadRequestException(Localizer[nameof(AppStrings.LicenseFirstCommitMissing)]);

        name = name?.Trim();

        if (LicenseProjectName.IsValid(name) is false)
            throw new BadRequestException(Localizer[nameof(AppStrings.LicenseProjectNameInvalid)]);

        return (name!, commit);
    }

    /// <summary>
    /// The template options a trial request or a license link sent, as the JSON the trial or the license keeps, or null for
    /// none. They are names and values bit CLI sends, so a request with more, or longer, than any template has is kept without
    /// them rather than refused: the trial and the license don't depend on them.
    /// </summary>
    private static string? OptionsOf(Dictionary<string, string>? options)
    {
        if (options is not { Count: > 0 and <= 100 } || options.Any(option => option.Key.Length is 0 or > 64 || option.Value is null || option.Value.Length > 100))
            return null;

        return JsonSerializer.Serialize(options, AppJsonContext.Default.DictionaryStringString);
    }

    /// <summary>A version bit CLI sent, such as <c>11.0.0-pre-24</c>; null for none, or for one no version looks like, which the license doesn't depend on.</summary>
    private static string? VersionOf(string? version) =>
        version?.Trim() is { Length: > 0 and <= 50 } trimmed && trimmed.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '+') ? trimmed : null;

    /// <summary>A country's two-letter code as Cloudflare gives it, without its XX for unknown and T1 for Tor.</summary>
    private static string? CountryOf(string? header) =>
        header is { Length: 2 } code && code.All(char.IsAsciiLetterUpper) && code is not "XX" ? code : null;

    private static string Hash(string code) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    /// <summary>A full sha of git's, SHA-1 or SHA-256.</summary>
    [GeneratedRegex("^([0-9a-f]{40}|[0-9a-f]{64})$")]
    private static partial Regex CommitSha();

    /// <summary>What bit CLI makes: random, URL-safe, long enough not to be guessed in the code's few minutes.</summary>
    [GeneratedRegex("^[A-Za-z0-9_-]{16,64}$")]
    private static partial Regex OneTimeCode();
}
