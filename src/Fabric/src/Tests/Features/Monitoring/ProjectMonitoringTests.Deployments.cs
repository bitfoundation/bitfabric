using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// A project's Deployments tab (bitfabric-internal/specs/monitoring.md, A project's Deployments tab): each deployment bit
/// Fabric sees while connected keeps the app's settings read right after it, and what it changed in them.
/// </summary>
public partial class ProjectMonitoringTests
{
    [TestMethod]
    public async Task ADeploymentSeenWhileConnected_Should_KeepItsSettings_AndSayWhatItChanged()
    {
        var customerApp = new FakeCustomerApp();
        customerApp.Settings.Deployment.ApplicationVersion = "1.0.0";
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");

        var connected = await projects.GetDeployments(project.Id, null, TestContext.CancellationToken);
        Assert.IsEmpty(connected.Deployments, "Connecting is no deployment: the build that runs was there before.");

        // A deployment that upgrades the template, turns output caching on and moves the app to Blazor Server.
        var deployedAt = DateTimeOffset.UtcNow.AddMinutes(-2);
        customerApp.Report.ApplicationVersion = "1.0.1+bbbb222";
        customerApp.Report.StartedAt = deployedAt;
        customerApp.TemplateVersion = "11.0.1";
        customerApp.Settings.Template.Version = "11.0.1";
        customerApp.Settings.Deployment.ApplicationVersion = "1.0.1";
        customerApp.Settings.Caching.OutputCachingEnabled = true;
        customerApp.Settings.Rendering.BlazorMode = "BlazorServer";
        await Probe(server, project.Id);

        // The project's page names the build that runs and when it went out, and its card the template it upgraded to,
        // which is read again on each deployment (Sales read "made with —" after its upgrade, 2026-11-13).
        var details = await projects.GetMonitoring(project.Id, TestContext.CancellationToken);
        Assert.AreEqual("1.0.1+bbbb222", details.ApplicationVersion);
        Assert.IsNotNull(details.LastDeployedAt);
        Assert.IsLessThan(1, Math.Abs((details.LastDeployedAt.Value - deployedAt).TotalSeconds));
        Assert.AreEqual("11.0.1", (await projects.GetMonitorings(null, TestContext.CancellationToken)).Single().TemplateVersion);

        // A restart of the same build is no deployment.
        customerApp.Report.StartedAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        await Probe(server, project.Id);

        var deployment = (await projects.GetDeployments(project.Id, null, TestContext.CancellationToken)).Deployments.Single();

        Assert.AreEqual("1.0.1+bbbb222", deployment.ApplicationVersion);
        Assert.IsLessThan(1, Math.Abs((deployment.At - deployedAt).TotalSeconds));
        Assert.AreEqual("11.0.1", deployment.TemplateVersion);
        Assert.IsTrue(deployment.HasSettingsBefore, "The settings read when it was connected are what it changed.");
        Assert.AreEqual("true", deployment.Settings.Single(value => value.Path == "caching.outputCachingEnabled").Value);
        Assert.AreEqual("\"PostgreSQL\"", deployment.Settings.Single(value => value.Path == "template.options.database").Value, "Every value, each with a path of its own.");

        // In the order the settings declare them; the app's own version is the deployment itself, not a change.
        Assert.AreSequenceEqual(new[] { "template.version", "rendering.blazorMode", "caching.outputCachingEnabled" }, deployment.Changes.Select(change => change.Path).ToArray());
        var template = deployment.Changes[0];
        Assert.AreEqual("\"11.0.0\"", template.Before);
        Assert.AreEqual("\"11.0.1\"", template.After);
        var caching = deployment.Changes.Single(change => change.Path == "caching.outputCachingEnabled");
        Assert.AreEqual("false", caching.Before);
        Assert.AreEqual("true", caching.After);

        // The next deployment changes nothing in the settings, and comes first.
        customerApp.Report.ApplicationVersion = "1.0.2+cccc333";
        customerApp.Report.StartedAt = DateTimeOffset.UtcNow.AddSeconds(-30);
        customerApp.Settings.Deployment.ApplicationVersion = "1.0.2";
        await Probe(server, project.Id);

        var page = await projects.GetDeployments(project.Id, null, TestContext.CancellationToken);
        Assert.AreSequenceEqual(new[] { "1.0.2+cccc333", "1.0.1+bbbb222" }, page.Deployments.Select(each => each.ApplicationVersion).ToArray());
        Assert.IsEmpty(page.Deployments[0].Changes);
        Assert.IsTrue(page.Deployments[0].HasSettingsBefore);
        Assert.AreEqual("11.0.1", page.Deployments[0].PreviousTemplateVersion, "The template of the deployment before it, which tells an upgrade.");
        Assert.IsFalse(page.HasOlder);

        var older = await projects.GetDeployments(project.Id, 1, TestContext.CancellationToken);
        Assert.AreEqual("1.0.1+bbbb222", older.Deployments.Single().ApplicationVersion);

        // The latest settings stay on the environment, as before.
        Assert.AreEqual("11.0.1", (await StoredSettings(server, project.Id)).Settings!.Template.Version);

        // Another team's project isn't there for them.
        await using var stranger = await SignInWithATeamOfTheirOwn(server);
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => stranger.GetController<IMonitoringsController>().GetDeployments(project.Id, null, TestContext.CancellationToken));
    }

    /// <summary>What an app says is kept only so far, and one that says more is still checked: a round that can't be saved would stop its checks and alerts.</summary>
    [TestMethod]
    [DataRow("template version")]
    [DataRow("scope")]
    [DataRow("error")]
    public async Task AnAppThatSaysMoreThanIsKept_Should_StillBeChecked(string what)
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var before = await RoundsOf(server, project.Id);

        switch (what)
        {
            case "template version":
                customerApp.TemplateVersion = $"11.0.1-{new string('a', 40)}";
                customerApp.Report.ApplicationVersion = "1.0.1+bbbb222";
                customerApp.Report.StartedAt = DateTimeOffset.UtcNow;
                break;
            case "scope":
                customerApp.Scope = $"bitfabric {new string('a', 300)}";
                customerApp.ExpireAccessToken();
                break;
            case "error":
                customerApp.RefreshError = new string('a', 600);
                customerApp.Revoke();
                break;
        }

        await Probe(server, project.Id);

        Assert.AreEqual(before + 1, await RoundsOf(server, project.Id));
        var card = await CardOf(projects);
        Assert.AreEqual(what is "error" ? ProjectConnectionStatus.ReconnectNeeded : ProjectConnectionStatus.Connected, card.ConnectionStatus);
        Assert.AreEqual(what is "template version" ? customerApp.TemplateVersion![..32] : "11.0.0", card.TemplateVersion);
    }

    [TestMethod]
    public async Task GetDeployments_Should_TellAnAIApp_WhatEachDeploymentChanged()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var project = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");

        customerApp.Report.ApplicationVersion = "1.0.1+bbbb222";
        customerApp.Report.StartedAt = DateTimeOffset.UtcNow.AddMinutes(-2);
        customerApp.TemplateVersion = "11.0.1";
        customerApp.Settings.Template.Version = "11.0.1";
        customerApp.Settings.Security.SignUpOpen = false;
        await Probe(server, project.Id);

        await using var mcp = await ConnectToMcp(server, await AccessTokenOf(client));

        var result = await Call(mcp, "GetDeployments", new() { ["project"] = "Customer app" });

        Assert.AreEqual(project.Id, result.GetProperty("project").GetProperty("id").GetGuid());
        Assert.IsFalse(result.TryGetProperty("note", out _), "A connected app's deployments show as they come.");
        Assert.IsFalse(result.GetProperty("settingsNow").GetProperty("security").GetProperty("signUpOpen").GetBoolean(), "The settings as the app reported them last.");

        var deployment = result.GetProperty("deployments").EnumerateArray().Single();
        Assert.AreEqual("1.0.1+bbbb222", deployment.GetProperty("version").GetString());
        Assert.AreEqual("11.0.1", deployment.GetProperty("templateVersion").GetString());
        Assert.IsTrue(deployment.GetProperty("settingsRead").GetBoolean());

        var changes = deployment.GetProperty("changes").EnumerateArray().ToArray();
        Assert.AreSequenceEqual(new[] { "template.version", "security.signUpOpen" }, changes.Select(change => change.GetProperty("setting").GetString()).ToArray());
        Assert.IsTrue(changes[1].GetProperty("before").GetBoolean(), "A value as the app sent it, not as text.");
        Assert.IsFalse(changes[1].GetProperty("after").GetBoolean());
    }
}
