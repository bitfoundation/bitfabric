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
}
