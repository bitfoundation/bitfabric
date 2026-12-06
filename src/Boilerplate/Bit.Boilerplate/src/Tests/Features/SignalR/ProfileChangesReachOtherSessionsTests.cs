namespace Boilerplate.Tests.Features.SignalR;

[TestClass, TestCategory("UITest"), Retry(2)]
public partial class ProfileChangesReachOtherSessionsTests : AppPageTest
{
    /// <summary>
    /// A user signed in on two devices changes her name, then her picture, on one of them, and the other's header shows
    /// each change at once - pushed over SignalR, with no reload.
    /// </summary>
    [TestMethod]
    public async Task ProfileChangesReachOtherSessions()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer(Context);
        await server.Build().Start(cancellationToken);

        // A per-run account: tests share the database, and another test signs into a seeded one.
        var email = MagicLinkSignInUtils.NewTestEmail();

        // ---- Device A, the editor: the first sign-in registers and confirms the account ----
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, email, cancellationToken);

        // ---- Device B: a second session of the same user ----
        await using var otherContext = await NewBrowserContext(server);
        var otherPage = await otherContext.NewPageAsync();

        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(otherPage, server, email, cancellationToken);

        var otherPersona = otherPage.Locator(".bit-prs.persona").First;
        await Expect(otherPersona).ToBeVisibleAsync();

        // The push goes only to sessions whose hub connection the server holds, and SignalR is out of Playwright's sight.
        await WaitForConnectedSessions(server, email, expected: 2);

        // ---- A changes her name, and B's header shows it ----
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.Settings}/{PageUrls.SettingsSections.Profile}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        // A name typed into the pre-rendered field is thrown away by hydration, and Save would send the old one.
        await Page.WaitForBlazorInteractive();

        var newFullName = $"Realtime Update {Guid.NewGuid():N}";

        await Page.GetByPlaceholder(AppStrings.FullName).FillEnsuringStable(newFullName);
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }).ClickAsync();
        await Expect(BitSnackBarUtils.GetSnackBar(Page, AppStrings.ProfileUpdatedSuccessfullyMessage)).ToBeVisibleAsync();

        await Expect(otherPersona).ToContainTextAsync(newFullName);

        // ---- A uploads a picture, and B's header shows it ----
        var userId = await TestAccountUtils.ReadUserId(server, email, cancellationToken);
        var pictureOfTheUser = new Regex($"/api/v1/Attachment/GetAttachment/{userId}/UserProfileImageSmall", RegexOptions.IgnoreCase);

        // The persona shows initials until there is a picture.
        var otherAvatar = otherPage.Locator("header .persona img").First;
        await Expect(otherAvatar).ToHaveCountAsync(0);

        // Through the section's own link: the chat panel has a file input of its own, earlier in the page.
        var fileChooser = await Page.RunAndWaitForFileChooserAsync(async () =>
            await Page.GetByText(AppStrings.UploadNewImage, new() { Exact = true }).ClickAsync());

        await fileChooser.SetFilesAsync(new FilePayload
        {
            Name = "profile.png",
            MimeType = "image/png",
            // At least the 256 x 256 the small profile image needs.
            Buffer = TestImageFactory.Solid(TestImageFactory.Teal, 320, 320)
        });

        var imageEditor = Page.Locator(".image-editor");
        var save = imageEditor.GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true });
        await Expect(save).ToBeEnabledAsync();
        await save.ClickAsync();
        await Expect(imageEditor).ToBeHiddenAsync();

        await Expect(Page.Locator("header .persona img").First).ToHaveAttributeAsync("src", pictureOfTheUser);
        await Expect(otherAvatar).ToHaveAttributeAsync("src", pictureOfTheUser);
    }

    /// <summary>Waits until the user's sessions hold a SignalR connection, as each browser's hub registers its own.</summary>
    private async Task WaitForConnectedSessions(AppTestServer server, string email, int expected)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (true)
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();

            var connected = await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions
                .IgnoreQueryFilters()
                .CountAsync(session => session.User!.Email == email && session.SignalRConnectionId != null, TestContext.CancellationToken);

            if (connected >= expected)
                return;

            Assert.IsLessThan(deadline, DateTimeOffset.UtcNow, $"Only {connected} of {expected} sessions of '{email}' connected to the hub.");

            await Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.CancellationToken);
        }
    }
}
