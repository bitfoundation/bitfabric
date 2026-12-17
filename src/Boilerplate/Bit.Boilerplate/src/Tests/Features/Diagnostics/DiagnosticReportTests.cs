using Bunit;
using Boilerplate.Client.Core.Components.Layout.Diagnostic;

namespace Boilerplate.Tests.Features.Diagnostics;

/// <summary>
/// BevTools' App tab says how the app runs as it opens, before Show more asks the server anything: a support session
/// reads it first, and the server's part of the report can take a while or not come at all.
/// </summary>
[TestClass]
public class DiagnosticReportTests
{
    [TestMethod, TestCategory("FastTest")]
    public async Task TheAppTab_Should_ShowHowTheAppRuns_BeforeAskingTheServer()
    {
        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { });

        var report = ctx.Render<DiagnosticReport>(parameters => parameters
            .Add(p => p.AutoRun, false)
            .Add(p => p.Embedded, true));

        var shown = report.FindAll(".pairs .key").Select(key => key.TextContent).ToArray();

        foreach (var fact in new[] { "IsDynamicCodeCompiled", "IsDynamicCodeSupported", "Is Aot", "Privileged process" })
        {
            Assert.Contains(fact, shown, $"The App tab doesn't show '{fact}' until Show more asks the server.");
        }
    }
}
