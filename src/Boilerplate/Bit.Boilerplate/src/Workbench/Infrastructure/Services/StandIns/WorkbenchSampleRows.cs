namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// The rows a stand-in's list starts with: a few, a thousand when the page's <see cref="AmountSwitch"/> asks for many, or none in
/// the Empty data state, so what the user adds there is the first.
/// </summary>
public static class WorkbenchSampleRows
{
    public const string AmountSwitch = "amount";
    public const string Many = "many";

    public static WorkbenchPageSwitch PageSwitch => new(AmountSwitch, nameof(WorkbenchStrings.SampleRowsSwitchAmount),
    [
        new("few", nameof(WorkbenchStrings.SampleRowsFew)),
        new(Many, nameof(WorkbenchStrings.SampleRowsMany))
    ]);

    /// <summary><paramref name="more"/> makes each row that follows the few in the long list, from its number there.</summary>
    public static List<T> Of<T>(WorkbenchScenario scenario, T[] few, Func<int, T> more)
    {
        if (scenario.Data is WorkbenchDataState.Empty) return [];

        return scenario.GetSwitch(AmountSwitch) is Many ? [.. few, .. Enumerable.Range(few.Length + 1, 1000 - few.Length).Select(more)] : [.. few];
    }
}
