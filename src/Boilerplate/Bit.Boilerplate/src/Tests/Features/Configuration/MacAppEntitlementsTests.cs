namespace Boilerplate.Tests.Features.Configuration;

[TestClass]
public class MacAppEntitlementsTests
{
    /// <summary>
    /// The published macOS app is signed with the App Sandbox and the hardened runtime on, and records nothing without the
    /// microphone's entitlement, even once Info.plist describes its use. The Development entitlements turn on neither, so a
    /// missing one shows only in the published app.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void MicrophoneInInfoPlist_Should_HaveItsEntitlement()
    {
        var infoPlist = ReadMacFile("Info.plist");
        var entitlements = ReadMacFile("Entitlements.Production.plist");

        Assert.Contains("<key>com.apple.security.app-sandbox</key>", entitlements, "The published macOS app has no App Sandbox any more, so this test is checking nothing.");

        Assert.AreEqual(infoPlist.Contains("<key>NSMicrophoneUsageDescription</key>", StringComparison.Ordinal),
            Regex.IsMatch(entitlements, @"<key>com\.apple\.security\.device\.audio-input</key>\s*<true\s*/>"),
            "Info.plist's NSMicrophoneUsageDescription and Entitlements.Production.plist's com.apple.security.device.audio-input go together: " +
            "without the entitlement, the AI chat gets no microphone in the published macOS app.");
    }

    /// <summary>With the App Sandbox on, a page's "choose a file" opens no window without this entitlement, and nothing says why.</summary>
    [TestMethod, TestCategory("FastTest")]
    public void ChoosingAFile_Should_HaveItsEntitlement()
    {
        Assert.MatchesRegex(new Regex(@"<key>com\.apple\.security\.files\.user-selected\.read-write</key>\s*<true\s*/>"), ReadMacFile("Entitlements.Production.plist"));
    }

    /// <summary>A build checks the names too, and the Production one needs a provisioning profile, which no automated build has.</summary>
    [TestMethod, TestCategory("FastTest")]
    [DataRow("Entitlements.Development.plist")]
    [DataRow("Entitlements.Production.plist")]
    public void PushNotifications_Should_NotUseTheNameTheyHaveOnIOS(string name)
    {
        Assert.DoesNotContain("<key>aps-environment</key>", ReadMacFile(name), "On a Mac the entitlement is com.apple.developer.aps-environment, and a build with iOS's name stops.");
    }

    private static string ReadMacFile(string name)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var file = Path.Combine(directory.FullName, "Client", "Boilerplate.Client.Maui", "Platforms", "MacCatalyst", name);

            if (File.Exists(file))
                return File.ReadAllText(file);
        }

        throw new FileNotFoundException($"No Platforms/MacCatalyst/{name} was found above {AppContext.BaseDirectory}.");
    }
}
