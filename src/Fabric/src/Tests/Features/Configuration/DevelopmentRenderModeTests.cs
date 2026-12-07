using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Aspire.Hosting.ApplicationModel;

namespace Bit.Fabric.Tests.Features.Configuration;

/// <summary>
/// <c>aspire start</c> runs the web app on Blazor Server, so an edit shows without a WebAssembly build; Blazor Auto,
/// with its WebAssembly part compiled ahead of time, is for Test and Production. Two layers decide it: Server.Web's
/// appsettings.Development.json, and above it the launch profile Aspire picks and the app host's own
/// <c>WithEnvironment</c> calls, either of which could put it on another mode without that file changing.
/// </summary>
[TestClass]
public class DevelopmentRenderModeTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public async Task UnderTheAppHost_TheWebApp_Should_RunInDevelopmentOnItsOwnRenderMode()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(TestContext.CancellationToken);

        Assert.IsTrue(builder.ExecutionContext.IsRunMode, "The app host did not start in run mode, which is what `aspire start` runs.");

        var project = builder.Resources.OfType<ProjectResource>().Single(resource => resource.Name is "serverweb");

        // Only the model is built, nothing starts. Some project defaults read the app's services, so it is built first.
        await using var app = await builder.BuildAsync(TestContext.CancellationToken);

        Dictionary<string, object> environment = [];
        var context = new EnvironmentCallbackContext(app.Services.GetRequiredService<DistributedApplicationExecutionContext>(), project, environment, TestContext.CancellationToken);

        // The launch profile's variables arrive the same way as the app host's own (See ProjectResourceBuilderExtensions).
        foreach (var callback in project.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await callback.Callback(context);
        }

        Assert.AreEqual("Development", environment.GetValueOrDefault("ASPNETCORE_ENVIRONMENT") as string,
            "Aspire starts serverweb outside Development, where its appsettings.json puts it on Blazor Auto.");

        var renderSettings = environment.Keys.Where(key => key.Replace("__", ":").StartsWith("WebAppRender:", StringComparison.OrdinalIgnoreCase)).ToArray();

        Assert.IsEmpty(renderSettings, $"Aspire starts serverweb with {string.Join(", ", renderSettings)}, over what its appsettings.Development.json says.");
    }

    [TestMethod]
    public async Task InDevelopment_TheApp_Should_RunOnBlazorServer()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        Assert.AreEqual(BlazorWebAppMode.BlazorServer, server.WebApp.Services.GetRequiredService<ServerWebSettings>().WebAppRender.BlazorMode);

        using var visitor = new HttpClient { BaseAddress = server.WebAppAddress };

        var html = await visitor.GetStringAsync("/", TestContext.CancellationToken);

        // Blazor writes its render mode into the <!--Blazor:{"type":"server"|"webassembly",...}--> boot markers.
        Assert.Contains("<!--Blazor:{\"type\":\"server\"", html, "Development runs the app on WebAssembly.");
        Assert.DoesNotContain("\"type\":\"webassembly\"", html);
    }
}
