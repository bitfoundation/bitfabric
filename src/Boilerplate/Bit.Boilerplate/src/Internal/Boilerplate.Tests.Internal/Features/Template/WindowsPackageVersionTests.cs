using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Boilerplate.Tests.Internal.Features.Template;

[TestClass, TestCategory(TestCategories.Template)]
public class WindowsPackageVersionTests
{
    /// <summary>
    /// MAUI packages the windows head with <c>ApplicationDisplayVersion.ApplicationVersion</c> as its MSIX
    /// <c>&lt;Identity Version&gt;</c>, but only where <c>Package.appxmanifest</c> still holds MAUI's <c>0.0.0.0</c>
    /// placeholder. Any other value there is packaged as it is, so every build ships the same version: Windows won't
    /// install it over an older build, and <c>VersionTracking</c>, which reads it, reports it as the app's version.
    /// Left with the versionCode as <c>ApplicationVersion</c>, the fourth part passes the 65535 each part may hold
    /// (<c>1.0.0</c> gives <c>1.0.0.1000000</c>), and the Microsoft Store wants it to be 0. A new project starts with the
    /// template's files; in a customer's project they are theirs.
    /// </summary>
    [TestMethod]
    public void MauiWindowsPackageVersion_Should_BeVersionWithAFourthPartOfZero()
    {
        var manifest = XDocument.Parse(File.ReadAllText(Path.Combine(TemplateTree.Root, "src", "Client", "Boilerplate.Client.Maui", "Platforms", "Windows", "Package.appxmanifest")));
        var identityVersion = manifest.Root!.Element(manifest.Root.GetDefaultNamespace() + "Identity")?.Attribute("Version")?.Value;

        Assert.AreEqual("0.0.0.0", identityVersion,
            $"Package.appxmanifest's Identity Version is '{identityVersion}'. MAUI only replaces its 0.0.0.0 placeholder, " +
            "so every build of the windows head is packaged with this one version, whatever Version says.");

        var csproj = File.ReadAllText(Path.Combine(TemplateTree.Root, "src", "Client", "Boilerplate.Client.Maui", "Boilerplate.Client.Maui.csproj"));
        var windowsApplicationVersion = Regex.Match(csproj,
            @"<ApplicationVersion Condition=""\$\(TargetFramework\.Contains\('-windows'\)\)"">(?<value>[^<]*)</ApplicationVersion>");

        Assert.IsTrue(windowsApplicationVersion.Success,
            "Boilerplate.Client.Maui.csproj sets no ApplicationVersion for windows, so the windows head is packaged with " +
            "the android versionCode as its fourth part, past the 65535 each part may hold from Version 0.65.536 on.");

        Assert.AreEqual("0", windowsApplicationVersion.Groups["value"].Value.Trim(),
            "The windows head's ApplicationVersion is the fourth part of its package version, which the Microsoft Store wants to be 0.");
    }
}
