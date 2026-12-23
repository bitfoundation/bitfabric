using Bit.Fabric.Client.Core.Components.Pages.Monitoring;
using Bit.Fabric.Shared.Features.Attachments;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Status;

/// <summary>
/// A project's public status page (bitfabric-internal/specs/monitoring.md, Status page). MainLayout puts none of bit Fabric's
/// own parts around it. The banner's words come from the components' states, so the page can't stay green while a part is down.
/// </summary>
public partial class StatusPublicPage
{
    /// <summary>The separator between the parts of a line, which in Persian isn't a middle dot (See MonitoringWords.Dot).</summary>
    private string Dot => MonitoringWords.Dot(Localizer);

    [Parameter] public string? Slug { get; set; }

    [AutoInject] private UserAgent userAgent = default!;
    [AutoInject] private Notification notification = default!;
    [AutoInject] private CultureService cultureService = default!;
    [AutoInject] private IPublicStatusController publicStatusController = default!;
    [AutoInject] private IPushNotificationService pushNotificationService = default!;

    private readonly BitDropdownItem<string>[] cultures = [.. CultureInfoManager.SupportedCultures.Select(sc => new BitDropdownItem<string> { Value = sc.Culture.Name, Text = sc.DisplayName })];

    private bool isLoading = true;
    private bool loadFailed;
    private bool isFollowing;
    private string? followNote;
    private PublicStatusDto? status;
    private (Guid Id, string Name, StatusDays.Day[] Days, double? Uptime)[] rows = [];
    private StatusDays.Day[] appDays = [];

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        await Load();
    }

    private async Task Load()
    {
        try
        {
            status = await publicStatusController.Get(Slug!, CultureInfo.CurrentUICulture.Name, CurrentCancellationToken);
            loadFailed = false;
        }
        catch (ResourceNotFoundException)
        {
            NavigationManager.NotFound();
            return;
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
            return;
        }
        finally
        {
            isLoading = false;
        }

        // Once a visit: this runs again when the page turns interactive.
        if (InPrerenderSession)
        {
            SiteMetrics.StatusPageViewed();
        }

        var zone = TimeZoneService.CurrentTimeZone;

        rows = [.. status.Components.Select(component =>
        {
            var days = StatusDays.Of(component.Stretches, status.Maintenance, status.WatchedSince, zone);
            return (component.Id, component.Name ?? "", days, StatusDays.UptimeOf(days));
        })];

        appDays = StatusDays.Of([.. status.Components.SelectMany(component => component.Stretches)], status.Maintenance, status.WatchedSince, zone);
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        isFollowing = await StorageService.GetItem(FollowedKey) is not null && await pushNotificationService.IsAvailable(CurrentCancellationToken);
        StateHasChanged();
    }

    /// <summary>
    /// Which pages this browser follows. Its push subscription may serve other pages and a signed-in user's own alerts, so it
    /// says nothing about this one.
    /// </summary>
    private string FollowedKey => $"bit-status-following:{Slug}";

    private async Task Follow()
    {
        await pushNotificationService.RequestPermission(CurrentCancellationToken);

        if (await pushNotificationService.IsAvailable(CurrentCancellationToken) is false || await BuildFollowRequest() is not { } request)
        {
            // An iPhone or iPad has notifications only in a page added to the Home Screen.
            followNote = await notification.IsSupported() is false && (await userAgent.Extract()).OsName is "iOS"
                ? Localizer[nameof(AppStrings.MonitoringAddToHomeScreenFirst)]
                : Localizer[nameof(AppStrings.MonitoringBrowserDidNotAllowNotifications)];
            return;
        }

        await publicStatusController.Follow(request, CurrentCancellationToken);
        await StorageService.SetItem(FollowedKey, "1");

        (isFollowing, followNote) = (true, null);
    }

    /// <summary>Ends this page's pushes and keeps the browser's subscription, which other pages and the app's own alerts may use.</summary>
    private async Task Unfollow()
    {
        if (await BuildFollowRequest() is { } request)
        {
            await publicStatusController.Unfollow(request, CurrentCancellationToken);
        }

        await StorageService.RemoveItem(FollowedKey);

        (isFollowing, followNote) = (false, Localizer[nameof(AppStrings.MonitoringUnfollowed)]);
    }

    private async Task<FollowStatusPageRequestDto?> BuildFollowRequest()
    {
        if (await pushNotificationService.GetSubscription(CurrentCancellationToken) is not { } subscription)
            return null;

        return new()
        {
            Slug = Slug,
            Endpoint = subscription.Endpoint,
            P256dh = subscription.P256dh,
            Auth = subscription.Auth,
            Culture = CultureInfo.CurrentUICulture.Name
        };
    }

    private string Banner => status!.State switch
    {
        ProjectHealth.Down => Localizer[nameof(AppStrings.MonitoringSomePartsAreDown)],
        ProjectHealth.Degraded => Localizer[nameof(AppStrings.MonitoringSomePartsAreNotWorkingProperly)],
        ProjectHealth.NoData => Localizer[nameof(AppStrings.MonitoringWeCannotCheckRightNow)],
        _ => status.InMaintenance ? Localizer[nameof(AppStrings.MonitoringUnderMaintenance)] : Localizer[nameof(AppStrings.MonitoringAllSystemsOperational)]
    };

    private string BannerTone => status!.State switch
    {
        ProjectHealth.Down => "tone-down",
        ProjectHealth.Degraded => "tone-degraded",
        ProjectHealth.NoData => "tone-nodata",
        _ => status.InMaintenance ? "tone-maintenance" : "tone-ok"
    };

    private string BannerIcon => status!.State switch
    {
        ProjectHealth.Down => BitIconName.StatusErrorFull,
        ProjectHealth.Degraded => BitIconName.WarningSolid,
        ProjectHealth.NoData => BitIconName.UnknownSolid,
        _ => status.InMaintenance ? BitIconName.ConstructionConeSolid : BitIconName.CompletedSolid
    };

    private string StateText(ProjectHealth state) => state switch
    {
        ProjectHealth.Down => Localizer[nameof(AppStrings.MonitoringOutage)],
        ProjectHealth.Degraded => Localizer[nameof(AppStrings.MonitoringDegraded)],
        ProjectHealth.NoData => Localizer[nameof(AppStrings.MonitoringNoData)],
        _ => Localizer[nameof(AppStrings.MonitoringOperational)]
    };

    private static string StateTone(ProjectHealth state) => state switch
    {
        ProjectHealth.Down => "tone-down",
        ProjectHealth.Degraded => "tone-degraded",
        ProjectHealth.NoData => "tone-nodata",
        _ => "tone-ok"
    };

    private static string DayTone(StatusDays.Tone tone) => tone switch
    {
        StatusDays.Tone.Down => "tone-down",
        StatusDays.Tone.Degraded => "tone-degraded",
        StatusDays.Tone.Maintenance => "tone-maintenance",
        StatusDays.Tone.NoData => "tone-nodata",
        _ => "tone-ok"
    };

    private string DayLabel(string name, StatusDays.Day day) => day.Tone switch
    {
        StatusDays.Tone.NoData => Localizer[nameof(AppStrings.MonitoringDayNoData), name, DateText(day.Date)],
        StatusDays.Tone.Down => Localizer[nameof(AppStrings.MonitoringDayOutageMinutes), name, DateText(day.Date), Math.Max(1, day.DownMinutes)],
        StatusDays.Tone.Degraded => Localizer[nameof(AppStrings.MonitoringDayDegradedMinutes), name, DateText(day.Date), Math.Max(1, day.DegradedMinutes)],
        StatusDays.Tone.Maintenance => Localizer[nameof(AppStrings.MonitoringDayMaintenance), name, DateText(day.Date)],
        _ => Localizer[nameof(AppStrings.MonitoringDayNoIncidents), name, DateText(day.Date)]
    };

    private string PhaseText(ProjectIncidentPhase phase) => phase switch
    {
        ProjectIncidentPhase.Identified => Localizer[nameof(AppStrings.MonitoringIdentified)],
        ProjectIncidentPhase.Monitoring => Localizer[nameof(AppStrings.MonitoringMonitoringAFix)],
        ProjectIncidentPhase.Resolved => Localizer[nameof(AppStrings.MonitoringResolved)],
        _ => Localizer[nameof(AppStrings.MonitoringInvestigating)]
    };

    private string ComponentNames(PublicIncidentDto incident)
        => string.Join(Localizer[nameof(AppStrings.MonitoringPartsSeparator)], incident.ComponentIds.Select(id => status!.Components.FirstOrDefault(component => component.Id == id)?.Name).Where(name => name is not null));

    private IEnumerable<(DateOnly Day, PublicIncidentDto[] Incidents)> PastDays()
    {
        var zone = TimeZoneService.CurrentTimeZone;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        DateOnly DayOf(PublicIncidentDto incident) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(incident.StartedAt, zone).DateTime);
        var byDay = status!.History.ToLookup(DayOf);
        var ongoingSince = status.Active.Select(DayOf).DefaultIfEmpty(DateOnly.MaxValue).Min();

        // The last week day by day, quiet days included, then the days with something to tell. No day is quiet while an
        // incident goes on.
        return Enumerable.Range(0, 7).Select(index => today.AddDays(-index))
                         .Concat(byDay.Select(group => group.Key).Where(day => day < today.AddDays(-6)).OrderDescending())
                         .Where(day => day < ongoingSince || byDay.Contains(day))
                         .Select(day => (day, byDay[day].ToArray()));
    }

    private string LocalTime(DateTimeOffset at, string format) => TimeZoneService.ToLocalTime(at).ToString(format, CultureInfo.CurrentUICulture);

    private CultureInfo LanguageOf(PublicIncidentUpdateDto update)
        => CultureInfo.GetCultureInfo((update.IsFallback ? status!.Languages.FirstOrDefault() : status!.Culture) ?? CultureInfo.CurrentUICulture.Name);

    private static string DirOf(CultureInfo language) => language.TextInfo.IsRightToLeft ? "rtl" : "ltr";

    private static string DateText(DateOnly date) => date.ToString("d", CultureInfo.CurrentUICulture);

    private static string Percent(double? value) => value is { } percent ? ProjectCard.FormatPercent(percent) : "—";

    /// <summary>The app's own icon, from bit Fabric's server (See ProjectIcons); the monogram stands in for none and for one that fails to load.</summary>
    private string? IconUrl => status?.IconId is { } id ? new Uri(AbsoluteServerAddress, $"api/v1/Attachment/GetAttachment/{id}/{AttachmentKind.ProjectIcon}").ToString() : null;

    private string Monogram => string.Concat((status?.Name ?? "?").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(word => char.ToUpperInvariant(word[0])));

    /// <summary>The team's own logo (See Tenant.LogoId), shown in place of the app's icon.</summary>
    private string? TeamLogoUrl => status?.TeamLogoId is { } id ? new Uri(AbsoluteServerAddress, $"api/v1/Attachment/GetAttachment/{id}/{AttachmentKind.TeamLogo}").ToString() : null;

    /// <summary>Whether the visitor came by the team's own host name, where nothing on the page names bit Fabric.</summary>
    private bool OnOwnHost => status?.OwnHostName is { } host && string.Equals(new Uri(NavigationManager.BaseUri).Host, host, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The team's accent color in place of the theme's primary one, with a text color that reads on it. The server takes
    /// only #rrggbb (See TenantDto.ACCENT_COLOR_REGEX_PATTERN), which is all that reaches the style.
    /// </summary>
    private string? AccentStyle
    {
        get
        {
            if (status?.AccentColor is not { Length: 7 } accent || accent[0] is not '#' || int.TryParse(accent[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb) is false)
                return null;

            var luminance = (0.299 * (rgb >> 16 & 0xFF) + 0.587 * (rgb >> 8 & 0xFF) + 0.114 * (rgb & 0xFF)) / 255;
            var text = luminance > 0.6 ? "#000000" : "#ffffff";

            var pressed = $"color-mix(in srgb, {accent} 85%, {text})";

            return $"{BitCss.Var.Color.Primary.Main}:{accent};{BitCss.Var.Color.Primary.Hover.Main}:{pressed};{BitCss.Var.Color.Primary.Active.Main}:{pressed};{BitCss.Var.Color.Primary.Text}:{text};";
        }
    }

    private string Feed(string kind) => new Uri(AbsoluteServerAddress, $"api/v1/PublicStatus/{kind}/{Slug}?language={CultureInfo.CurrentUICulture.Name}").ToString();
}
