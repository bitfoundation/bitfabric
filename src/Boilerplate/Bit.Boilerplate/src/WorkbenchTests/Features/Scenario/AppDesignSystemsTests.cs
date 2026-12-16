using System.Text.RegularExpressions;
using Bunit;
using Boilerplate.Client.Core.Components;

namespace Boilerplate.WorkbenchTests.Features.Scenario;

/// <summary>
/// The design systems a project has: their keys travel in links and in the root's attribute its styles hang on, and each
/// one's component defaults reach every component under the app's own.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class AppDesignSystemsTests
{
    [TestMethod]
    public void TheAppsDesignSystem_Should_BeOneOfTheProjects()
    {
        Assert.Contains(AppDesignSystems.Current, AppDesignSystems.All);
    }

    [TestMethod]
    public void EveryKey_Should_BeAUniqueLowercaseToken()
    {
        Assert.AreAllDistinct(AppDesignSystems.All.Select(designSystem => designSystem.Key).ToArray());

        foreach (var designSystem in AppDesignSystems.All)
        {
            Assert.MatchesRegex("^[a-z0-9-]{1,32}$", designSystem.Key);
            Assert.IsFalse(string.IsNullOrWhiteSpace(designSystem.Name));
        }
    }

    [TestMethod]
    public void Find_Should_IgnoreCaseAndFindNothingForAnUnknownKey()
    {
        Assert.AreSame(AppDesignSystems.Current, AppDesignSystems.Find(AppDesignSystems.Current.Key.ToUpperInvariant()));
        Assert.IsNull(AppDesignSystems.Find("no-such-design"));
        Assert.IsNull(AppDesignSystems.Find(null));
    }

    [TestMethod]
    public async Task ADesignSystemsDefaults_Should_ReachTheComponentsUnderTheAppsOwn()
    {
        await using var ctx = WorkbenchBunit.Create();

        var probe = new AppDesignSystem("probe", "Probe")
        {
            CreateParameters = () => [new BitButtonParams { Class = "probe-button" }, new BitOtpInputParams { Length = 4 }]
        };

        var cut = ctx.Render<AppBitParams>(p => p
            .Add(x => x.DesignSystem, probe)
            .Add(x => x.ChildContent, builder =>
            {
                builder.OpenComponent<BitButton>(0);
                builder.AddAttribute(1, nameof(BitButton.ChildContent), (RenderFragment)(b => b.AddContent(0, "Save")));
                builder.CloseComponent();
                builder.OpenComponent<BitOtpInput>(2);
                builder.CloseComponent();
            }));

        Assert.HasCount(1, cut.FindAll("button.probe-button"), "A default the app doesn't set comes from the design system.");
        Assert.HasCount(6, cut.FindAll("input"), "The app's own OTP length wins over the design system's.");
    }

    /// <summary>
    /// Each design system sets the monospace font of keys, addresses and reports (--bit-tpg-font-family-mono), so the app's
    /// own styles take it from there rather than naming one.
    /// </summary>
    [TestMethod]
    public void TheAppsStyles_Should_TakeTheDesignSystemsMonospaceFont()
    {
        var src = ProjectSource();
        var ownFont = new Regex(@"font-family:[^;]*\bmonospace\b");

        var failures = (from file in Directory.EnumerateFiles(Path.Combine(src, "Client"), "*.scss", SearchOption.AllDirectories)
                        where file.Contains($"{Path.DirectorySeparatorChar}DesignSystems{Path.DirectorySeparatorChar}") is false
                        from Match match in ownFont.Matches(File.ReadAllText(file))
                        select $"{Path.GetRelativePath(src, file)}: {match.Value}").ToArray();

        Assert.IsEmpty(failures, string.Join(Environment.NewLine, failures));
    }

    /// <summary>
    /// A design system sets a Fill button's own colors (--bit-Button-fill-*), which BitButton reads ahead of the ones every
    /// variant shares, so the app's own styles recolor a button through its variant's, as Google's and Apple's buttons do.
    /// </summary>
    [TestMethod]
    public void TheAppsStyles_Should_RecolorAButtonThroughItsVariantsOwnVariables()
    {
        var src = ProjectSource();
        var sharedColor = new Regex(@"--bit-Button-(?:(?:hover|active|disabled)-)?(?:color|background|border-color)\s*:");

        var failures = (from file in Directory.EnumerateFiles(Path.Combine(src, "Client"), "*.scss", SearchOption.AllDirectories)
                        where file.Contains($"{Path.DirectorySeparatorChar}DesignSystems{Path.DirectorySeparatorChar}") is false
                        from Match match in sharedColor.Matches(File.ReadAllText(file))
                        select $"{Path.GetRelativePath(src, file)}: {match.Value}").ToArray();

        Assert.IsEmpty(failures, string.Join(Environment.NewLine, failures));
    }

    private static string ProjectSource()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Workbench", "Boilerplate.Workbench.csproj")))
                return folder.FullName;
        }

        throw new DirectoryNotFoundException("The src folder holding Workbench/Boilerplate.Workbench.csproj wasn't found above the test binaries.");
    }
}
