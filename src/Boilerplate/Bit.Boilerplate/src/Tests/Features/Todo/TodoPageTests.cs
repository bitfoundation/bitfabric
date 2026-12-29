using Bunit;
using Boilerplate.Shared.Features.Todo;
using Boilerplate.Client.Core.Components.Pages;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Todo;

[TestClass]
public class TodoPageTests
{
    /// <summary>An item the user adds while the list still loads can come back from both requests, and is in the list once.</summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task AnItemAddedWhileTheListLoads_Should_BeInTheListOnce()
    {
        TaskCompletionSource<TodoItemDto> creation = new();
        TaskCompletionSource<List<TodoItemDto>> loading = new();

        var todoItemController = A.Fake<ITodoItemController>();
        A.CallTo(() => todoItemController.Get(A<CancellationToken>._)).Returns(loading.Task);
        A.CallTo(() => todoItemController.Create(A<TodoItemDto>._, A<CancellationToken>._)).Returns(creation.Task);

        static TodoItemDto AddedItem() => new() { Id = "1", Title = "Buy milk", UpdatedAt = DateTimeOffset.UtcNow };

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddSingleton(todoItemController));

        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<TodoPage>());

        await page.Find($"input[placeholder='{AppStrings.TodoAddPlaceholder}']").InputAsync(new() { Value = "Buy milk" });
        var adding = page.Find($"button[title='{AppStrings.Add}']").ClickAsync(new());

        await page.InvokeAsync(() => loading.SetResult([AddedItem()]));
        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".todo-item")));

        await page.InvokeAsync(() => creation.SetResult(AddedItem()));
        await adding;

        Assert.HasCount(1, page.FindAll(".todo-item"));
    }

    /// <summary>A phone's keyboard adds a space after a suggested word.</summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task ASearchThatEndsWithASpace_Should_FindTheItem()
    {
        var todoItemController = A.Fake<ITodoItemController>();
        A.CallTo(() => todoItemController.Get(A<CancellationToken>._)).Returns([new() { Id = "1", Title = "Buy milk", UpdatedAt = DateTimeOffset.UtcNow }, new() { Id = "2", Title = "Call the bank", UpdatedAt = DateTimeOffset.UtcNow }]);

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddSingleton(todoItemController));

        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<TodoPage>());
        page.WaitForAssertion(() => Assert.HasCount(2, page.FindAll(".todo-item")));

        await page.Find($"input[placeholder='{AppStrings.TodoSearchPlaceholder}']").InputAsync(new() { Value = "milk " });

        page.WaitForAssertion(() => Assert.Contains("Buy milk", Assert.ContainsSingle(page.FindAll(".todo-item")).TextContent));
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task ATickThatCouldntBeSaved_Should_BeTakenBack()
    {
        var todoItemController = A.Fake<ITodoItemController>();
        A.CallTo(() => todoItemController.Get(A<CancellationToken>._)).Returns([new() { Id = "1", Title = "Buy milk", UpdatedAt = DateTimeOffset.UtcNow }]);
        A.CallTo(() => todoItemController.Update(A<TodoItemDto>._, A<CancellationToken>._)).ThrowsAsync(new TransientException("offline"));

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddSingleton(todoItemController));

        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<TodoPage>());

        await page.WaitForElement(".todo-item input[type=checkbox]").ClickAsync(new());

        A.CallTo(() => todoItemController.Update(A<TodoItemDto>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        page.WaitForAssertion(() => Assert.DoesNotContain("line-through", page.Markup));
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task ASecondEnter_Should_NotAddTheItemAgain()
    {
        TaskCompletionSource<TodoItemDto> creation = new();

        var todoItemController = A.Fake<ITodoItemController>();
        A.CallTo(() => todoItemController.Create(A<TodoItemDto>._, A<CancellationToken>._)).Returns(creation.Task);

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddSingleton(todoItemController));

        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<TodoPage>());
        AngleSharp.Dom.IElement NewTodo() => page.Find($"input[placeholder='{AppStrings.TodoAddPlaceholder}']");

        await NewTodo().InputAsync(new() { Value = "Buy milk" });
        var adding = NewTodo().KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        var again = NewTodo().KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        await NewTodo().InputAsync(new() { Value = "Call the bank" });

        await page.InvokeAsync(() => creation.SetResult(new() { Id = "1", Title = "Buy milk", UpdatedAt = DateTimeOffset.UtcNow }));
        await Task.WhenAll(adding, again);

        A.CallTo(() => todoItemController.Create(A<TodoItemDto>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        Assert.AreEqual("Call the bank", NewTodo().GetAttribute("value"));
    }
}
