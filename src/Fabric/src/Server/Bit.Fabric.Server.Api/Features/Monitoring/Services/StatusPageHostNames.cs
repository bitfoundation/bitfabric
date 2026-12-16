using System.Text.RegularExpressions;
using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Server.Api.Features.Monitoring.Services;

/// <summary>
/// A status page on the team's own host name, such as <c>status.myapp.com</c> (bitfabric-internal/specs/monitoring.md,
/// Status page): the team claims it, proves it is theirs with a TXT record (See <see cref="DomainVerification"/>), and only
/// then is it handed to Cloudflare for SaaS, which validates the customer's CNAME and issues the certificate. For the
/// Status page tab (StatusPagesController) and the MCP tools alike.
/// </summary>
public partial class StatusPageHostNames
{
    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private StatusPageService statusPages = default!;
    [AutoInject] private CloudflareCustomHostnames customHostnames = default!;
    [AutoInject] private DomainVerification domainVerification = default!;
    [AutoInject] private ServerApiSettings settings = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;

    public bool IsConfigured => customHostnames.IsConfigured;

    /// <summary>
    /// Claims the host name for the page and gives it a new token. Nothing reaches Cloudflare yet, so claiming someone
    /// else's host name changes nothing for them.
    /// </summary>
    public async Task Connect(StatusPage page, string requested, CancellationToken cancellationToken)
    {
        if (IsConfigured is false)
            throw new BadRequestException(localizer[nameof(AppStrings.MonitoringOwnAddressNotSetUpOnServer)]);

        var hostname = requested.Trim().TrimEnd('.').ToLowerInvariant();
        if (HostnameRegex().IsMatch(hostname) is false || IsOwnHost(hostname))
            throw new BadRequestException(localizer[nameof(AppStrings.MonitoringUseYourOwnHostName)]);

        if (await IsVerifiedElsewhere(page, hostname, cancellationToken))
            throw new BadRequestException(localizer[nameof(AppStrings.MonitoringHostNameTaken)]);

        if (page.CustomHostnameId is { } previous)
        {
            await customHostnames.Delete(previous, cancellationToken);
        }

        var publicUrl = statusPages.PublicUrlOf(page);

        page.CustomHostname = hostname;
        page.CustomHostnameId = page.CustomHostnameState = null;
        page.CustomHostnameToken = DomainVerification.NewToken();
        page.CustomHostnameVerifiedOn = null;
        await dbContext.SaveChangesAsync(cancellationToken);
        await PurgeWhenMoved(page, publicUrl);
    }

    /// <summary>
    /// Until the host name is verified, looks its TXT record up, and once that holds the page's token, hands the host name
    /// to Cloudflare. After that, reads Cloudflare's state of it.
    /// </summary>
    public async Task Check(StatusPage page, CancellationToken cancellationToken)
    {
        if (page.CustomHostname is not { } hostname || IsConfigured is false)
            return;

        var publicUrl = statusPages.PublicUrlOf(page);

        if (page.CustomHostnameVerifiedOn is null)
        {
            var record = StatusPageSettingsDto.VerificationRecordOf(hostname);

            if (await domainVerification.IsVerified(record, page.CustomHostnameToken!, cancellationToken) is false)
                throw new BadRequestException(localizer[nameof(AppStrings.MonitoringHostNameRecordNotFound), record]);

            if (await IsVerifiedElsewhere(page, hostname, cancellationToken))
                throw new BadRequestException(localizer[nameof(AppStrings.MonitoringHostNameTaken)]);

            var created = await customHostnames.Create(hostname, cancellationToken);

            page.CustomHostnameVerifiedOn = timeProvider.GetUtcNow();
            page.CustomHostnameId = created.Id;
            page.CustomHostnameState = created.Status;
        }
        else if (page.CustomHostnameId is { } id)
        {
            page.CustomHostnameState = (await customHostnames.Get(id, cancellationToken)).Status;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await PurgeWhenMoved(page, publicUrl);
    }

    public async Task Disconnect(StatusPage page, CancellationToken cancellationToken)
    {
        if (page.CustomHostnameId is { } id && IsConfigured)
        {
            await customHostnames.Delete(id, cancellationToken);
        }

        var publicUrl = statusPages.PublicUrlOf(page);

        page.CustomHostname = page.CustomHostnameId = page.CustomHostnameState = page.CustomHostnameToken = null;
        page.CustomHostnameVerifiedOn = null;
        await dbContext.SaveChangesAsync(cancellationToken);
        await PurgeWhenMoved(page, publicUrl);
    }

    /// <summary>Where the host name is in its journey, in a word: unverified, then Cloudflare's state ("pending", "active").</summary>
    public static string? StateOf(StatusPage page)
        => page.CustomHostname is null ? null : page.CustomHostnameVerifiedOn is null ? "unverified" : page.CustomHostnameState ?? "pending";

    /// <summary>Across every tenant: a host name another team verified first stays theirs.</summary>
    private Task<bool> IsVerifiedElsewhere(StatusPage page, string hostname, CancellationToken cancellationToken)
        => dbContext.StatusPages.IgnoreQueryFilters().AnyAsync(other => other.CustomHostname == hostname && other.CustomHostnameVerifiedOn != null && other.Id != page.Id, cancellationToken);

    /// <summary>The feeds, the calendar, the embed and summary.json link to the page by the address it is reached at.</summary>
    private async Task PurgeWhenMoved(StatusPage page, string publicUrlBefore)
    {
        if (statusPages.PublicUrlOf(page) != publicUrlBefore)
        {
            await statusPages.PurgePublic(page.Slug);
        }
    }

    private bool IsOwnHost(string hostname)
        => new[] { settings.WebAppUrl, settings.Monitoring.StatusPageCnameTarget is { } target ? $"https://{target}" : null }
            .Any(own => Uri.TryCreate(own, UriKind.Absolute, out var uri) && (hostname == uri.Host || hostname.EndsWith($".{uri.Host}", StringComparison.Ordinal)));

    [GeneratedRegex(@"^(?=.{4,253}$)([a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$")]
    private static partial Regex HostnameRegex();
}
