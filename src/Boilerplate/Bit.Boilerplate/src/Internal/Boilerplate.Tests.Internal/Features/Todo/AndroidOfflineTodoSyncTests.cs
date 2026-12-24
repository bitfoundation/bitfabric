using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Todo;

/// <summary>
/// What only a device can show: Android's WorkManager starts the app in the background and uploads what was added offline,
/// with nobody opening the app again.
/// <para>
/// Not parallelized: both apps run on the single connected device/emulator (See AndroidSmokeTests).
/// </para>
/// </summary>
[TestClass, TestCategory(TestCategories.Android), DoNotParallelize, Retry(2)]
public class AndroidOfflineTodoSyncTests : OfflineTodoSyncTestsBase
{
    /// <summary>Android decides when the job runs, usually a minute or two after the network is back.</summary>
    private static readonly TimeSpan backgroundSyncDeadline = TimeSpan.FromMinutes(6);

    protected override IAppOpener AppOpener => new AndroidAppOpener();

    [TestMethod]
    public async Task ATodoItemAndItsPhotoAddedOffline_Should_ReachTheServer_WithoutOpeningTheAppAgain()
    {
        await SkipWithoutGlobalAdminCredentials();

        var globalApiClient = await DeployedApiClientProvider.GetGlobalApiClient(TestContext.CancellationToken);
        await using var dbContext = await globalApiClient.DbContextFactory!.CreateDbContextAsync(TestContext.CancellationToken);

        var applicationId = DeployedApps.AndroidAppIdOf(App.Todo)!;
        var marker = Guid.NewGuid().ToString("N")[..10];
        var email = $"e2e-{marker}@bitfabric.co";
        var offlineTitle = $"added offline {marker}";

        var userId = await CreateTodoUser(dbContext, email);

        var page = await OpenApp(App.Todo);
        await WaitUntilInteractive(page);

        await SignIn(page, email, Password);
        await page.GoToInApp(PageUrls.OfflineTodo);
        await Expect(page.GetByText(AppStrings.OfflineTodoSynced)).ToBeVisibleAsync();

        // ---- Offline: the item and its photo live only on the device, and the user leaves the app ----
        RegisterForCleanup(() => SetAirplaneMode(enabled: false));
        await SetAirplaneMode(enabled: true);

        await AddTodoItem(page, offlineTitle);
        await AddPhoto(page, offlineTitle);

        await Playwright.RunAndroidShell("input keyevent KEYCODE_HOME");
        await WaitForTheScheduledSync(applicationId);
        await EndTheProcess(applicationId);

        Assert.IsNull(await PhotosOnTheServer(dbContext, userId, offlineTitle),
            "The item added while offline is already on the server, so nothing was ever offline.");

        // ---- Back online: the app stays closed, and Android runs the sync ----
        await SetAirplaneMode(enabled: false);

        await WaitForThePhotoOnTheServer(dbContext, userId, offlineTitle, backgroundSyncDeadline);
    }

    /// <summary>The picker is an app of Android's own, which no WebView can answer, so the page is handed the photo instead.</summary>
    protected override async Task PickPhoto(IPage page, ILocator addPhotos)
    {
        await page.EvaluateAsync("""
            photo => {
                const click = HTMLInputElement.prototype.click;
                HTMLInputElement.prototype.click = function () {
                    if (this.type !== 'file') return click.call(this);
                    const files = new DataTransfer();
                    files.items.add(new File([Uint8Array.from(atob(photo), c => c.charCodeAt(0))], 'photo.png', { type: 'image/png' }));
                    this.files = files.files;
                    this.dispatchEvent(new Event('change', { bubbles: true }));
                };
            }
            """, Convert.ToBase64String(TestImages.ProfileImagePng()));

        await addPhotos.ClickAsync();
    }

    private async Task SetAirplaneMode(bool enabled)
    {
        await Playwright.RunAndroidShell($"cmd connectivity airplane-mode {(enabled ? "enable" : "disable")}");
    }

    /// <summary>The app asks for it as it leaves the screen, and has to be done with that before its process ends.</summary>
    private async Task WaitForTheScheduledSync(string applicationId)
    {
        await WaitUntil(async () => (await Playwright.RunAndroidShell($"dumpsys jobscheduler {applicationId}")).Contains($"{applicationId}/androidx.work.impl.background.systemjob.SystemJobService", StringComparison.Ordinal),
            "The app asked Android for no background sync after it left the screen with an item to upload.");
    }

    /// <summary>What Android does itself once it needs the memory. A force-stop would cancel the app's jobs too.</summary>
    private async Task EndTheProcess(string applicationId)
    {
        await WaitUntil(async () =>
        {
            await Playwright.RunAndroidShell($"am kill {applicationId}");

            return string.IsNullOrEmpty(await Playwright.GetAndroidAppProcessId(applicationId));
        }, "Android didn't end the process of the app in the background.");
    }

    private async Task WaitUntil(Func<Task<bool>> condition, string failure)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (await condition() is false)
        {
            if (DateTimeOffset.UtcNow > deadline)
                Assert.Fail(failure);

            await Task.Delay(TimeSpan.FromSeconds(1), TestContext.CancellationToken);
        }
    }
}
