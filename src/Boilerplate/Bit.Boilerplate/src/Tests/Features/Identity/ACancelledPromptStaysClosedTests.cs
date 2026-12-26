namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A user or a user group is picked as its row gets the focus. Once the verification ended, picking one asks for a new one,
/// and cancelling that leaves the page as it was, without asking again by itself.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ACancelledPromptStaysClosedTests : AppPageTest
{
    [TestMethod]
    public async Task ACancelledPromptStaysClosed()
    {
        var cancellationToken = TestContext.CancellationToken;
        var verificationLasts = TimeSpan.FromSeconds(45);

        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["Identity:ElevatedAccessExpiration"] = verificationLasts.ToString())
                    .Start(cancellationToken);

        var admin = await TestUser.Create(server, cancellationToken);
        await using var grant = await TestAccountUtils.GrantGlobalAdmin(server, admin.Id, cancellationToken);

        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, admin.Email, cancellationToken);
        var signedInOn = DateTimeOffset.UtcNow;

        var userGroupsPage = await Context.NewPageAsync();
        await Task.WhenAll(Page.GoToInApp(PageUrls.Users), userGroupsPage.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Roles).ToString()));

        ILocator[] rows = [FirstRow(Page, AppStrings.Users), FirstRow(userGroupsPage, AppStrings.UserGroups)];
        await Expect(rows[0]).ToBeVisibleAsync();
        await Expect(rows[1]).ToBeVisibleAsync();

        var endsIn = signedInOn + verificationLasts + TimeSpan.FromSeconds(1) - DateTimeOffset.UtcNow;
        if (endsIn > TimeSpan.Zero)
        {
            await Task.Delay(endsIn, cancellationToken);
        }

        foreach (var row in rows)
        {
            var prompt = row.Page.GetByRole(AriaRole.Dialog, new() { Name = AppStrings.ElevatedAccessTitle });

            // Picking the row once more asks once more.
            for (var pick = 0; pick < 2; pick++)
            {
                await row.ClickAsync();
                await Expect(prompt).ToBeVisibleAsync();

                // The prompt hears Escape only once the focus is in it.
                await Expect(prompt.Locator(":focus")).ToHaveCountAsync(1);
                await row.Page.Keyboard.PressAsync("Escape");
                await Expect(prompt).ToHaveCountAsync(0);

                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                await Expect(prompt).ToHaveCountAsync(0);
            }

            await Expect(row).ToHaveAttributeAsync("aria-selected", "false");
        }
    }

    private static ILocator FirstRow(IPage page, string list) =>
        page.GetByRole(AriaRole.Listbox, new() { Name = list, Exact = true }).GetByRole(AriaRole.Option).First;
}
