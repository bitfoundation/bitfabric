//+:cnd:noEmit
using Bunit;
using AngleSharp.Dom;
using Boilerplate.Client.Core.Components;
using Boilerplate.Workbench.Components.Preview;
using Boilerplate.Workbench.Components.Pages.AppPages;
using Boilerplate.Workbench.Infrastructure.Services.StandIns;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>
/// The not-authorized page's own entry: each case its switch picks says what the page still needs, and doing it right there
/// opens the page it kept back.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class NotAuthorizedCasesTests
{
    private static readonly TimeSpan timeout = TimeSpan.FromSeconds(10);

    //#if (multitenant == true)
    [TestMethod]
    public async Task NoTenant_Should_OpenThePageInTheTenantTheUserPicks()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.NoTenantCase);

        page.Shows(AppStrings.SelectATenant, AppStrings.PendingInvitations, "Leiden shop", WorkbenchStrings.DemoTenantWillow);

        await page.Press(WorkbenchStrings.DemoTenantSummit);

        page.ShowsThePageItKeptBack();
    }

    [TestMethod]
    public async Task Invited_Should_OpenThePageOnceTheInvitationIsAccepted()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.InvitedCase);

        page.Shows(AppStrings.NotAuthorizedInvitedTitle, WorkbenchStrings.DemoTenantSummit);

        await page.Press($"{AppStrings.AcceptInvitation}: {WorkbenchStrings.DemoTenantSummit}");

        page.ShowsThePageItKeptBack();
    }

    [TestMethod]
    public async Task ManyTenants_Should_BeFoundByName()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.ManyTenantsCase);

        page.Shows("Amsterdam shop", "Zwolle shop");

        await page.Type("zwo");

        page.WaitUntil(text => text.Contains("Zwolle shop", StringComparison.Ordinal) && text.Contains("Amsterdam shop", StringComparison.Ordinal) is false);

        await page.Type("nowhere");

        page.Shows(AppStrings.NoTenantHasThisName);

        await page.Type("zwo");
        await page.Press("Zwolle shop");

        page.ShowsThePageItKeptBack();
    }

    [TestMethod]
    public async Task NoTenants_Should_LeadToManageMyTenants()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.NoTenantsCase);

        page.Shows(AppStrings.NotAuthorizedNoTenantTitle);
        page.DoesNotShow(AppStrings.PendingInvitations, AppStrings.YourTenants);

        var links = page.Links(AppStrings.ManageMyTenants);
        Assert.HasCount(1, links);
        Assert.AreEqual(PageUrls.ManageMyTenants, links[0].GetAttribute("href"));
    }

    [TestMethod]
    public async Task Disabled_Should_NameTheTenantAndLeadToManageMyTenants()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.DisabledCase);

        page.Shows(AppStrings.TenantAccessDisabled, string.Format(CultureInfo.CurrentCulture, AppStrings.UserDisabledInTenant, "Leiden shop"));
        page.DoesNotShow(AppStrings.PendingInvitations, AppStrings.YourTenants, AppStrings.NotAuthorizedNoTenantTitle);

        Assert.HasCount(1, page.Links(AppStrings.ManageMyTenants));
    }

    [TestMethod]
    public async Task OtherTenant_Should_NameTheTenantWithoutAccessAndOpenThePageInAnother()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.OtherTenantCase);

        page.Shows(string.Format(CultureInfo.CurrentCulture, AppStrings.NotAuthorizedOtherTenantTitle, WorkbenchStrings.DemoTenantWillow));
        page.DoesNotShow(string.Format(CultureInfo.CurrentCulture, AppStrings.NotAuthorizedStepsLeft, 2));

        await page.Press(WorkbenchStrings.DemoTenantSummit);

        page.ShowsThePageItKeptBack();
    }
    //#endif

    [TestMethod]
    public async Task Privilege_Should_OpenThePageOnceOneDeviceIsSignedOut()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.PrivilegeCase);

        page.Shows(AppStrings.NotAuthorizedDevicesTitle, AppStrings.SignOutOfOneDevice, "Firefox on Linux");

        await page.Press(SignOutOf("Firefox on Linux"));

        page.ShowsThePageItKeptBack();
    }

    [TestMethod]
    public async Task PrivilegeTwo_Should_CountTheDevicesDownAndAskForOneCodeOnly()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.PrivilegeTwoCase);

        page.Shows(StepsLeft(2), string.Format(CultureInfo.CurrentCulture, AppStrings.SignOutOfSomeDevices, 2));

        // Signing a device out asks for the proof the page needs too.
        await page.Press(SignOutOf("Firefox on Linux"));
        page.Shows(AppStrings.ElevatedAccessCodeLabel);
        await page.TypeCode("123456");

        page.Shows(AppStrings.SignOutOfOneDevice);
        page.DoesNotShow(StepsLeft(2));

        await page.Press(SignOutOf("Edge on Windows"));

        page.ShowsThePageItKeptBack();
    }

    [TestMethod]
    public async Task Verify_Should_OfferEveryWayAtOnce()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.VerifyCase);

        page.Shows(AppStrings.ElevatedAccessTitle, AppStrings.ElevatedAccessPasskeyTitle, AppStrings.ElevatedAccessUseAuthenticatorApp, AppStrings.ElevatedAccessSendCode);

        await page.Press(AppStrings.Verify);

        page.ShowsThePageItKeptBack();
    }

    [TestMethod]
    public async Task Code_Should_OpenThePageOnlyWithTheRightOne()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.CodeCase);

        page.Shows(AppStrings.ElevatedAccessSendCode);
        page.DoesNotShow(AppStrings.ElevatedAccessPasskeyTitle, AppStrings.ElevatedAccessCodeLabel);

        await page.Press(AppStrings.ElevatedAccessSendCode);
        page.Shows(AppStrings.ElevatedAccessCodeLabel);

        await page.TypeCode(WorkbenchAccess.WrongCode);
        page.Shows(AppStrings.ElevatedAccessInvalidCode);
        page.DoesNotShow(WorkbenchStrings.NotAuthorizedPageOpened);

        await page.TypeCode("123456");
        page.ShowsThePageItKeptBack();
    }

    [TestMethod]
    public async Task Everything_Should_BeAskedOneStepAtATime()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.EverythingCase);

        //#if (multitenant == true)
        page.Shows(AppStrings.SelectATenant, StepsLeft(3));
        page.DoesNotShow(AppStrings.NotAuthorizedDevicesTitle, AppStrings.ElevatedAccessTitle);
        await page.Press(WorkbenchStrings.DemoTenantSummit);
        //#endif

        page.Shows(AppStrings.NotAuthorizedDevicesTitle, StepsLeft(2));
        page.DoesNotShow(AppStrings.ElevatedAccessTitle);

        await page.Press(SignOutOf("Firefox on Linux"));
        page.Shows(AppStrings.ElevatedAccessCodeLabel);
        await page.TypeCode("123456");

        page.ShowsThePageItKeptBack();
    }

    [TestMethod]
    public async Task Forbidden_Should_AskForNothingAndSayWhoIsSignedIn()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.ForbiddenCase);

        page.Shows(AppStrings.NotAuthorizedAccessTitle, AppStrings.NotAuthorizedWhatYouCanDo, AppStrings.SignInAsDifferentUser, WorkbenchDemoUsers.All[0].Email);
        page.DoesNotShow(AppStrings.NotAuthorizedDevicesTitle, AppStrings.ElevatedAccessTitle, AppStrings.ElevatedAccessSendCode);
        //#if (multitenant == true)
        page.DoesNotShow(AppStrings.SelectATenant);
        //#endif
    }

    [TestMethod]
    public async Task ASignedOutView_Should_AskForSigningInWhateverTheCase()
    {
        foreach (var pageCase in new[] { NotAuthorizedHost.ForbiddenCase, NotAuthorizedHost.VerifyCase })
        {
            await using var page = await CasePage.Open(pageCase, new() { Auth = WorkbenchAuthState.SignedOut });

            page.Shows(AppStrings.NotAuthorizedSignedOutTitle, AppStrings.SignIn);
            page.DoesNotShow(AppStrings.NotAuthorizedAccessTitle, AppStrings.SignInAsDifferentUser, AppStrings.ElevatedAccessTitle);
        }
    }

    [TestMethod]
    public async Task Loading_Should_ShowTheAppsLoadingIndicator()
    {
        await using var page = await CasePage.Open(NotAuthorizedHost.ForbiddenCase, new() { Data = WorkbenchDataState.Loading }, waitForThePage: false);

        page.ShowsTheLoadingIndicator();
        page.DoesNotShow(AppStrings.NotAuthorizedAccessTitle);
    }

    private static string StepsLeft(int count) => string.Format(CultureInfo.CurrentCulture, AppStrings.NotAuthorizedStepsLeft, count);

    private static string SignOutOf(string device) => string.Format(CultureInfo.CurrentCulture, AppStrings.SignOutOfDevice, device);

    /// <summary>The entry's view in one case, driven by what its reader sees.</summary>
    private sealed class CasePage(BunitContext ctx, IRenderedComponent<BlexProvider> cut) : IAsyncDisposable
    {
        private string Text => string.Concat(cut.Nodes.Select(node => node.TextContent));

        public static async Task<CasePage> Open(string pageCase, WorkbenchScenario? scenario = null, bool waitForThePage = true)
        {
            var ctx = WorkbenchBunit.Create();

            ctx.Services.GetRequiredService<WorkbenchScenarioState>().Set((scenario ?? new()).WithSwitch(NotAuthorizedHost.CaseSwitch, pageCase));

            // The app's defaults and its modals around the page, as in PreviewLayout.
            var page = new CasePage(ctx, ctx.Render<BlexProvider>(p => p.AddChildContent<CascadingAuthenticationState>(auth => auth.AddChildContent<AppBitParams>(app => app
                .AddChildContent<PreviewPageView>(view => view.Add(x => x.Page, WorkbenchPageCatalog.Find(NotAuthorizedHost.PageKey)!))
                .AddChildContent<BitModalContainer>()))));

            if (waitForThePage)
            {
                // The app's page shows its loading indicator until it has checked the user's access.
                page.WaitUntil(text => string.IsNullOrWhiteSpace(text) is false);
            }

            return page;
        }

        public void Shows(params string[] texts)
        {
            foreach (var expected in texts)
            {
                cut.WaitForAssertion(() => Assert.Contains(expected, Text), timeout);
            }
        }

        public void DoesNotShow(params string[] texts)
        {
            foreach (var unexpected in texts)
            {
                Assert.DoesNotContain(unexpected, Text);
            }
        }

        public void WaitUntil(Func<string, bool> condition) => cut.WaitForState(() => cut.FindAll(".bit-lds-grid").Count is 0 && condition(Text), timeout);

        public void ShowsTheLoadingIndicator() => cut.WaitForAssertion(() => Assert.IsNotEmpty(cut.FindAll(".bit-lds-grid")), timeout);

        public void ShowsThePageItKeptBack() => Shows(WorkbenchStrings.NotAuthorizedPageOpened);

        public IReadOnlyList<IElement> Links(string name) => [.. cut.FindAll("a").Where(link => link.TextContent.Trim() == name)];

        // Found and used on the renderer's dispatcher, so no render replaces the element in between.
        public async Task Press(string name)
        {
            IElement? Button() => cut.FindAll("button").FirstOrDefault(button => button.HasAttribute("disabled") is false
                && (button.GetAttribute("aria-label") ?? button.TextContent.Trim()) == name);

            cut.WaitForState(() => Button() is not null, timeout);
            await cut.InvokeAsync(() => Button()!.Click());
        }

        public Task Type(string text) => cut.InvokeAsync(() => cut.Find("input").Input(text));

        /// <summary>As its last digit is typed: the code is bound, then handed over.</summary>
        public async Task TypeCode(string code)
        {
            var input = cut.FindComponent<BitOtpInput>();

            await input.InvokeAsync(async () =>
            {
                await input.Instance.ValueChanged.InvokeAsync(code);
                await input.Instance.OnFill.InvokeAsync(code);
            });
        }

        public ValueTask DisposeAsync() => ctx.DisposeAsync();
    }
}
