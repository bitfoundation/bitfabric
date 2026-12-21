using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;
using Bunit;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// "How should your app look?" on the new project page (bitfabric-internal/specs/getting-started.md, The wizard): it sets the
/// template's theme in the line, the page's address and the link for another device.
/// </summary>
[TestClass]
public class NewProjectLookTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public void Material_Should_PutTheThemeInTheLineAndTheLink()
    {
        var material = new NewProjectAnswers { Name = "Bluebird", Look = NewProjectLook.Material, Computer = NewProjectComputer.Linux };

        Assert.Contains(" --theme Material ", material.BitNewArguments);
        Assert.Contains("theme=Material", material.ShareLink);
    }

    [TestMethod, TestCategory("FastTest")]
    [DataRow("Material", NewProjectLook.Material)]
    [DataRow("glass", NewProjectLook.Glass)]
    [DataRow("Dark", NewProjectLook.Fluent2)]
    [DataRow("1", NewProjectLook.Fluent2)]
    [DataRow("7", NewProjectLook.Fluent2)]
    [DataRow(null, NewProjectLook.Fluent2)]
    public void ALinksTheme_Should_PickItsLook_AndAnythingElse_Should_KeepFluent2(string? theme, NewProjectLook expected)
    {
        var state = new NewProjectState();
        state.Restore(key => key is "theme" ? theme : null);

        Assert.AreEqual(expected, state.Answers.Look);
    }

    /// <summary>A visitor picks Material on the third step, and the line on the last step carries it.</summary>
    [TestMethod, TestCategory("UITest")]
    public async Task PickingMaterial_Should_PutTheThemeInTheLine()
    {
        await using var server = new LandingTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var state = new NewProjectState();
        state.Restore(key => key is "name" ? "Bluebird" : null);
        state.PickComputer(NewProjectComputer.Linux);

        var step = ctx.Render<CascadingValue<NewProjectState>>(parameters => parameters
            .Add(p => p.Value, state)
            .AddChildContent<NewProjectStep>(part => part.Add(p => p.Step, 2)));

        Assert.Contains(LandingStrings.NewProjectLookTitle, step.Markup);
        var material = step.FindAll("input[type=radio]").Single(radio => step.Find($"label[for='{radio.Id}']").TextContent.Contains("Material"));
        material.Change(true);

        step.WaitForAssertion(() => Assert.AreEqual(NewProjectLook.Material, state.Answers.Look));

        var getIt = ctx.Render<CascadingValue<NewProjectState>>(parameters => parameters
            .Add(p => p.Value, state)
            .AddChildContent<NewProjectStep>(part => part.Add(p => p.Step, 4)));

        getIt.WaitForAssertion(() => Assert.Contains("--theme Material", getIt.Find("code.np-line-text").TextContent));
    }
}
