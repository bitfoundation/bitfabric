using Bit.Fabric.Shared.Features.Growth;
using Bit.Fabric.Shared.Features.Growth.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Management.Growth;

/// <summary>
/// The growth page's Projects tab (bitfabric-internal/specs/growth.md): the projects made in the period picked at the top,
/// newest first, a card each with its name, when it was made, where it stands, the teams that hold its License, and the
/// options and country its Trial kept. It reads a page at a time (<see cref="IGrowthController.GetProjects"/>) as the
/// end of the list comes into view, and starts over when the period changes.
/// </summary>
public partial class GrowthProjectsTab
{
    /// <summary>The app shell's main container, which scrolls the page (BitAppShell).</summary>
    private const string ScrollerSelector = "#BitAppShell-container";

    [Parameter] public GrowthPeriod Period { get; set; } = GrowthPeriod.Month;

    [AutoInject] private IGrowthController growthController = default!;

    private DateTimeOffset Now => TimeProvider.GetUtcNow();

    private async ValueTask<IEnumerable<GrowthProjectDto>> LoadProjects(BitInfiniteScrollingItemsProviderRequest request)
    {
        // The list says it couldn't load the rows, with Try again.
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) throw new ForbiddenException();

        var page = await growthController.GetProjects(Period, TimeZoneService.CurrentTimeZone.Id, request.Skip, request.CancellationToken);

        return new BitInfiniteScrollingItemsProviderResult<GrowthProjectDto>(page.Projects, page.HasMore, page.Total);
    }

    /// <summary>Where the project stands, in the colors and icons of the app's license tags: licensed, in Trial, its Trial ending this week, or ended.</summary>
    private (BitColor Color, string Icon, string Text) Look(GrowthProjectDto project) => project.Status switch
    {
        GrowthProjectStatus.Licensed => (BitColor.Success, BitIconName.Certificate, Localizer[nameof(AppStrings.GrowthStateLicensed)]),
        GrowthProjectStatus.Trial when project.TrialEndsOn - Now <= TimeSpan.FromDays(7) => (BitColor.Warning, BitIconName.Clock, Localizer[nameof(AppStrings.GrowthStateEnding)]),
        GrowthProjectStatus.Trial => (BitColor.Info, BitIconName.Clock, Localizer[nameof(AppStrings.GrowthStateRunning)]),
        _ => (BitColor.SecondaryForeground, BitIconName.Clock, Localizer[nameof(AppStrings.GrowthStateEnded)])
    };

    private string TrialLabel(DateTimeOffset trialEndsOn) => Localizer[trialEndsOn <= Now ? nameof(AppStrings.GrowthProjectTrialEnded) : nameof(AppStrings.GrowthProjectTrialEnds)];

    private string Day(DateTimeOffset at) => TimeZoneService.ToLocalTime(at).ToString("d MMM yyyy", CultureInfo.CurrentUICulture);

    private string Time(DateTimeOffset at) => TimeZoneService.ToLocalTime(at).ToString("HH:mm", CultureInfo.CurrentUICulture);

    /// <summary>
    /// The country's English name from bit BlazorUI's own table, the same on every platform, or its code when the table has
    /// none; the runtime's region names follow the country's own language on some platforms rather than the viewer's.
    /// </summary>
    private static string CountryName(string code) => BitCountries.FindByIso2(code)?.Name ?? code;

    private sealed record Choice(string Text, string Title);

    /// <summary>
    /// The options the project was made with, in a few words: an option's value, or its name when it is on; an option that is
    /// off or None isn't shown. The ones with a value come first, then the ones that are on, each named in its title.
    /// </summary>
    private static Choice[] Choices(GrowthProjectDto project) => project.Options is not { Count: > 0 } options ? [] :
    [
        .. options.Where(option => IsFlag(option.Value) is false && option.Value is not ("" or "None"))
                  .OrderBy(option => option.Key, StringComparer.Ordinal)
                  .Select(option => new Choice(option.Value, $"{option.Key}: {option.Value}")),
        .. options.Where(option => string.Equals(option.Value, bool.TrueString, StringComparison.OrdinalIgnoreCase))
                  .OrderBy(option => option.Key, StringComparer.Ordinal)
                  .Select(option => new Choice(option.Key, $"{option.Key}: {option.Value}"))
    ];

    private static bool IsFlag(string value) => bool.TryParse(value, out _);
}
