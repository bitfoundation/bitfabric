using Bunit;
using Boilerplate.Shared.Features.Todo;
using Boilerplate.Client.Core.Components.Pages;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Todo;

/// <summary>An item the user adds while the list still loads can come back from both requests, and is in the list once.</summary>
[TestClass]
public class TodoPageTests
{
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
}
