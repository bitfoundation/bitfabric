using System.Net.Mail;
using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Boilerplate.LandingPage.Server.Features.Email;
using Boilerplate.LandingPage.Server.Features.Email.Templates;

namespace Boilerplate.LandingPage.Server.Features.Waitlist;

public sealed partial class WaitlistService(
    IWaitlistStore store,
    LandingEmailService emailService,
    IStringLocalizer<LandingStrings> localizer,
    TimeProvider timeProvider,
    ILogger<WaitlistService> logger)
{
    private static readonly TimeSpan minimumFillTime = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan confirmationResendInterval = TimeSpan.FromMinutes(10);
    private const int maxConfirmations = 3;

    public async Task<WaitlistJoinResult> JoinAsync(WaitlistJoinRequest request, Uri siteUrl, CancellationToken cancellationToken)
    {
        // A bot that filled in the honeypot or sent the form too fast gets a believable success, not a reason to retry
        if (string.IsNullOrEmpty(request.Website) is false || request.ElapsedMilliseconds < minimumFillTime.TotalMilliseconds)
        {
            LogBotRejected(logger, LandingSites.Find(request.Site)?.Key ?? "unknown");
            return new(Position: Random.Shared.Next(200, 900), AlreadyJoined: false, ConfirmationSent: true);
        }

        var culture = LandingCultures.Find(request.Culture) ?? LandingCultures.Default;

        var site = LandingSites.Find(request.Site);

        // MailAddress also takes a dotless host like localhost, and addresses longer than SMTP's 254 characters
        if (site is null || MailAddress.TryCreate(request.Email?.Trim(), out var address) is false || address.Address.Length > 254 || address.Host.Contains('.') is false)
            throw new WaitlistException(localizer.In(culture, nameof(LandingStrings.WaitlistInvalidEmail)));

        var (entry, alreadyJoined) = await store.AddAsync(new()
        {
            Site = site.Key,
            Email = address.Address,
            // By the platforms' own names, as Enum.TryParse takes text of any length around them
            Platforms = [.. Enum.GetNames<LandingPlatform>().Intersect(request.Platforms ?? [])],
            WantsUpdates = request.WantsUpdates,
            Culture = culture.Name,
            Source = Trim(request.Source, 100),
            Medium = Trim(request.Medium, 100),
            Campaign = Trim(request.Campaign, 100),
            Referrer = Trim(request.Referrer, 500),
            Token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24)),
            JoinedOn = timeProvider.GetUtcNow()
        }, cancellationToken);

        var now = timeProvider.GetUtcNow();

        // Joining again resends the confirmation, but at most every ten minutes and three times in all, so the form can't flood an inbox
        if (entry.ConfirmedOn is null && entry.ConfirmationsSent < maxConfirmations && (entry.ConfirmationSentOn is not { } sentOn || now - sentOn >= confirmationResendInterval))
        {
            // Noted before the email goes out, so a sign-up that arrives meanwhile sends no second one, and finished even when the visitor leaves
            await store.UpdateAsync(entry with { ConfirmationSentOn = now, ConfirmationsSent = entry.ConfirmationsSent + 1 }, CancellationToken.None);

            try
            {
                await SendConfirmationAsync(entry, site, culture, siteUrl, CancellationToken.None);
            }
            catch
            {
                // Read again, as an earlier email's link may have confirmed or removed them meanwhile
                if (await store.FindByTokenAsync(entry.Token, CancellationToken.None) is { } current)
                {
                    await store.UpdateAsync(current with { ConfirmationSentOn = entry.ConfirmationSentOn, ConfirmationsSent = entry.ConfirmationsSent }, CancellationToken.None);
                }

                throw;
            }
        }

        return new(entry.Position, alreadyJoined, ConfirmationSent: entry.ConfirmedOn is null);
    }

    public async Task<WaitlistConfirmResult> ConfirmAsync(string token, CancellationToken cancellationToken)
    {
        var entry = await store.FindByTokenAsync(token, cancellationToken) ?? throw new KeyNotFoundException();

        if (entry.ConfirmedOn is null)
        {
            entry = entry with { ConfirmedOn = timeProvider.GetUtcNow() };
            await store.UpdateAsync(entry, cancellationToken);
        }

        return new(Confirmed: true, entry.Position);
    }

    public async Task UnsubscribeAsync(string token, CancellationToken cancellationToken)
    {
        // Whoever leaves isn't kept, so their link finds nobody the second time and they are off the list all the same
        if (await store.FindByTokenAsync(token, cancellationToken) is { } entry)
        {
            await store.RemoveAsync(entry, cancellationToken);
        }
    }

    /// <summary>Tells one person of the list that the site is out: only who confirmed, only once, and only when a platform they wait for is live.</summary>
    public async Task SendLaunchAnnouncementAsync(WaitlistEntry entry, Uri siteUrl, CancellationToken cancellationToken)
    {
        var site = LandingSites.Find(entry.Site)!;
        LandingPlatformLink[] live = [.. site.Platforms.Where(p => p.Status is LandingPlatformStatus.Live && p.Url is not null)];

        if (entry.ConfirmedOn is null || entry.AnnouncedOn is not null
            || live.Any(p => entry.Platforms.Length is 0 || entry.Platforms.Contains(p.Platform.ToString())) is false)
            return;

        var culture = LandingCultures.Find(entry.Culture) ?? LandingCultures.Default;
        (string Label, string Url)[] links = [.. live.Select(p => (localizer.In(culture, $"Platform{p.Platform}"), p.Url!))];

        await emailService.SendAsync<LaunchAnnouncementEmail>(entry.Email, localizer.In(culture, nameof(LandingStrings.LaunchEmailSubject), site.Name), culture, new()
        {
            [nameof(LaunchAnnouncementEmail.SiteName)] = site.Name,
            [nameof(LaunchAnnouncementEmail.AccentColor)] = site.AccentColor,
            [nameof(LaunchAnnouncementEmail.Links)] = links,
            [nameof(LaunchAnnouncementEmail.Company)] = site.Company,
            [nameof(LaunchAnnouncementEmail.UnsubscribeUrl)] = Link(siteUrl, site, culture, "unsubscribe", entry.Token)
        }, OneClickUnsubscribeUrl(siteUrl, entry), cancellationToken);

        await store.UpdateAsync(entry with { AnnouncedOn = timeProvider.GetUtcNow() }, CancellationToken.None);
    }

    private async Task SendConfirmationAsync(WaitlistEntry entry, LandingSite site, CultureInfo culture, Uri siteUrl, CancellationToken cancellationToken)
    {
        await emailService.SendAsync<WaitlistConfirmationEmail>(entry.Email, localizer.In(culture, nameof(LandingStrings.WaitlistEmailSubject), site.Name), culture, new()
        {
            [nameof(WaitlistConfirmationEmail.SiteName)] = site.Name,
            [nameof(WaitlistConfirmationEmail.AccentColor)] = site.AccentColor,
            [nameof(WaitlistConfirmationEmail.Position)] = entry.Position,
            [nameof(WaitlistConfirmationEmail.Company)] = site.Company,
            [nameof(WaitlistConfirmationEmail.ConfirmUrl)] = Link(siteUrl, site, culture, "confirm", entry.Token),
            [nameof(WaitlistConfirmationEmail.UnsubscribeUrl)] = Link(siteUrl, site, culture, "unsubscribe", entry.Token)
        }, OneClickUnsubscribeUrl(siteUrl, entry), cancellationToken);
    }

    private static Uri Link(Uri siteUrl, LandingSite site, CultureInfo culture, string action, string token)
    {
        return new Uri(siteUrl, $"{LandingCultures.Localize($"{site.Path}/waitlist/{action}", culture).TrimStart('/')}?token={token}");
    }

    // What a mail app's own Unsubscribe button posts to (See MapLandingWaitlist)
    private static Uri OneClickUnsubscribeUrl(Uri siteUrl, WaitlistEntry entry) => new(siteUrl, $"api/waitlist/unsubscribe?token={entry.Token}");

    private static string? Trim(string? value, int maxLength)
    {
        value = value?.Trim();

        return string.IsNullOrEmpty(value) ? null : value.Length > maxLength ? value[..maxLength] : value;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "A sign-up for {Site} looked automated and was dropped")]
    private static partial void LogBotRejected(ILogger logger, string site);
}

public static class WaitlistEndpoints
{
    public static IServiceCollection AddLandingWaitlist(this IServiceCollection services, IHostEnvironment environment)
    {
        services.AddSingleton<IWaitlistStore, InMemoryWaitlistStore>();
        // Goes together with the in-memory store: remove it when you register a store of your own
        if (environment.IsDevelopment() is false)
        {
            services.AddHealthChecks().AddCheck("waitlist", () => HealthCheckResult.Degraded("The waitlist is kept in memory, so every restart empties it."));
        }
        services.AddScoped<WaitlistService>();
        services.AddScoped<IWaitlistClient, DirectWaitlistClient>();
        services.AddSingleton(new LandingWaitlistLimiter(PartitionedRateLimiter.Create<string, string>(ip => RateLimitPartition.GetSlidingWindowLimiter(ip, _ => LandingRateLimits.WaitlistAllowance))));

        return services;
    }

    public static void MapLandingWaitlist(this WebApplication app)
    {
        var group = app.MapGroup("/api/waitlist").ExcludeFromDescription();

        group.MapPost("/", async (WaitlistJoinRequest request, WaitlistService service, HttpContext context, CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Json(await service.JoinAsync(request, context.GetSiteUrl(), cancellationToken), LandingJsonContext.Default.WaitlistJoinResult);
            }
            catch (WaitlistException)
            {
                return Results.BadRequest();
            }
        }).AddEndpointFilter(async (context, next) =>
        {
            using var lease = context.HttpContext.RequestServices.GetRequiredService<LandingWaitlistLimiter>().Limiter.AttemptAcquire(context.HttpContext.GetClientIp());

            return lease.IsAcquired ? await next(context) : Results.StatusCode(StatusCodes.Status429TooManyRequests);
        });

        // No limit on these two: nobody guesses a token, and a mail provider unsubscribes many people from few addresses
        group.MapPost("/confirm", async (string token, WaitlistService service, CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Json(await service.ConfirmAsync(token, cancellationToken), LandingJsonContext.Default.WaitlistConfirmResult);
            }
            catch (KeyNotFoundException)
            {
                return Results.NotFound();
            }
        });

        // The page's button and the mail apps' own (RFC 8058) both post here
        group.MapPost("/unsubscribe", async (string token, WaitlistService service, CancellationToken cancellationToken) =>
        {
            await service.UnsubscribeAsync(token, cancellationToken);
            return Results.NoContent();
        });
    }
}

/// <summary>
/// The waitlist under Blazor Server, where the form already runs on the server and never calls the endpoints. Its sign-ups
/// count against the endpoints' allowance: the visitor is told by the address of the circuit's connection, read as the
/// form first asks, and a circuit that can't tell counts as a visitor of its own.
/// </summary>
public sealed partial class DirectWaitlistClient(WaitlistService service,
    NavigationManager navigationManager,
    LandingWaitlistLimiter limiter,
    LandingServerSettings settings,
    IHttpContextAccessor httpContextAccessor,
    IStringLocalizer<LandingStrings> localizer,
    ILogger<DirectWaitlistClient> logger) : IWaitlistClient
{
    private readonly string visitor = httpContextAccessor.HttpContext?.GetClientIp() ?? $"circuit-{Guid.NewGuid():N}";

    public Task<WaitlistJoinResult> JoinAsync(WaitlistJoinRequest request, CancellationToken cancellationToken)
    {
        using var lease = limiter.Limiter.AttemptAcquire(visitor);
        if (lease.IsAcquired is false)
            throw new WaitlistException(localizer[nameof(LandingStrings.WaitlistTooManyRequests)]);

        // The browser names a circuit's address, as it does the Host header (See GetSiteUrl)
        var siteUrl = new Uri(navigationManager.BaseUri);
        if (settings.IsTrustedOrigin(siteUrl) is false)
        {
            HttpContextExtensions.LogUntrustedOrigin(logger, siteUrl.Authority);
            throw new WaitlistException(localizer[nameof(LandingStrings.WaitlistFailed)]);
        }

        return service.JoinAsync(request, siteUrl, cancellationToken);
    }

    public async Task<WaitlistConfirmResult> ConfirmAsync(string token, CancellationToken cancellationToken)
    {
        try
        {
            return await service.ConfirmAsync(token, cancellationToken);
        }
        catch (KeyNotFoundException)
        {
            throw new WaitlistException(localizer[nameof(LandingStrings.WaitlistLinkExpired)]);
        }
    }

    public Task UnsubscribeAsync(string token, CancellationToken cancellationToken) => service.UnsubscribeAsync(token, cancellationToken);
}

/// <summary>The one count of an address's tries, which the endpoints and DirectWaitlistClient both take from.</summary>
public sealed record LandingWaitlistLimiter(PartitionedRateLimiter<string> Limiter);
