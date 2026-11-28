using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Aspire.Hosting.ApplicationModel;

namespace Boilerplate.Tests.Features.AppHost;

/// <summary>
/// <c>aspire start</c> runs the web app and the landing page on Blazor Server, so an edit shows without a WebAssembly
/// build; WebAssembly is for the deployed environments. Each project's appsettings.Development.json says so (See
/// <c>HostPageRenderTests.InDevelopment_TheApp_Should_RunOnBlazorServer</c> and the landing page's
/// <c>RenderModeTests</c>). This is the layer above those files: the launch profile Aspire picks for each project, and
/// the app host's own <c>WithEnvironment</c> calls. Either one setting <c>WebAppRender:BlazorMode</c>, or running the
/// project outside Development, puts it back on WebAssembly without a file changing.
/// </summary>
[TestClass, TestCategory("UnitTest")]
public class DevelopmentRenderModeTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("serverweb")]
    [DataRow("landingpage")]
    public async Task UnderTheAppHost_TheProject_Should_RunInDevelopmentOnItsOwnRenderMode(string resourceName)
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(TestContext.CancellationToken);

        Assert.IsTrue(builder.ExecutionContext.IsRunMode, "The app host did not start in run mode, which is what `aspire start` runs.");

        var project = builder.Resources.OfType<ProjectResource>().Single(resource => resource.Name == resourceName);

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
            $"Aspire starts {resourceName} outside Development, where its appsettings.json puts it on WebAssembly.");

        var renderSettings = environment.Keys.Where(key => key.Replace("__", ":").StartsWith("WebAppRender:", StringComparison.OrdinalIgnoreCase)).ToArray();

        Assert.IsEmpty(renderSettings,
            $"Aspire starts {resourceName} with {string.Join(", ", renderSettings)}, over what its appsettings.Development.json says.");
    }
}
