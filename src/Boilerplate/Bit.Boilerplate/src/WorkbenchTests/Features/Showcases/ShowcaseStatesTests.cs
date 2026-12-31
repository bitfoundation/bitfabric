//+:cnd:noEmit
using System.Diagnostics;
using Bunit;
using Boilerplate.Workbench.Components.Preview;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.WorkbenchTests.Features.Showcases;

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

    //#if (IsInsideProjectTemplate == true)
    /// <summary>The buildings list's placeholders while it loads; its empty and error messages are centered instead.</summary>
    private const string BuildingsPlaceholders = ".list-pane .state:not(.center)";
    //#endif

    /// <summary>Something of each showcase's sample data, which it shows only once the data has come.</summary>
    private static string SampleOf(string pageKey) => pageKey switch
    {
        //#if (IsInsideProjectTemplate == true)
        "buildings" => "Rijksmuseum",
        "shifts" => WorkbenchStrings.ShiftsOpening,
        //#endif
        _ => WorkbenchStrings.AssistantHistoryWeekly
    };

    [TestMethod]
    //#if (IsInsideProjectTemplate == true)
    [DataRow("buildings", nameof(WorkbenchStrings.BuildingsFailedTitle))]
    [DataRow("shifts", nameof(WorkbenchStrings.LoadFailed))]
    //#endif
    [DataRow("assistant", nameof(WorkbenchStrings.AssistantHistoryFailed))]
    public async Task Error_Should_ShowAMessageWithARetryThatWorks(string pageKey, string messageKey)
    {
        await using var ctx = WorkbenchBunit.Create();
        var message = WorkbenchStrings.ResourceManager.GetString(messageKey)!;

        var cut = Render(ctx, pageKey, new() { Data = WorkbenchDataState.Error });

        cut.WaitForAssertion(() => Assert.Contains(message, cut.Markup), timeout);

        var retries = cut.FindAll("button").Where(b => b.TextContent.Trim() is var text && (text == WorkbenchStrings.ShowcaseRetry || text == WorkbenchStrings.AssistantRetry)).ToArray();

        Assert.IsNotEmpty(retries, "Every error offers a retry.");

        var failures = Count(cut.Markup, message);

        retries[0].Click();

        cut.WaitForAssertion(() => Assert.AreEqual(failures - 1, Count(cut.Markup, message), "The retry loaded what had failed."), timeout);
    }

    [TestMethod]
    //#if (IsInsideProjectTemplate == true)
    [DataRow("buildings", nameof(WorkbenchStrings.BuildingsEmptyTitle))]
    [DataRow("shifts", nameof(WorkbenchStrings.ShiftsEmpty))]
    //#endif
    [DataRow("assistant", nameof(WorkbenchStrings.AssistantNoHistory))]
    public async Task Empty_Should_SayThereIsNothingYet(string pageKey, string messageKey)
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = Render(ctx, pageKey, new() { Data = WorkbenchDataState.Empty });

        cut.WaitForAssertion(() => Assert.Contains(WorkbenchStrings.ResourceManager.GetString(messageKey)!, cut.Markup), timeout);
    }

    [TestMethod]
    //#if (IsInsideProjectTemplate == true)
    [DataRow("buildings", BuildingsPlaceholders, nameof(WorkbenchStrings.BuildingsFailedTitle))]
    [DataRow("shifts", "[aria-busy='true']", nameof(WorkbenchStrings.LoadFailed))]
    //#endif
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
    //#if (IsInsideProjectTemplate == true)
    [DataRow("buildings", BuildingsPlaceholders, nameof(WorkbenchStrings.BuildingsFailedTitle))]
    [DataRow("shifts", "[aria-busy='true']", nameof(WorkbenchStrings.LoadFailed))]
    //#endif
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
    //#if (IsInsideProjectTemplate == true)
    [DataRow("buildings")]
    [DataRow("shifts")]
    //#endif
    //#if (module == "Admin")
    [DataRow("dashboard")]
    //#endif
    public async Task APageThatNeedsSignIn_Should_ShowTheAppsNotAuthorizedPageWhenSignedOut(string pageKey)
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = Render(ctx, pageKey, new() { Auth = WorkbenchAuthState.SignedOut });

        cut.WaitForAssertion(() => Assert.Contains(AppStrings.NotAuthorizedSignedOutTitle, cut.Markup), timeout);
    }

    //#if (IsInsideProjectTemplate == true)
    [TestMethod]
    [DataRow(0, true)]
    [DataRow(1, true)]
    [DataRow(2, false)]
    public async Task OnlyThoseWhoManageTheBuildings_Should_BeOfferedToAddOne(int user, bool canAdd)
    {
        await using var ctx = WorkbenchBunit.Create();

        var cut = Render(ctx, "buildings", new() { User = user });

        cut.WaitForAssertion(() => Assert.Contains("Rijksmuseum", cut.Markup), timeout);

        Assert.AreEqual(canAdd, cut.FindAll("button").Any(b => b.TextContent.Trim() == WorkbenchStrings.BuildingsAdd));
    }
    //#endif

    private static int Count(string markup, string text) => Regex.Matches(markup, Regex.Escape(text)).Count;
}
