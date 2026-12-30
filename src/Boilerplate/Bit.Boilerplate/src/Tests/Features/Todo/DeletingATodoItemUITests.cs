using Boilerplate.Server.Api.Features.Identity.Models;
using Boilerplate.Tests.Features.Identity;

namespace Boilerplate.Tests.Features.Todo;

[TestClass, TestCategory("UITest"), Retry(2)]
public class DeletingATodoItemUITests : AppPageTest
{
    /// <summary>The button that was pressed goes with its item, so someone on the keyboard would start again from the top of the app.</summary>
    [TestMethod]
    public async Task AnItemDeletedWithTheKeyboard_Should_LeaveTheFocusOnThePage()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.AddAsync(new UserClaim { UserId = user.Id, ClaimType = AppClaimTypes.FEATURES, ClaimValue = AppFeatures.Todo.Todo_Manage_Self }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, user.Email, cancellationToken);
        await Page.GoToInApp(PageUrls.Todo);

        var newTodo = Page.GetByPlaceholder(AppStrings.TodoAddPlaceholder);
        await newTodo.PressSequentiallyAsync("Buy milk");
        await newTodo.PressAsync("Enter");
        var delete = Page.GetByRole(AriaRole.Button, new() { Name = $"{AppStrings.Delete}: Buy milk", Exact = true });
        await delete.PressAsync("Enter");
        var dialog = Page.GetByRole(AriaRole.Dialog);
        await Expect(dialog.Locator(":focus")).ToHaveCountAsync(1); // The dialog takes the focus as it opens, and an Enter before that would land elsewhere.
        await dialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.Delete, Exact = true }).PressAsync("Enter");

        await Expect(delete).ToHaveCountAsync(0);
        await Expect(dialog).ToHaveCountAsync(0);
        await Expect(Page.Locator("section.app-fill-page")).ToBeFocusedAsync();
    }
}
