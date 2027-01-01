using Bit.BlazorUI;
using Microsoft.JSInterop;

namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// The native apps start in the theme the user picked, or else in the device's. So only a pick is kept: a kept change of the
/// device's would end following it.
/// <c>DoNotParallelize</c>: the platform is the whole process's.
/// </summary>
[TestClass, DoNotParallelize]
public class TheDevicesThemeIsNotAPickTests
{
    private readonly TestStorageService storage = new();

    [TestInitialize]
    public void RunInANativeApp() => AppPlatform.IsBlazorHybrid = true;

    [TestCleanup]
    public void RunOnTheWeb() => AppPlatform.IsBlazorHybrid = false;

    [TestMethod, TestCategory("FastTest")]
    public async Task TheDeviceTurningDark_Should_KeepNothing()
    {
        await CreateThemeService().ApplyTheme("dark");

        Assert.IsNull(await storage.GetItem(ThemeService.THEME_STORAGE_KEY));
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task ThePickOfTheUser_Should_BeKept()
    {
        await CreateThemeService().ToggleTheme();

        Assert.AreEqual(nameof(AppThemeType.Dark), await storage.GetItem(ThemeService.THEME_STORAGE_KEY));
        Assert.IsTrue(await storage.IsPersistent(ThemeService.THEME_STORAGE_KEY));
    }

    private ThemeService CreateThemeService()
    {
        var page = A.Fake<IJSRuntime>();
        A.CallTo(page).WithReturnType<ValueTask<string>>().Returns("light");

        return new ServiceCollection()
            .AddSingleton(page)
            .AddSingleton<IStorageService>(storage)
            .AddSingleton(A.Fake<IBitDeviceCoordinator>())
            .AddSingleton<PubSubService>()
            .AddSingleton<BitThemeManager>()
            .AddSingleton<ThemeService>()
            .BuildServiceProvider()
            .GetRequiredService<ThemeService>();
    }
}
