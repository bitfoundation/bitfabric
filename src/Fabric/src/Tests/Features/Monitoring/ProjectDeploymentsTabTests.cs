using Bit.Fabric.Client.Core.Components.Pages.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bunit;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// A project's Deployments tab (bitfabric-internal/specs/monitoring.md, A project's Deployments tab), rendered in memory on
/// the deployments its api returns: what each changed in words an owner reads, its settings in their groups, and what it
/// says with none, connected or not.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ProjectDeploymentsTabTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task Deployments_Should_SayWhatEachChanged_AndShowItsSettingsInTheirGroups()
    {
        var now = DateTimeOffset.UtcNow;
        ProjectDeploymentDto newest = new()
        {
            Id = Guid.NewGuid(),
            At = now.AddHours(-3),
            ApplicationVersion = "1.0.1+bbbb222",
            TemplateVersion = "11.0.1",
            PreviousTemplateVersion = "11.0.0",
            HasSettingsBefore = true,
            Settings =
            [
                new() { Path = "template.version", Value = "\"11.0.1\"" },
                new() { Path = "rendering.blazorMode", Value = "\"BlazorServer\"" },
                new() { Path = "caching.outputCachingEnabled", Value = "true" },
                new() { Path = "languages.supported", Value = "[\"en-US\",\"fa-IR\"]" }
            ],
            Changes =
            [
                new() { Path = "template.version", Before = "\"11.0.0\"", After = "\"11.0.1\"" },
                new() { Path = "caching.outputCachingEnabled", Before = "false", After = "true" }
            ]
        };
        ProjectDeploymentDto older = new() { Id = Guid.NewGuid(), At = now.AddDays(-9), ApplicationVersion = "1.0.0+aaaa111", TemplateVersion = "11.0.0" };

        await using var server = await StartWith(new() { Deployments = [newest, older] });
        await using var ctx = server.CreateBunitContext();

        var cut = ctx.Render<ProjectDeployments>(parameters => parameters
            .Add(p => p.Project, Connected())
            .Add(p => p.RunningVersion, "1.0.1+bbbb222"));

        cut.WaitForAssertion(() => Assert.HasCount(2, cut.FindAll("li.deployment")), TimeSpan.FromSeconds(10));

        var first = cut.FindAll("li.deployment")[0];
        Assert.Contains(AppStrings.MonitoringRunningNow, first.TextContent, "The newest is the build the app runs.");
        Assert.Contains(AppStrings.MonitoringTemplateUpgraded, first.QuerySelector(".tags")!.TextContent);
        Assert.Contains(string.Format(AppStrings.MonitoringSettingsChanged, 2), first.TextContent);
        Assert.Contains("bbbb222", first.TextContent, "Its commit, beside its version.");

        // Each change in words, with its values before and after.
        var changes = first.QuerySelectorAll(".change").Select(change => change.TextContent).ToArray();
        Assert.HasCount(2, changes);
        Assert.Contains(string.Format(AppStrings.MonitoringSettingTurnedOn, AppStrings.MonitoringSettingOutputCaching), changes[1]);
        Assert.Contains(AppStrings.MonitoringSettingOff, changes[1]);
        Assert.Contains(AppStrings.MonitoringSettingOn, changes[1]);

        // The older one came before bit Fabric read settings, and says so rather than "nothing changed".
        var second = cut.FindAll("li.deployment")[1];
        Assert.Contains(AppStrings.MonitoringSettingsNotReadHelp, second.TextContent);
        Assert.DoesNotContain(AppStrings.MonitoringRunningNow, second.TextContent);
        Assert.IsEmpty(second.QuerySelectorAll("button"), "It has no settings to show.");

        // Its settings, grouped as the app sends them, the changed ones marked.
        Assert.IsEmpty(cut.FindAll(".group"));
        cut.FindAll("li.deployment")[0].QuerySelectorAll("button").Single(button => button.TextContent.Contains(AppStrings.MonitoringShowItsSettings)).Click();

        var groups = cut.FindAll(".group h4").Select(title => title.TextContent.Trim()).ToArray();
        Assert.AreSequenceEqual(new[] { AppStrings.MonitoringSettingsGroupTemplate, AppStrings.MonitoringSettingsGroupRendering, AppStrings.MonitoringSettingsGroupCaching, AppStrings.MonitoringSettingsGroupLanguages }, groups);
        Assert.HasCount(2, cut.FindAll(".setting.is-changed"));
        Assert.Contains("Blazor Server", cut.Find(".groups").TextContent, "A render mode by Microsoft's name for it.");
        Assert.Contains("fa-IR", cut.Find(".groups").TextContent);
    }

    [TestMethod]
    public async Task NoDeployment_Should_SayWhy_AndLeadToSettingsWhenItNeedsReconnecting()
    {
        await using var server = await StartWith(new());
        await using var ctx = server.CreateBunitContext();

        // Connected: none seen yet.
        var connected = ctx.Render<ProjectDeployments>(parameters => parameters.Add(p => p.Project, Connected()));
        connected.WaitForAssertion(() => Assert.Contains(AppStrings.MonitoringNoDeploymentYet, connected.Markup), TimeSpan.FromSeconds(10));
        Assert.IsEmpty(connected.FindAll("button"));

        // Needing reconnecting: it can't see them, and Settings is where it's reconnected.
        List<string> opened = [];
        var cut = ctx.Render<ProjectDeployments>(parameters => parameters
            .Add(p => p.Project, new MonitoringDto { Id = Guid.NewGuid(), Name = "Customer app", ConnectionStatus = ProjectConnectionStatus.ReconnectNeeded })
            .Add(p => p.OnOpenTab, (string tab) => opened.Add(tab)));

        cut.WaitForAssertion(() => Assert.Contains(AppStrings.MonitoringDeploymentsNeedConnection, cut.Markup), TimeSpan.FromSeconds(10));
        cut.FindAll("button").Single(button => button.TextContent.Contains(AppStrings.MonitoringGoToSettings)).Click();
        Assert.AreSequenceEqual(new[] { "settings" }, opened.ToArray());
    }

    private async Task<AppTestServer> StartWith(ProjectDeploymentsDto deployments)
    {
        var controller = A.Fake<IMonitoringsController>();
        A.CallTo(() => controller.GetDeployments(A<Guid>._, A<int?>._, A<CancellationToken>._)).Returns(deployments);

        var server = new AppTestServer();
        await server.Build(configureTestWebAppServices: services => services.Replace(ServiceDescriptor.Singleton(controller))).Start(TestContext.CancellationToken);
        return server;
    }

    private static MonitoringDto Connected() => new() { Id = Guid.NewGuid(), Name = "Customer app", ConnectionStatus = ProjectConnectionStatus.Connected };
}
