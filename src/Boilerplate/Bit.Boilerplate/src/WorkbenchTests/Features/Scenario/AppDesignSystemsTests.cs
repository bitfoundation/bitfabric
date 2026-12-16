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

    [TestMethod]
    public void AnInstancesOwnClasses_Should_KeepTheDesignSystemsToo()
    {
        var probe = new AppDesignSystem("probe", "Probe")
        {
            CreateParameters = () => [new BitPanelParams { Classes = new() { Container = "probe-container", Header = "probe-header" } }]
        };

        var classes = probe.WithClasses(new BitPanelClassStyles { Container = "own-container", Body = "own-body" });

        Assert.AreEqual("probe-container own-container", classes.Container);
        Assert.AreEqual("probe-header", classes.Header);
        Assert.AreEqual("own-body", classes.Body);

        var own = new BitDialogClassStyles { Message = "own-message" };
        Assert.AreSame(own, probe.WithClasses(own), "A component the design system gives no classes keeps the instance's as they are.");
    }

    /// <summary>
    /// An instance's Classes replaces its BitParams' as a whole, so one that a design system gives classes to and that passes
    /// classes of its own passes them through DesignSystemClasses, or it is drawn without the design system: a Glass panel with
    /// no glass at all. Markup that names a design system's own classes, or classes the design systems' styles name, is
    /// styled by them there, and is left as it is.
    /// </summary>
    [TestMethod]
    public void AnInstanceWithClassesOfItsOwn_Should_KeepTheDesignSystemsClasses()
    {
        var styled = AppDesignSystems.All
            .SelectMany(designSystem => designSystem.CreateParameters())
            .Where(parameters => parameters.GetType().GetProperty("Classes")?.GetValue(parameters) is not null)
            .Select(parameters => parameters.Name.Split('.')[^1])
            .ToHashSet();

        Assert.Contains("BitPanel", styled, "No design system gives BitPanel classes, so this test can't tell its reading of them works.");

        var src = ProjectSource();
        var instance = new Regex(@"<(?<component>Bit\w+)\b[^<]*?\bClasses=""@\(new\(\)(?<classes>.*?\})\)""", RegexOptions.Singleline);
        var designSystemStyles = string.Concat(Directory.EnumerateFiles(Path.Combine(src, "Client", "Boilerplate.Client.Core", "DesignSystems"), "*.scss", SearchOption.AllDirectories)
            .Select(File.ReadAllText));

        bool StyledByTheDesignSystems(string classes) =>
            Regex.IsMatch(classes, @"""(glass|m3|fluent2)-")
            || Regex.Matches(classes, @"""(?<names>[^""]+)""")
                .SelectMany(literal => literal.Groups["names"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Any(name => Regex.IsMatch(designSystemStyles, $@"\.{Regex.Escape(name)}(?![\w-])"));

        var failures = (from file in Directory.EnumerateFiles(Path.Combine(src, "Client"), "*.razor", SearchOption.AllDirectories)
                            .Concat(Directory.EnumerateFiles(Path.Combine(src, "Workbench", "Components"), "*.razor", SearchOption.AllDirectories))
                        where file.Contains($"{Path.DirectorySeparatorChar}DesignSystems{Path.DirectorySeparatorChar}") is false
                        from Match match in instance.Matches(File.ReadAllText(file))
                        let component = match.Groups["component"].Value
                        where styled.Contains(component) && StyledByTheDesignSystems(match.Groups["classes"].Value) is false
                        select $"{Path.GetRelativePath(src, file)}: {component}").ToArray();

        Assert.IsEmpty(failures, string.Join(Environment.NewLine, failures));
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
