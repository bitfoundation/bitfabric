//+:cnd:noEmit
using Bunit;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Server.Api.Features.Identity.Services;
using Boilerplate.Server.Api.Resources;
using Boilerplate.Client.Core.Components.Pages.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

[TestClass, TestCategory("UITest"), TestCategory("Localization"), Retry(2)]
public partial class TenantInvitationTests : AppPageTest
{
    /// <summary>
    /// A team's whole invitation journey, across two browsers: a new user creates her store and invites an address nobody
    /// owns yet. Until the invitee accepts, the store doesn't see her. The mailed link opens the page that accepts it, she
    /// signs in for the first time there, and where a page needs a store she accepts right away. She
    /// leaves, and declines what is left of the invitation. The invitation e-mail is written in the invitee's language,
    /// and a global admin, who sees every store anyway, is offered no invitation to accept.
    /// </summary>
    [TestMethod]
    public async Task TenantInvitation()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        // ---- Browser 1: a new user creates her store, which makes her its admin ----
        var adminEmail = MagicLinkSignInUtils.NewTestEmail();
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, adminEmail, cancellationToken);

        // Sub-domain rules apply to the name; a lowercase Guid qualifies.
        var tenantName = Guid.NewGuid().ToString();
        await CreateTenant(Page, tenantName);

        // ---- She invites an address nobody owns yet, which the invitation itself registers as a pending member ----
        var invitedEmail = MagicLinkSignInUtils.NewTestEmail();
        await InviteUserToCurrentTenant(Page, server, invitedEmail);

        // ---- Until it's accepted, the store sees nothing of the invitee: not in its users, not in its roles ----
        await AssertUserInTenantUsersList(Page, invitedEmail, shouldExist: false);

        // ---- The Users page invites too, and sends the open invitation again ----
        var firstInvitation = await server.WaitForCapturedEmail(invitedEmail, email => email.Kind is CapturedEmailKind.TenantInvitation, cancellationToken);
        await Page.GetByRole(AriaRole.Button, new() { Name = string.Format(AppStrings.InviteUserToTenant, tenantName), Exact = true }).ClickAsync();
        var inviteDialog = Page.GetByRole(AriaRole.Dialog);
        await Expect(inviteDialog.GetByPlaceholder(AppStrings.EmailPlaceholder)).ToBeVisibleAsync();
        await inviteDialog.GetByRole(AriaRole.Button, new() { Name = $"{AppStrings.Resend}: {invitedEmail}" }).ClickAsync();
        await server.WaitForCapturedEmail(invitedEmail, email => email.Kind is CapturedEmailKind.TenantInvitation && ReferenceEquals(email, firstInvitation) is false, cancellationToken);
        await inviteDialog.GetByRole(AriaRole.Button, new() { Name = AppStrings.Close }).ClickAsync();
        await Expect(inviteDialog).ToHaveCountAsync(0);

        var invitedUserId = await TestAccountUtils.ReadUserId(server, invitedEmail, cancellationToken);
        var adminAccessToken = await ReadAccessToken(Page);

        // The invitation already gave her the store's members role, which is the state in which gating on the role alone leaked her profile.
        Assert.DoesNotContain(user => user.Id == invitedUserId, await RoleUsers(server, adminAccessToken, await ReadTenantMembersRoleId(server, tenantName)),
            "A store reads the e-mail, phone number and full name of anyone it merely typed into the invite box.");

        // ---- Browser 2: the invitee follows the mailed link, signed out ----
        await using var invitedContext = await NewBrowserContext(server);
        var invitedPage = await invitedContext.NewPageAsync();

        var invitation = await server.WaitForCapturedEmail(invitedEmail, captured => captured.Kind is CapturedEmailKind.TenantInvitation, cancellationToken);
        Assert.AreEqual(PageUrls.ManageMyTenants, invitation.Link!.AbsolutePath, "The invitation has to lead to the page that accepts it, not to the home page.");

        await invitedPage.GotoAsync(new Uri(server.WebAppAddress, invitation.Link.PathAndQuery).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await invitedPage.WaitForBlazorInteractive();
        await invitedPage.Locator("section").Filter(new() { HasText = AppStrings.NotAuthorizedSignedOutTitle })
            .GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn }).ClickAsync();

        await Expect(invitedPage.GetByPlaceholder(AppStrings.EmailPlaceholder)).ToHaveValueAsync(invitedEmail);

        // Her first sign-in, as a self-registered user's: an account an invitation created is a real account.
        await MagicLinkSignInUtils.RequestMagicLinkAndOtpOnCurrentPanel(invitedPage, invitedEmail);
        var (_, otpCode) = await MagicLinkSignInUtils.ReadConfirmationEmail(server, invitedEmail, cancellationToken);
        await BitOtpInputUtils.FillOtpInputs(invitedPage, otpCode);

        await invitedPage.WaitForURLAsync(url => new Uri(url).AbsolutePath.EndsWith(PageUrls.ManageMyTenants, StringComparison.OrdinalIgnoreCase));
        await Expect(AcceptButton(invitedPage)).ToBeVisibleAsync();

        //#if (module == "Admin")
        // Pending, so no store is selected for her and the dashboard is off-limits.
        await AssertDashboardAccessible(invitedPage, accessible: false);
        //#endif

        // Signing in accepted nothing.
        await AssertUserInTenantUsersList(Page, invitedEmail, shouldExist: false);

        // ---- A page that needs a store offers her the invitation, and she accepts it right there ----
        await invitedPage.GoToInApp(PageUrls.Users);

        await Expect(invitedPage.GetByText(AppStrings.NotAuthorizedInvitedTitle)).ToBeVisibleAsync();
        await Expect(invitedPage.GetByRole(AriaRole.Button, new() { Name = AppStrings.ManageMyTenants }).Or(invitedPage.GetByRole(AriaRole.Link, new() { Name = AppStrings.ManageMyTenants })).First).ToBeVisibleAsync();

        var acceptHere = AcceptButton(invitedPage);
        await Expect(acceptHere).ToBeVisibleAsync();
        await Expect(acceptHere.Locator("xpath=..")).ToContainTextAsync(tenantName);

        await acceptHere.ClickAsync();

        // Signed into the store now, whose members don't see its users.
        await Expect(invitedPage.GetByText(AppStrings.NotAuthorizedAccessTitle)).ToBeVisibleAsync();
        await Expect(invitedPage.GetByText(AppStrings.NotAuthorizedInvitedTitle)).ToHaveCountAsync(0);

        await invitedPage.GoToInApp(PageUrls.ManageMyTenants);
        await Expect(invitedPage.GetByText(tenantName).First).ToBeVisibleAsync();
        await Expect(AcceptButton(invitedPage)).ToHaveCountAsync(0);

        //#if (module == "Admin")
        await AssertDashboardAccessible(invitedPage, accessible: true);
        //#endif

        await AssertUserInTenantUsersList(Page, invitedEmail, shouldExist: true);

        // ---- The invitation e-mail is written in the invitee's language, not the inviter's ----
        // Only where there is more than one language to be in.
        if (CultureInfoManager.InvariantGlobalization is false)
        {
            await AssertTheInvitationIsWrittenInTheInviteesLanguage(server, await ReadAccessToken(invitedPage), invitedUserId, invitedEmail);
        }

        // ---- She leaves the store: back to a pending invitation, out of its users ----
        await LeaveTenant(invitedPage, server, invitedEmail);

        //#if (module == "Admin")
        await AssertDashboardAccessible(invitedPage, accessible: false);
        //#endif

        await AssertUserInTenantUsersList(Page, invitedEmail, shouldExist: false);

        // ---- And declines what is left of the invitation, which then is gone for good ----
        await invitedPage.GoToInApp(PageUrls.ManageMyTenants);
        await invitedPage.WaitForBlazorInteractive();
        await invitedPage.GetByRole(AriaRole.Button, new() { Name = AppStrings.DeclineInvitation }).ClickAsync();
        await invitedPage.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = AppStrings.DeclineInvitation }).ClickAsync();

        await ElevateIfAsked(invitedPage, server, invitedEmail);

        await Expect(invitedPage.GetByText(tenantName)).ToHaveCountAsync(0);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            Assert.IsFalse(await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantMemberships.AnyAsync(membership => membership.UserId == invitedUserId, cancellationToken),
                "A declined invitation has to be deleted, or it sits in a stranger's list forever: the store's admin can't remove it either.");
        }

        // ---- A global admin is listed every store, so none of them is an invitation for her to accept ----
        await using var ctx = server.CreateBunitContext();

        TenantDto member = new() { Id = Guid.NewGuid(), Name = "alpha", Title = "Alpha", CurrentUserMembershipStatus = TenantMembershipStatus.Member };
        TenantDto invited = new() { Id = Guid.NewGuid(), Name = "beta", CurrentUserMembershipStatus = TenantMembershipStatus.Invited };
        TenantDto notJoined = new() { Id = Guid.NewGuid(), Name = "delta", CurrentUserMembershipStatus = TenantMembershipStatus.None };

        var list = ctx.Render<CascadingAuthenticationState>(parameters => parameters
            .AddChildContent<TenantSwitchList>(switchList => switchList
                .Add(p => p.Tenants, [member, invited, notJoined])
                .Add(p => p.IsGlobalAdmin, true)
                .Add(p => p.OnSwitch, _ => Task.CompletedTask)));

        Assert.DoesNotContain(AppStrings.AcceptInvitation, list.Markup, "Accepting by mistake would cost a global admin her view across every store.");

        foreach (var name in new[] { "Alpha", "beta", "delta" })
        {
            Assert.HasCount(1, list.FindAll("button").Where(button => button.TextContent.Contains(name, StringComparison.Ordinal)), $"{name} has to be offered as a store to switch into.");
        }
    }

    /// <summary>
    /// Rendered by the real IdentityEmailService - the test server only captures identity e-mails - with Hangfire faked,
    /// so the subject and body are read off the delivery job: the hand-off to SMTP.
    /// </summary>
    private async Task AssertTheInvitationIsWrittenInTheInviteesLanguage(AppTestServer server, string inviteeAccessToken, Guid inviteeId, string inviteeEmail)
    {
        // Her client reports her language through the real write path.
        using (var httpClient = server.CreateRawHttpClient())
        using (var updateSession = new HttpRequestMessage(HttpMethod.Post, "api/v1/User/UpdateSession")
        {
            Content = JsonContent.Create(new UpdateUserSessionRequestDto { CultureName = "fa-IR", AppVersion = "1.0.0-test", PlatformType = AppPlatform.Type },
                server.WebApp.Services.GetRequiredService<JsonSerializerOptions>().GetTypeInfo<UpdateUserSessionRequestDto>())
        })
        {
            updateSession.Headers.Authorization = new AuthenticationHeaderValue("Bearer", inviteeAccessToken);
            (await httpClient.SendAsync(updateSession, TestContext.CancellationToken)).EnsureSuccessStatusCode();
        }

        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        // The templates read the request for the footer's links, and a bare scope has none.
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider,
            Request = { Scheme = server.WebAppAddress.Scheme, Host = new HostString(server.WebAppAddress.Authority) }
        };

        var invitee = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(user => user.Id == inviteeId, TestContext.CancellationToken);

        Job? enqueuedJob = null;
        var backgroundJobClient = A.Fake<IBackgroundJobClient>();
        A.CallTo(() => backgroundJobClient.Create(A<Job>._, A<IState>._))
            .Invokes((Job job, IState _) => enqueuedJob = job)
            .Returns("captured-job-id");

        var emailService = ActivatorUtilities.CreateInstance<IdentityEmailService>(scope.ServiceProvider, backgroundJobClient);

        var originalCulture = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);

        try
        {
            // The inviter's own request culture, the one the e-mail must not be written in.
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfoManager.GetCultureInfo("sv-SE")!;

            await emailService.SendTenantInvitation(invitee, "Inviter Adminsson", "Contoso", server.WebAppAddress, TestContext.CancellationToken);

            Assert.AreEqual("sv-SE", CultureInfo.CurrentUICulture.Name, "The rest of the inviter's request is still in her language.");
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = originalCulture;
        }

        Assert.IsNotNull(enqueuedJob, "No e-mail delivery job was enqueued.");

        // EmailServiceJobsRunner.SendEmailJob(toEmailAddress, toName, subject, body); decoded, as HtmlRenderer writes Persian as entities.
        Assert.AreEqual(inviteeEmail, (string?)enqueuedJob.Args[0]);
        var body = System.Net.WebUtility.HtmlDecode((string?)enqueuedJob.Args[3]);

        var persian = CultureInfoManager.GetCultureInfo("fa-IR")!;

        Assert.AreEqual(string.Format(ApiStrings.ResourceManager.GetString(nameof(ApiStrings.TenantInvitationSubject), persian)!, "Inviter Adminsson", "Contoso"), (string?)enqueuedJob.Args[2]);
        Assert.IsNotNull(body);
        Assert.Contains(ApiStrings.ResourceManager.GetString(nameof(ApiStrings.TenantInvitationButton), persian)!, body);
        Assert.Contains("lang=\"fa-IR\"", body, "The e-mail has to declare the language it is written in.");
    }

    private static ILocator AcceptButton(IPage page) => page.GetByRole(AriaRole.Button, new() { Name = AppStrings.AcceptInvitation });

    private static Task<string> ReadAccessToken(IPage page) =>
        page.EvaluateAsync<string>("() => localStorage.getItem('access_token') ?? sessionStorage.getItem('access_token')");

    private async Task<UserDto[]> RoleUsers(AppTestServer server, string accessToken, Guid roleId)
    {
        using var httpClient = server.CreateRawHttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"api/v1/RoleManagement/GetMembers/{roleId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync(server.WebApp.Services.GetRequiredService<JsonSerializerOptions>().GetTypeInfo<PagedResponse<UserDto>>(), TestContext.CancellationToken))!.Items;
    }

    private async Task<Guid> ReadTenantMembersRoleId(AppTestServer server, string tenantName)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await dbContext.Roles
            .Where(role => role.Tenant!.Name == tenantName && role.Name == AppRoles.Members)
            .Select(role => role.Id)
            .SingleAsync(TestContext.CancellationToken);
    }

    private async Task CreateTenant(IPage page, string tenantName)
    {
        await page.GoToInApp(PageUrls.ManageMyTenants);

        // She belongs to no store yet, so the "create" section starts expanded; a value filled before the app listens is lost.
        await page.WaitForBlazorInteractive();

        // The create and the rename forms share the placeholder; the create one comes first. Expanding the section resets
        // its form, so the value has to be confirmed before submitting.
        await page.GetByPlaceholder(AppStrings.EnterTenantName).First.FillEnsuringStable(tenantName);
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }).First.ClickAsync();

        // No step-up code, as her magic link sign-in started elevated. Created, and she is switched into it.
        await Expect(page.GetByText(tenantName).First).ToBeVisibleAsync();
    }

    private async Task InviteUserToCurrentTenant(IPage page, AppTestServer server, string email)
    {
        await page.GoToInApp(PageUrls.ManageMyTenants);

        // The "Invite user to <store>" section, which only the current store's admin sees, by the stable part of its title.
        var inviteHeaderPrefix = AppStrings.InviteUserToTenant.Replace("{0}", "").Trim();
        await page.WaitForBlazorInteractive();
        await page.GetByText(inviteHeaderPrefix).First.ClickAsync();

        // The invitee's number isn't the user's own, which browsers and the Android app offer to a phone field asking for "tel".
        await Expect(page.GetByPlaceholder(AppStrings.PhoneNumberPlaceholder)).ToHaveAttributeAsync("autocomplete", "off");

        // This section's form resets on expanding as well.
        await page.GetByPlaceholder(AppStrings.EmailPlaceholder).FillEnsuringStable(email);
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Invite, Exact = true }).ClickAsync();

        // Still elevated from her magic link sign-in, so no step-up prompt.
        await Expect(BitSnackBarUtils.GetSnackBar(page, AppStrings.UserInvitedSuccessfullyMessage)).ToBeVisibleAsync();
        await server.WaitForBackgroundJobsToComplete(TestContext.CancellationToken);
    }

    private async Task AssertUserInTenantUsersList(IPage page, string email, bool shouldExist)
    {
        await page.GoToInApp(PageUrls.Users);

        // The page loads its users on init, and that re-render wipes a search text filled too eagerly.
        await page.GetByPlaceholder(AppStrings.SearchUsersPlaceholder).FillEnsuringStable(email);

        // A repeat visit changes neither the route nor the search text, so nothing re-queries on its own. Exact, or it
        // also matches the profile's "Refresh the selected user".
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Refresh, Exact = true }).ClickAsync();

        var userItem = page.GetByRole(AriaRole.Option).Filter(new() { HasText = email });

        if (shouldExist)
        {
            await Expect(userItem.First).ToBeVisibleAsync();
        }
        else
        {
            await Expect(page.GetByText(string.Format(AppStrings.NothingMatchesSearch, email))).ToBeVisibleAsync();
            await Expect(userItem).ToHaveCountAsync(0);
        }
    }

    private async Task LeaveTenant(IPage page, AppTestServer server, string email)
    {
        await page.GoToInApp(PageUrls.ManageMyTenants);

        // The buttons' icons leak into their accessible names, so they are matched by substring.
        await page.WaitForBlazorInteractive();
        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.LeaveTenant }).ClickAsync();

        // Confirmed before anything is sent.
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = AppStrings.LeaveTenant }).ClickAsync();

        await ElevateIfAsked(page, server, email);

        // Back to a pending invitation, no longer signed into the store.
        await Expect(AcceptButton(page)).ToBeVisibleAsync();
    }

    /// <summary>Answers the step-up prompt if it comes: the magic link sign-in started elevated, but only for minutes.</summary>
    private async Task ElevateIfAsked(IPage page, AppTestServer server, string email)
    {
        var otpPrompt = page.Locator(".bit-otp-inp").First;

        try
        {
            await otpPrompt.WaitForAsync(new() { Timeout = (float)TimeSpan.FromSeconds(10).TotalMilliseconds });
        }
        catch (TimeoutException)
        {
            return;
        }

        var captured = await server.WaitForCapturedEmail(email, capturedEmail => capturedEmail.Kind is CapturedEmailKind.ElevatedAccess, TestContext.CancellationToken);
        await BitOtpInputUtils.FillOtpInputs(page, captured.Token!);
    }

    //#if (module == "Admin")
    private async Task AssertDashboardAccessible(IPage page, bool accessible)
    {
        await page.GoToInApp(PageUrls.Dashboard);

        // AppPageData renders PageTitle ?? Title, so the document's title is DashboardPageTitle.
        await Expect(page).ToHaveTitleAsync(accessible ? AppStrings.DashboardPageTitle : AppStrings.NotAuthorizedPageTitle);
    }
    //#endif
}
