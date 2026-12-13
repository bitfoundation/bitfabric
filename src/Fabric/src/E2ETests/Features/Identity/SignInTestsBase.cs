namespace Bit.Fabric.E2ETests.Features.Identity;

/// <summary>The member signs in with its password on the app's own sign in page, and out again through the account menu.</summary>
public abstract class SignInTestsBase : AppTestBase
{
    [TestMethod]
    public virtual async Task TheMember_Should_SignInWithItsPassword_AndOutAgain()
    {
        var member = await TestSiteAccounts.Member();

        var page = await OpenApp();
        await WaitUntilInteractive(page);

        await SignIn(page, member);

        await Expect(page.Locator("header .bit-prs.persona").First).ToBeVisibleAsync();

        await SignOut(page);

        await Expect(AppShellPage.AccountMenuButton(page, AppStrings.AccountMenuTitle)).ToBeVisibleAsync();
    }
}
