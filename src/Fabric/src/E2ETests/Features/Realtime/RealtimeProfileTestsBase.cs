namespace Bit.Fabric.E2ETests.Features.Realtime;

/// <summary>
/// A profile picture changed in one session of a user shows in her other sessions at once: the api pushes
/// PROFILE_UPDATED over AppHub to every other session of hers holding a SignalR connection, through the deployment's
/// tunnel, and MainLayout replaces the current user with what it carries. A native app and a browser both connect to the
/// same hub, so the two sessions need not be on the same platform.
/// </summary>
public abstract class RealtimeProfileTestsBase : AppTestBase
{
    /// <summary>
    /// <paramref name="theAppUploads"/> says which of the two sessions posts the picture; the other is a browser of this
    /// test's own. CDP intercepts a WebView's file chooser too, so a native app uploads as well as it watches.
    /// </summary>
    protected async Task AProfilePictureChange_Should_ReachTheUsersOtherSession(bool theAppUploads)
    {
        var browserContext = await NewBrowserContext(Browser);
        RegisterForCleanup(async () => await browserContext.DisposeAsync());
        var browserPage = await browserContext.NewPageAsync();

        await browserPage.GotoAsync(TestSite.WebApp.ToString());
        await WaitUntilInteractive(browserPage);
        var account = await SignUp(browserPage);

        var appPage = await OpenApp();
        await WaitUntilInteractive(appPage);
        await SignIn(appPage, account);

        var uploader = theAppUploads ? appPage : browserPage;
        var watcher = theAppUploads ? browserPage : appPage;

        var watcherAvatar = watcher.Locator("header .persona img").First;
        await Expect(watcherAvatar).ToHaveCountAsync(0);

        await WaitUntilSessionsHoldASignalRConnection(account, sessions: 2);

        await UploadProfilePicture(uploader);

        await Expect(uploader.Locator("header .persona img").First).ToHaveAttributeAsync("src", ProfilePictureUrl());
        await Expect(watcherAvatar).ToHaveAttributeAsync("src", ProfilePictureUrl(), new() { Timeout = 30_000 });
    }

    private static async Task UploadProfilePicture(IPage page)
    {
        await GoToWhenInteractive(page, $"{PageUrls.Settings}/{PageUrls.SettingsSections.Profile}");

        var fileChooser = await page.RunAndWaitForFileChooserAsync(async () =>
            await page.GetByText(AppStrings.UploadNewImage, new() { Exact = true }).ClickAsync());

        await fileChooser.SetFilesAsync(new FilePayload
        {
            Name = "e2e-profile.png",
            MimeType = "image/png",
            Buffer = TestImageFactory.Solid(TestImageFactory.Teal, 320, 320)
        });

        var imageEditor = page.Locator(".image-editor");
        var save = imageEditor.GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true });
        await Assertions.Expect(save).ToBeEnabledAsync();
        await save.ClickAsync();

        await Assertions.Expect(imageEditor).ToBeHiddenAsync();
    }

    /// <summary>
    /// The user's sessions as she sees them in her settings, through a session of her own made for asking, which holds
    /// no connection and so never counts.
    /// </summary>
    private async Task WaitUntilSessionsHoldASignalRConnection(TestSiteAccount account, int sessions)
    {
        await using var client = new TestSiteApiClient();
        await client.SignIn(new() { Email = account.Email, Password = account.Password }, TestContext.CancellationToken);

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1);

        while (true)
        {
            var connected = (await client.Get<List<UserSessionDto>>("api/v1/User/GetUserSessions", TestContext.CancellationToken))
                .Count(session => string.IsNullOrEmpty(session.SignalRConnectionId) is false);

            if (connected >= sessions)
                return;

            Assert.IsLessThan(deadline, DateTimeOffset.UtcNow, $"A minute after signing in, {connected} of {account.Email}'s {sessions} sessions hold a SignalR connection.");

            await Task.Delay(TimeSpan.FromSeconds(1), TestContext.CancellationToken);
        }
    }

    private static Regex ProfilePictureUrl() => new("/api/v1/Attachment/GetAttachment/[0-9a-f-]{36}/UserProfileImageSmall", RegexOptions.IgnoreCase);
}
