namespace Bit.Fabric.E2ETests.Features.Identity;

/// <summary>
/// A new user's whole account on the live site, with the codes the deployment really mails (read through the global
/// admin's <c>/dev-mcp</c>): she signs up on the sign in page, signs out, signs back in with her password, and deletes
/// her account from her settings. Each step in depth is Bit.Fabric.Tests'.
/// </summary>
[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public partial class WebAccountJourneyTests : AppTestBase
{
    protected override IAppOpener AppOpener => new WebAppOpener();

    [TestMethod]
    public async Task ANewUser_Should_SignUpWithTheMailedCode_SignBackIn_AndDeleteHerAccount()
    {
        var page = await OpenApp();
        await WaitUntilInteractive(page);

        var account = await SignUp(page);

        await SignOut(page);

        await SignIn(page, account);

        await page.GoToInApp($"{PageUrls.Settings}/{PageUrls.SettingsSections.Account}");
        await page.GetByText(AppStrings.Delete, new() { Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.DeleteAccount }).ClickAsync();

        var mcp = (await TestSiteAccounts.GlobalAdmin()).Mcp;
        var mailedBefore = await mcp.HangfireJobIds(account.Email, TestContext.CancellationToken);
        await page.GetByRole(AriaRole.Button, new() { Name = BitBlazorUIStrings.DialogOkText }).ClickAsync();

        var signedOut = AppShellPage.AccountMenuButton(page, AppStrings.AccountMenuTitle);
        await AnswerElevatedAccessIfAsked(page, account.Email, mailedBefore, signedOut);
        await Expect(signedOut).ToBeVisibleAsync();

        await using var client = new TestSiteApiClient();
        var refusal = await Assert.ThrowsExactlyAsync<TestSiteApiException>(() => client.SignIn(new() { Email = account.Email, Password = account.Password }, TestContext.CancellationToken));
        Assert.AreNotEqual(HttpStatusCode.OK, refusal.StatusCode);
    }
}
