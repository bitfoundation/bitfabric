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
    /// (<c>1.0.0</c> gives <c>1.0.0.1000000</c>), and the Microsoft Store wants it to be 0. The versions here are the
    /// edges of what the build accepts. A new project starts with the template's files; in a customer's project they are theirs.
    /// </summary>
    [TestMethod]
    [DataRow("0.0.1")]
    [DataRow("1.0")]
    [DataRow("999.999.999")]
    [DataRow("2100.0.0")]
    public void MauiWindowsPackageVersion_Should_BeVersionWithAFourthPartOfZero(string version)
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

        var parts = version.Split('.').Select(int.Parse).Concat([0, 0]).Take(3)
            .Append(int.Parse(windowsApplicationVersion.Groups["value"].Value.Trim()))
            .ToArray();
        var packageVersion = string.Join('.', parts);

        Assert.IsTrue(parts.All(part => part is >= 0 and <= 65535),
            $"Version '{version}' is packaged on windows as {packageVersion}, which Windows refuses: each part may hold 0 to 65535.");
        Assert.AreEqual(0, parts[3],
            $"Version '{version}' is packaged on windows as {packageVersion}; the Microsoft Store wants the fourth part to be 0.");
    }
}
