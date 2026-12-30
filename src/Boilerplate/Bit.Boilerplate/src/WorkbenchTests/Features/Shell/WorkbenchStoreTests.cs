namespace Boilerplate.WorkbenchTests.Features.Shell;

/// <summary>
/// The shell's store holds the views and their settings, which the address mirrors and links carry, so its actions are
/// what decide what a reviewer sees after every click.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class WorkbenchStoreTests
{
    private static WorkbenchStore NewStore()
    {
        var store = new WorkbenchStore();
        new BlexManager().Register(store);
        return store;
    }

    [TestMethod]
    public void EditTextAndATab_Should_BringTheFoldedSideColumnBack()
    {
        var store = NewStore();

        store.ToggleInspector();
        store.SetMode(WorkbenchModes.Comment);

        Assert.IsTrue(store.IsInspectorCollapsed, "Comment mode works on the canvas, so the column stays folded.");

        store.SetMode(WorkbenchModes.Text);

        Assert.IsFalse(store.IsInspectorCollapsed);
        Assert.AreEqual(WorkbenchModes.Text, store.Mode);

        store.ToggleInspector();
        store.ShowColumn(WorkbenchModes.ReviewColumn);

        Assert.IsFalse(store.IsInspectorCollapsed);
        Assert.AreEqual(WorkbenchModes.ReviewColumn, store.Column);
    }

    [TestMethod]
    public void AddPane_Should_AddTheSelectedViewOnTheNextKindOfDevice()
    {
        var store = NewStore();

        store.ChangeScenario(new() { Theme = WorkbenchThemeMode.Dark, Rotated = true });
        store.AddPane();

        Assert.HasCount(2, store.Panes);
        Assert.AreEqual(store.Panes.Last().Id, store.SelectedPaneId, "The new view is selected.");
        Assert.AreEqual(DeviceKind.Tablet, store.SelectedPane.Scenario.DevicePreset.Kind, "A phone gets a tablet.");
        Assert.AreEqual(WorkbenchThemeMode.Dark, store.SelectedPane.Scenario.Theme, "The new view copies the selected one.");
        Assert.IsFalse(store.SelectedPane.Scenario.Rotated);

        store.AddPane();
        Assert.AreEqual(DeviceKind.Desktop, store.SelectedPane.Scenario.DevicePreset.Kind, "A tablet gets a desktop.");

        store.AddPane();
        Assert.AreEqual(DeviceKind.Phone, store.SelectedPane.Scenario.DevicePreset.Kind, "Anything else gets a phone.");
    }

    [TestMethod]
    public void RemovePane_Should_KeepTheLastViewAndMoveTheSelectionToTheFirst()
    {
        var store = NewStore();

        store.RemovePane("1");
        Assert.HasCount(1, store.Panes, "The last view can't be removed.");

        store.AddPane();
        store.RemovePane("2");

        Assert.HasCount(1, store.Panes);
        Assert.AreEqual("1", store.SelectedPaneId);
    }

    [TestMethod]
    public void SelectPane_Should_IgnoreAViewThatIsGone()
    {
        var store = NewStore();

        store.AddPane();
        store.SelectPane("1");
        store.SelectPane("42");

        Assert.AreEqual("1", store.SelectedPaneId);
    }

    [TestMethod]
    public void ChangeScenario_Should_CopyWhatChangedToTheOtherViewsButNeverTheirDevice()
    {
        var store = NewStore();

        store.AddPane();
        store.AddPane();

        var first = store.Panes[0].Id;
        var devices = store.Panes.Skip(1).Select(p => p.Scenario.Device).ToArray();

        store.SelectPane(first);
        store.ChangeScenario(store.SelectedPane.Scenario with { Theme = WorkbenchThemeMode.Dark, Culture = "fa-IR", Design = AppDesignSystems.Current.Key, Device = "pixel-10", Rotated = true });

        var others = store.Panes.Where(p => p.Id != first).Select(p => p.Scenario).ToArray();

        Assert.AreEqual("pixel-10", store.SelectedPane.Scenario.Device);
        Assert.IsTrue(others.All(s => s.Theme is WorkbenchThemeMode.Dark && s.Culture == "fa-IR" && s.Design == AppDesignSystems.Current.Key));
        Assert.AreSequenceEqual(devices, others.Select(s => s.Device).ToArray());
        Assert.IsTrue(others.All(s => s.Rotated is false));
    }

    [TestMethod]
    public void ChangeScenario_Should_CopyOnlyTheSwitchThatChanged()
    {
        var store = NewStore();

        store.CompareSwitch("amount", ["normal", "few", "many"]);
        store.SelectPane(store.Panes[0].Id);

        store.ChangeScenario(store.SelectedPane.Scenario.WithSwitch("names", "long"));

        Assert.AreSequenceEqual(new string?[] { null, "few", "many" }, store.Panes.Select(p => p.Scenario.GetSwitch("amount")).ToArray(),
            "Each view keeps its own value of the switch it was compared on.");
        Assert.IsTrue(store.Panes.All(p => p.Scenario.GetSwitch("names") is "long"));
    }

    [TestMethod]
    public void ReportScenario_Should_ChangeOnlyTheViewThatReportedIt()
    {
        var store = NewStore();

        store.AddPane();
        store.ReportScenario("1", new() { Theme = WorkbenchThemeMode.Dark });

        Assert.AreEqual(WorkbenchThemeMode.Dark, store.Panes[0].Scenario.Theme);
        Assert.AreEqual(WorkbenchThemeMode.System, store.Panes[1].Scenario.Theme);
    }

    [TestMethod]
    public void ResizeAndRotate_Should_ChangeOnlyThatView()
    {
        var store = NewStore();

        store.AddPane();
        store.ResizePane("1", 900, 700);
        store.RotatePane("2");

        Assert.AreEqual(DevicePresets.CustomKey, store.Panes[0].Scenario.Device);
        Assert.AreEqual((900, 700), (store.Panes[0].Scenario.Width, store.Panes[0].Scenario.Height));
        Assert.IsTrue(store.Panes[1].Scenario.Rotated);
        Assert.IsFalse(store.Panes[0].Scenario.Rotated);
    }

    [TestMethod]
    public void CompareDesignSystems_Should_ShowEachOfTheProjectsDesignSystemsTheAppsOwnFirst()
    {
        var store = NewStore();

        store.Compare("designs");

        Assert.AreSequenceEqual(AppDesignSystems.All.ToArray(), store.Panes.Select(p => p.Scenario.DesignSystem).ToArray(), SequenceOrder.InAnyOrder);
        Assert.AreEqual(AppDesignSystems.Current, store.Panes[0].Scenario.DesignSystem);
    }

    [TestMethod]
    public void OtherPageQueryString_Should_KeepTheDesignSystem()
    {
        var store = NewStore();

        store.ChangeScenario(new WorkbenchScenario { Design = AppDesignSystems.Current.Key });

        var otherPage = NewStore();
        otherPage.OpenUrl(store.OtherPageQueryString);

        Assert.AreEqual(AppDesignSystems.Current.Key, otherPage.SelectedPane.Scenario.Design);
    }

    [TestMethod]
    public void TheQueryString_Should_BringBackOneViewOrSeveralAndTheZoom()
    {
        var store = NewStore();

        store.ChangeScenario(new() { Theme = WorkbenchThemeMode.Dark });
        store.SetZoom("50");

        ExpectTheSameViewsFromItsAddress(store);

        store.AddPane();

        ExpectTheSameViewsFromItsAddress(store);
    }

    private static void ExpectTheSameViewsFromItsAddress(WorkbenchStore store)
    {
        var restored = NewStore();
        restored.OpenUrl(store.QueryString);

        Assert.AreSequenceEqual(store.Panes.Select(p => p.Scenario).ToArray(), restored.Panes.Select(p => p.Scenario).ToArray());
        Assert.AreEqual(store.Zoom, restored.Zoom);
    }

    [TestMethod]
    public void OpenUrl_Should_LeaveTheViewsAloneWhenTheAddressNamesNoScenario()
    {
        var store = NewStore();

        store.AddPane();
        store.OpenUrl("?zoom=75&utm_source=mail");

        Assert.HasCount(2, store.Panes);
        Assert.AreEqual("75", store.Zoom);
    }

    [TestMethod]
    public void OpenUrl_Should_ReplaceTheViewsWithTheOnesALinkNames()
    {
        var store = NewStore();

        store.AddPane();
        store.OpenUrl("?data=empty&device=ipad-mini");

        Assert.HasCount(1, store.Panes);
        Assert.AreEqual(WorkbenchDataState.Empty, store.SelectedPane.Scenario.Data);
        Assert.AreEqual("ipad-mini", store.SelectedPane.Scenario.Device);
    }

    [TestMethod]
    [DataRow("consent=ask")]
    [DataRow("contrast=more")]
    [DataRow("transparency=reduce")]
    public void OpenUrl_Should_TakeALinkThatOnlySetsOneSetting(string setting)
    {
        var store = NewStore();

        store.OpenUrl($"?{setting}");

        Assert.Contains(setting, store.QueryString);
    }

    [TestMethod]
    public void OpenUrl_Should_TakeALinkThatOnlySetsASwitch()
    {
        var store = NewStore();

        store.OpenUrl("?sw-amount=few");

        Assert.AreEqual("few", store.SelectedPane.Scenario.GetSwitch("amount"));
    }

    [TestMethod]
    public void TheReviewersName_Should_BeTrimmedAndABlankOneDropped()
    {
        var store = NewStore();

        store.NameReviewer("  Sarah  ");
        Assert.AreEqual("Sarah", store.ReviewerName);

        store.NameReviewer("   ");
        Assert.IsNull(store.ReviewerName);
    }
}
