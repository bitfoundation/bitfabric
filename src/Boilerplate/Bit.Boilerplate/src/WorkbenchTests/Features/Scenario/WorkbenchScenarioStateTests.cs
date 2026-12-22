namespace Boilerplate.WorkbenchTests.Features.Scenario;

/// <summary>
/// The data states are what make a page's every state reproducible: each load has to behave the same way every time.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class WorkbenchScenarioStateTests
{
    public TestContext TestContext { get; set; } = default!;

    private static WorkbenchScenarioState In(WorkbenchDataState data)
    {
        var state = new WorkbenchScenarioState();
        state.Set(new() { Data = data });
        return state;
    }

    [TestMethod]
    public async Task Error_Should_FailTheFirstLoadAndLetARetrySucceed()
    {
        var state = In(WorkbenchDataState.Error);

        await Assert.ThrowsExactlyAsync<WorkbenchSimulatedException>(() => state.Load("source", () => "live", () => "empty", TestContext.CancellationToken));

        Assert.AreEqual("live", await state.Load("source", () => "live", () => "empty", TestContext.CancellationToken));

        await Assert.ThrowsExactlyAsync<WorkbenchSimulatedException>(() => state.Load("another source", () => "live", () => "empty", TestContext.CancellationToken), "Each source fails on its own first load.");
    }

    [TestMethod]
    public async Task SwitchingTheScenario_Should_MakeAnErrorSourceFailAgain()
    {
        var state = In(WorkbenchDataState.Error);

        await Assert.ThrowsExactlyAsync<WorkbenchSimulatedException>(() => state.Load("source", () => "live", () => "empty", TestContext.CancellationToken));
        Assert.AreEqual("live", await state.Load("source", () => "live", () => "empty", TestContext.CancellationToken));

        state.Set(new() { Data = WorkbenchDataState.Error });

        await Assert.ThrowsExactlyAsync<WorkbenchSimulatedException>(() => state.Load("source", () => "live", () => "empty", TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task Loading_Should_NeverFinishUntilCancelled()
    {
        var state = In(WorkbenchDataState.Loading);
        using var cancellation = new CancellationTokenSource();

        var load = state.Load("source", () => "live", () => "empty", cancellation.Token);

        await Task.Delay(300, TestContext.CancellationToken);

        Assert.IsFalse(load.IsCompleted);
        Assert.IsFalse(state.IsSettled, "A load in flight keeps the view from counting as settled.");

        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => load);
        Assert.IsTrue(state.IsSettled);
    }

    [TestMethod]
    public void Mixed_Should_GiveTheSourcesErrorEmptyAndLiveTheSameOnEveryRun()
    {
        var state = In(WorkbenchDataState.Mixed);
        var again = In(WorkbenchDataState.Mixed);

        var resolved = Sources.Select(state.ResolveState).ToArray();

        Assert.AreSequenceEqual(resolved, Sources.Select(again.ResolveState).ToArray(), "A page asking for the same sources in the same order gets the same states.");
        Assert.AreSequenceEqual(resolved, Sources.Select(state.ResolveState).ToArray(), "A source keeps its state when it loads again.");

        foreach (var kind in new[] { WorkbenchDataState.Error, WorkbenchDataState.Empty, WorkbenchDataState.Live })
        {
            Assert.Contains(kind, resolved, $"A page shows {kind} on none of its sources.");
        }
    }

    [TestMethod]
    public async Task Track_Should_CountALoadThePageMakesItself()
    {
        var state = new WorkbenchScenarioState();
        var load = new TaskCompletionSource<int>();

        var tracked = state.Track(load.Task);

        Assert.IsFalse(state.IsSettled);

        load.SetResult(42);

        Assert.AreEqual(42, await tracked);
        Assert.IsTrue(state.IsSettled);
    }

    /// <summary>The sources of a page that loads many, such as a dashboard with a widget for each.</summary>
    private static readonly string[] Sources = [.. Enumerable.Range(1, 12).Select(i => $"dashboard.widget-{i}")];
}
