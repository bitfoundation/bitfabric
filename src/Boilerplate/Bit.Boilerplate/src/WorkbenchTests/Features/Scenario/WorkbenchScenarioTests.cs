namespace Boilerplate.WorkbenchTests.Features.Scenario;

/// <summary>
/// The scenario is what links, previews, screenshots and comments carry in their query strings, so it has to survive the
/// trip unchanged and turn whatever a hand-edited link holds into a valid view.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class WorkbenchScenarioTests
{
    [TestMethod]
    [TestCategory("Localization")]
    public void EverySetting_Should_RoundTripThroughTheQueryString()
    {
        var scenario = new WorkbenchScenario
        {
            Data = WorkbenchDataState.Mixed,
            Theme = WorkbenchThemeMode.Dark,
            Design = AppDesignSystems.Current.Key,
            Culture = "fa-IR",
            Chrome = false,
            Consent = true,
            Auth = WorkbenchAuthState.SignedIn,
            User = 2,
            Device = "galaxy-s26",
            Rotated = true,
            Frame = false,
            Backdrop = WorkbenchBackdrop.Ocean,
            Caption = "Every sale, live",
            Variant = "cards",
            Switches = "amount=few;names=long",
            Accent = "#12ab9f",
            TextScale = 130,
            ReducedMotion = true,
            MoreContrast = true,
            ReducedTransparency = true,
            Vision = WorkbenchVision.Deuteranopia
        };

        var query = scenario.ToQueryString();

        Assert.AreEqual(scenario, WorkbenchScenario.Parse(query));
        Assert.AreEqual(query, WorkbenchScenario.Parse(query).ToQueryString());
    }

    [TestMethod]
    [TestCategory("Localization")]
    public void TheQueryString_Should_UseTheKeysTheSkillDocuments()
    {
        var expected = new WorkbenchScenario { Data = WorkbenchDataState.Error, Theme = WorkbenchThemeMode.Dark, Culture = "nl-NL", Auth = WorkbenchAuthState.SignedOut, Device = "ipad-mini" };

        Assert.AreEqual(expected, WorkbenchScenario.Parse("?data=error&theme=dark&culture=nl-NL&auth=signedout&device=ipad-mini"));
    }

    [TestMethod]
    [DataRow("?data=nonsense&theme=purple&auth=maybe&backdrop=space&vision=x-ray")]
    [DataRow("?chrome=perhaps&rotated=1&frame=yes")]
    [DataRow("?user=99&text=150&culture=xx-XX&device=nokia-3310")]
    [DataRow("?user=-1&text=-100&accent=red&variant=Not%20A%20Token")]
    [DataRow("?data=42&theme=7&auth=1&backdrop=3&vision=2")]
    [DataRow("?data=live,error&theme=-1")]
    [DataRow("?design=no-such-design")]
    public void AnInvalidValue_Should_KeepItsDefault(string query)
    {
        var scenario = WorkbenchScenario.Parse(query);

        Assert.AreEqual(new WorkbenchScenario(), scenario);
    }

    [TestMethod]
    [TestCategory("Localization")]
    public void TheEnumValues_Should_BeReadIgnoringCase()
    {
        var scenario = WorkbenchScenario.Parse($"?data=EMPTY&theme=Dark&auth=SignedOut&device=IPAD-MINI&culture=FA-ir&design={AppDesignSystems.Current.Key.ToUpperInvariant()}");

        Assert.AreEqual(WorkbenchDataState.Empty, scenario.Data);
        Assert.AreEqual(WorkbenchThemeMode.Dark, scenario.Theme);
        Assert.AreEqual(WorkbenchAuthState.SignedOut, scenario.Auth);
        Assert.AreEqual("ipad-mini", scenario.Device);
        Assert.AreEqual("fa-IR", scenario.Culture);
        Assert.AreEqual(AppDesignSystems.Current.Key, scenario.Design);
    }

    [TestMethod]
    public void AViewWithoutADesignSystem_Should_BeDrawnInTheAppsOwn()
    {
        Assert.IsNull(new WorkbenchScenario().Design);
        Assert.AreSame(AppDesignSystems.Current, new WorkbenchScenario().DesignSystem);
        Assert.AreSame(AppDesignSystems.Current, WorkbenchScenario.Parse("?design=no-such-design").DesignSystem);
    }

    /// <summary>Glass grows its letters alone (See GlassUITests).</summary>
    [TestMethod]
    public void AnIPhonesView_Should_GrowNoLargerThanAnIPhonesText()
    {
        if (AppDesignSystems.Current.Key is "glass") return;

        Assert.AreEqual("font-size:130%;", RootStyle("iphone-18-pro", 130));
        Assert.AreEqual("font-size:135.29%;", RootStyle("iphone-18-pro", 200));
        Assert.AreEqual("font-size:135.29%;", RootStyle("ipad-mini", 200));
        Assert.AreEqual("font-size:200%;", RootStyle("pixel-10", 200));

        static string RootStyle(string device, int textScale) => WorkbenchPreviewLook.GetRootStyle(new() { Device = device, TextScale = textScale });
    }

    [TestMethod]
    public void ACaption_Should_BeTrimmedCutAndOnlyWrittenWithABackdrop()
    {
        var longCaption = new string('x', WorkbenchScenario.MaxCaptionLength + 50);

        Assert.AreEqual(WorkbenchScenario.MaxCaptionLength, WorkbenchScenario.Parse($"?caption={longCaption}").Caption!.Length);
        Assert.AreEqual("Hello", WorkbenchScenario.Parse("?caption=%20%20Hello%20%20").Caption);

        Assert.IsNull(WorkbenchScenario.Parse(new WorkbenchScenario { Caption = "Hello" }.ToQueryString()).Caption);
        Assert.AreEqual("Hello", WorkbenchScenario.Parse(new WorkbenchScenario { Backdrop = WorkbenchBackdrop.Brand, Caption = "Hello" }.ToQueryString()).Caption);
    }

    [TestMethod]
    [DataRow("12AB9F", "#12ab9f")]
    [DataRow("#12ab9f", "#12ab9f")]
    [DataRow("  #ABCDEF ", "#abcdef")]
    [DataRow("#12ab9", null)]
    [DataRow("red", null)]
    [DataRow("#12ab9fff", null)]
    [DataRow(null, null)]
    public void AnAccent_Should_BeReadAsALowercaseHexColorOrNotAtAll(string? value, string? expected)
    {
        Assert.AreEqual(expected, WorkbenchScenario.ReadAccent(value));
    }

    [TestMethod]
    public void Switches_Should_BeSortedSoEqualSwitchesGiveEqualLinks()
    {
        var first = WorkbenchScenario.Parse("?sw-names=long&sw-amount=few");
        var second = WorkbenchScenario.Parse("?sw-amount=few&sw-names=long");

        Assert.AreEqual(first, second);
        Assert.AreEqual(first.ToQueryString(), second.ToQueryString());
    }

    [TestMethod]
    public void ASwitch_Should_KeepOnlyShortLowercaseTokens()
    {
        var scenario = WorkbenchScenario.Parse($"?sw-amount=FEW&sw-Names=long&sw-ok=yes&sw-x={new string('a', 33)}");

        Assert.AreEqual("yes", scenario.GetSwitch("ok"));
        Assert.IsNull(scenario.GetSwitch("amount"));
        Assert.IsNull(scenario.GetSwitch("names"));
        Assert.IsNull(scenario.GetSwitch("x"));
    }

    [TestMethod]
    public void ACustomSize_Should_BeClampedToTheCustomLimits()
    {
        var tooSmall = new WorkbenchScenario().WithSize(10, 10);
        var tooLarge = new WorkbenchScenario().WithSize(100_000, 100_000);

        Assert.AreEqual(DevicePresets.CustomKey, tooSmall.Device);
        Assert.AreEqual((DevicePresets.MinCustomSize, DevicePresets.MinCustomSize), (tooSmall.Width, tooSmall.Height));
        Assert.AreEqual((DevicePresets.MaxCustomWidth, DevicePresets.MaxCustomHeight), (tooLarge.Width, tooLarge.Height));
    }

    [TestMethod]
    public void ACustomSize_Should_RoundTripThroughItsSizeKey()
    {
        var scenario = new WorkbenchScenario { Rotated = true }.WithSize(1100, 700);

        Assert.IsFalse(scenario.Rotated, "Resizing a view puts it upright.");

        var query = (scenario with { Rotated = true }).ToQueryString();
        var parsed = WorkbenchScenario.Parse(query);

        Assert.AreEqual((1100, 700), (parsed.Width, parsed.Height));
        Assert.IsTrue(parsed.Rotated, "A custom device keeps its rotation from the link.");
        Assert.AreEqual(1100, parsed.DevicePreset.Width);
    }

    [TestMethod]
    [DataRow("?device=custom")]
    [DataRow("?device=custom&size=garbage")]
    [DataRow("?device=custom&size=800x")]
    public void ACustomDeviceWithoutAValidSize_Should_StillGetAUsableSize(string query)
    {
        var preset = WorkbenchScenario.Parse(query).DevicePreset;

        Assert.IsGreaterThan(0, preset.Width);
        Assert.IsGreaterThan(0, preset.Height);
    }
}
