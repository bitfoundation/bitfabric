using Boilerplate.Workbench.Components.Pages.AppPages.OfflineTodo;
using Boilerplate.Workbench.Components.Pages.AppPages.OfflineTodo.Data;
using Boilerplate.Workbench.Infrastructure.Services.StandIns;
using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The app's offline to-do page in the Workbench: how it looks synced, offline and with changes the user has to decide about.</summary>
[TestClass, TestCategory("UITest")]
public class OfflineTodoUITests : AppViewPageTest
{
    private ILocator Items => View().Locator(".todo-list").GetByRole(AriaRole.Listitem);

    private ILocator Item(string title) => Items.Filter(new() { HasText = title });

    private ILocator SyncText(string text) => View().GetByRole(AriaRole.Status).GetByText(text, new() { Exact = true });

    private Task Open(string syncCase, string query = "") => OpenWorkbench(OfflineTodoHost.PageKey, $"?{WorkbenchScenario.SwitchQueryPrefix}{OfflineTodoHost.SyncSwitch}={syncCase}{query}");

    [TestMethod]
    public async Task Synced_Should_ShowTheItemsAndTakeAChange()
    {
        await Open(OfflineTodoHost.Synced);

        await Expect(Items).ToHaveCountAsync(5);
        await Expect(SyncText(AppStrings.OfflineTodoSynced)).ToBeVisibleAsync();
        await Expect(Item("Print Emma's badge").GetByAltText("emma.svg", new() { Exact = true })).ToBeVisibleAsync();

        await View().GetByPlaceholder(AppStrings.TodoAddPlaceholder).FillAsync("Water the plants");
        await Press(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.Add, Exact = true }));

        await Expect(Item("Water the plants")).ToBeVisibleAsync();
        await Expect(SyncText(AppStrings.OfflineTodoSynced)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Offline_Should_KeepTheItemsAndTheChangeOnTheDevice()
    {
        await Open(OfflineTodoHost.Offline);

        await Expect(Items).ToHaveCountAsync(5);
        await Expect(Item("Email the Model Y buyer")).ToBeVisibleAsync();
        await Expect(SyncText(AppStrings.OfflineTodoOffline)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Decision_Should_AskAboutTheItemRenamedTwiceAndTheRefusedOne()
    {
        await Open(OfflineTodoHost.NeedsDecision);

        await Expect(SyncText(AppStrings.OfflineTodoNeedsDecision)).ToBeVisibleAsync();
        await Expect(View().GetByText(AppStrings.OfflineTodoRejected, new() { Exact = true })).ToBeVisibleAsync();

        await Press(View().GetByRole(AriaRole.Button, new() { Name = $"{AppStrings.Undo}: {WorkbenchSyncServer.RefusedItem}", Exact = true }));
        await Press(View().GetByRole(AriaRole.Button, new() { Name = $"{AppStrings.OfflineTodoChooseTitle}: Email the Model Y buyer", Exact = true }));
        await Press(View().GetByRole(AriaRole.Dialog).GetByText("Call the Model Y buyer on Monday", new() { Exact = true }));
        await Press(View().GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }));

        await Expect(Item("Call the Model Y buyer on Monday")).ToBeVisibleAsync();
        await Expect(Items).ToHaveCountAsync(5);
        await Expect(SyncText(AppStrings.OfflineTodoSynced)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Many_Should_ScrollToTheLastItem()
    {
        await Open(OfflineTodoHost.Synced, $"&{WorkbenchScenario.SwitchQueryPrefix}{WorkbenchSampleRows.AmountSwitch}={WorkbenchSampleRows.Many}");

        await Expect(Item("Call customer 0006")).ToBeVisibleAsync();

        await View().Locator(".todo-list").EvaluateAsync("list => list.scrollTo(0, list.scrollHeight)");

        await Expect(Item("Send the March invoices")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Empty_Should_SayThereIsNothingToDo()
    {
        await Open(OfflineTodoHost.Synced, "&data=empty");

        await Expect(View().GetByText(AppStrings.NoTodos, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(SyncText(AppStrings.OfflineTodoSynced)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Loading_Should_ShowThatItSyncs()
    {
        await Open(OfflineTodoHost.Synced, "&data=loading");

        await Expect(SyncText(AppStrings.OfflineTodoSyncing)).ToBeVisibleAsync();
        await Expect(View().GetByText(AppStrings.NoTodos, new() { Exact = true })).ToBeHiddenAsync();
    }
}
