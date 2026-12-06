using Bit.Bonboarding;

namespace Bit.Fabric.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// Where the tours keep their progress here. A view's tours keep it in memory, per view, and never in the browser, which every
/// view of a Workbench shares, so a reload shows them again, as a design view keeps nothing. The Workbench's own guides, whose
/// ids start with <see cref="WorkbenchGuidePrefix"/>, are the Workbench's rather than a view's, so the browser keeps theirs,
/// as Bonboarding does by default: a guide shown once, like the Progress page's, stays put away after a reload. The
/// Workbench's tour keeps no progress at all (Persist = false).
/// </summary>
public sealed class WorkbenchOnboardingStore(BonboardingBrowserStore browser) : IBonboardingStore, IBonboardingStoreEvents
{
    public const string WorkbenchGuidePrefix = "workbench-";

    private readonly BonboardingInMemoryStore records = new();

    // What another tab of the Workbench did with one of its guides, so a guide put away there stops here too.
    public event EventHandler<BonboardingStoreChangedEventArgs>? Changed
    {
        add => browser.Changed += value;
        remove => browser.Changed -= value;
    }

    public ValueTask<BonboardingRecord?> GetAsync(string tourId, CancellationToken cancellationToken = default) => IsWorkbenchGuide(tourId) ? browser.GetAsync(tourId, cancellationToken) : records.GetAsync(tourId, cancellationToken);

    public ValueTask SetAsync(BonboardingRecord record, CancellationToken cancellationToken = default) => IsWorkbenchGuide(record.TourId) ? browser.SetAsync(record, cancellationToken) : records.SetAsync(record, cancellationToken);

    public ValueTask RemoveAsync(string tourId, CancellationToken cancellationToken = default) => IsWorkbenchGuide(tourId) ? browser.RemoveAsync(tourId, cancellationToken) : records.RemoveAsync(tourId, cancellationToken);

    // A view's "show the tours again" forgets that view's tours only, never the Workbench's own guides.
    public ValueTask ClearAsync(CancellationToken cancellationToken = default) => records.ClearAsync(cancellationToken);

    private static bool IsWorkbenchGuide(string tourId) => tourId.StartsWith(WorkbenchGuidePrefix, StringComparison.Ordinal);
}
