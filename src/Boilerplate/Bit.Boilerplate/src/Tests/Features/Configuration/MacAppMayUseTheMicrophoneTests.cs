namespace Boilerplate.Tests.Features.Configuration;

/// <summary>
/// The published macOS app is signed with the App Sandbox and the hardened runtime on, and records nothing without the
/// microphone's entitlement, even once Info.plist describes its use. The Development entitlements turn on neither, so a
/// missing one shows only in the published app.
/// </summary>
[TestClass]
public class MacAppMayUseTheMicrophoneTests
{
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
