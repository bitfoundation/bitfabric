namespace Boilerplate.WorkbenchTests.Features.Scenario;

[TestClass, TestCategory("UnitTest")]
public class DevicePresetsTests
{
    [TestMethod]
    public void EveryPreset_Should_HaveAKeyOfItsOwnThatALinkCanCarry()
    {
        var keys = DevicePresets.All.Select(d => d.Key).ToArray();

        Assert.AreAllDistinct(keys);

        foreach (var key in keys)
        {
            Assert.MatchesRegex(new Regex("^[a-z0-9-]+$"), key);
            Assert.AreEqual(key, WorkbenchScenario.Parse($"?device={key}").Device, $"{key} doesn't survive a link.");
        }

        Assert.DoesNotContain(DevicePresets.CustomKey, keys);
    }

    [TestMethod]
    public void Find_Should_FallBackToTheDefault()
    {
        Assert.AreEqual(DevicePresets.Default, DevicePresets.Find("unknown"));
        Assert.AreEqual(DevicePresets.Default, DevicePresets.Find(null));
    }

    [TestMethod]
    [DataRow("store-apple-iphone-69", 1320, 2868)]
    [DataRow("store-play-phone", 1080, 1920)]
    [DataRow("store-microsoft", 3840, 2160)]
    public void AScreenshot_Should_HaveTheDevicePixelSizeTheStoresAskFor(string key, int pixelWidth, int pixelHeight)
    {
        Assert.AreEqual((pixelWidth, pixelHeight), DevicePresets.Find(key).GetPixels(rotated: false));
    }

    [TestMethod]
    public void TheSafeArea_Should_ShrinkForAPhoneOnItsSideAndVanishOnADesktop()
    {
        var (uprightTop, uprightBottom) = DevicePresets.Find("iphone-18-pro").GetSafeArea(rotated: false);
        var (sidewaysTop, sidewaysBottom) = DevicePresets.Find("iphone-18-pro").GetSafeArea(rotated: true);

        Assert.IsLessThan(uprightTop, sidewaysTop);
        Assert.IsLessThanOrEqualTo(uprightBottom, sidewaysBottom);
        Assert.AreEqual((0, 0), DevicePresets.Find("desktop-1920").GetSafeArea(rotated: false));
    }
}
