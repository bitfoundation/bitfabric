using System.Diagnostics;
using Bit.Fabric.Workbench.Components.Preview;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.WorkbenchTests.Features.Showcases;

/// <summary>
/// Every showcase in every data state, rendered in memory the way a view renders it: each state shows what the real
/// page will show, a message and a way forward when empty, and a retry that works on error.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class ShowcaseStatesTests
{
    private static IRenderedComponent<BlexProvider> Render(BunitContext ctx, string pageKey, WorkbenchScenario scenario)
    {
        ctx.Services.GetRequiredService<WorkbenchScenarioState>().Set(scenario);

        return ctx.Render<BlexProvider>(p => p.AddChildContent<CascadingAuthenticationState>(auth => auth
            .AddChildContent<PreviewPageView>(view => view.Add(x => x.Page, WorkbenchPageCatalog.Find(pageKey)!))));
    }

    private static readonly TimeSpan timeout = TimeSpan.FromSeconds(10);

    /// <summary>Something of each showcase's sample data, which it shows only once the data has come.</summary>
    private static string SampleOf(string pageKey) => pageKey switch
    {
        _ => WorkbenchStrings.AssistantHistoryWeekly
    };

    [TestMethod]
    [DataRow("assistant", nameof(WorkbenchStrings.AssistantHistoryFailed))]
    public async Task Error_Should_ShowAMessageWithARetryThatWorks(string pageKey, string messageKey)
    {
        await using var ctx = WorkbenchBunit.Create();
        var message = WorkbenchStrings.ResourceManager.GetString(messageKey)!;

        var cut = Render(ctx, pageKey, new() { Data = WorkbenchDataState.Error });

        cut.WaitForAssertion(() => Assert.Contains(message, cut.Markup), timeout);

        var retries = cut.FindAll("button").Where(b => b.TextContent.Trim() == WorkbenchStrings.AssistantRetry).ToArray();

        Assert.IsNotEmpty(retries, "Every error offers a retry.");

        var failures = Count(cut.Markup, message);

        retries[0].Click();

        cut.WaitForAssertion(() => Assert.AreEqual(failures - 1, Count(cut.Markup, message), "The retry loaded what had failed."), timeout);
    }

    [TestMethod]
    [DataRow("assistant", nameof(WorkbenchStrings.AssistantNoHistory))]
    public async Task Empty_Should_SayThereIsNothingYet(string pageKey, string messageKey)
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = Render(ctx, pageKey, new() { Data = WorkbenchDataState.Empty });

        cut.WaitForAssertion(() => Assert.Contains(WorkbenchStrings.ResourceManager.GetString(messageKey)!, cut.Markup), timeout);
    }

    [TestMethod]
    [DataRow("assistant", ".placeholder", nameof(WorkbenchStrings.AssistantHistoryFailed))]
    public async Task Loading_Should_ShowPlaceholdersAndNeverFinish(string pageKey, string placeholders, string failedKey)
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = Render(ctx, pageKey, new() { Data = WorkbenchDataState.Loading });

        cut.WaitForAssertion(() => Assert.IsNotEmpty(cut.FindAll(placeholders)), timeout);

        await Task.Delay(1000);

        Assert.IsNotEmpty(cut.FindAll(placeholders));
        Assert.DoesNotContain(SampleOf(pageKey), cut.Markup);
        Assert.DoesNotContain(WorkbenchStrings.ResourceManager.GetString(failedKey)!, cut.Markup);
    }

    [TestMethod]
    [DataRow("assistant", ".placeholder", nameof(WorkbenchStrings.AssistantHistoryFailed))]
    public async Task Slow_Should_ShowPlaceholdersFirstAndTheDataAfterAWhile(string pageKey, string placeholders, string failedKey)
    {
        await using var ctx = WorkbenchBunit.Create();

        var watch = Stopwatch.StartNew();
        var cut = Render(ctx, pageKey, new() { Data = WorkbenchDataState.Slow });

        cut.WaitForAssertion(() => Assert.IsNotEmpty(cut.FindAll(placeholders)), timeout);
        cut.WaitForAssertion(() => Assert.IsEmpty(cut.FindAll(placeholders)), timeout);
        cut.WaitForAssertion(() => Assert.Contains(SampleOf(pageKey), cut.Markup), timeout);

        Assert.IsGreaterThanOrEqualTo(PlaceholderTimer.SlowLoad, watch.Elapsed.TotalMilliseconds, "The data came as fast as without the slow state.");
        Assert.DoesNotContain(WorkbenchStrings.ResourceManager.GetString(failedKey)!, cut.Markup);
    }

    [TestMethod]
    [DataRow("settings")]
    [DataRow("assistant")]
    public async Task APageThatNeedsSignIn_Should_ShowTheAppsNotAuthorizedPageWhenSignedOut(string pageKey)
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = Render(ctx, pageKey, new() { Auth = WorkbenchAuthState.SignedOut });

        cut.WaitForAssertion(() => Assert.Contains(AppStrings.NotAuthorizedSignedOutTitle, cut.Markup), timeout);
    }

    private static int Count(string markup, string text) => Regex.Matches(markup, Regex.Escape(text)).Count;
}
