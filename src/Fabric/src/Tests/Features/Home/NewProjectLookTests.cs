using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Data;
using Bit.Fabric.LandingPage.Client.Components.Pages.NewProject.Parts;
using Bunit;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// "How should your app look?" on the new project page (bitfabric-internal/specs/getting-started.md, The wizard): it sets the
/// template's theme in the line, the page's address and the link for another device, only when it isn't bit CLI's Fluent 2,
/// and "Super technical" no longer lists it.
/// </summary>
[TestClass]
public class NewProjectLookTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public void Material_Should_PutTheThemeInTheLineAndTheLink_AndFluent2_Should_LeaveItOut()
    {
        var material = new NewProjectAnswers { Name = "Bluebird", Look = NewProjectLook.Material, Computer = NewProjectComputer.Linux };

        Assert.Contains(" --theme Material ", material.BitNewArguments);
        Assert.Contains("theme=Material", material.ShareLink);

        var fluent2 = material with { Look = NewProjectLook.Fluent2 };

        Assert.DoesNotContain("--theme", fluent2.BitNewArguments);
        Assert.DoesNotContain("theme=", fluent2.ShareLink);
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

    [TestMethod, TestCategory("FastTest")]
    public void SuperTechnical_Should_NotListTheTheme_NorCountIt()
    {
        Assert.IsNull(NewProjectTemplateOption.Find("theme"));
        Assert.DoesNotContain(option => option.Name is "theme", NewProjectTemplateOption.SuperTechnical);

        var state = new NewProjectState();
        state.SetTemplateOption("theme", "Material");
        state.Restore(key => key is "theme" ? "Glass" : null);

        Assert.IsEmpty(state.Answers.TemplateOptions, "The theme is the look question's, not a template option's.");
        Assert.AreEqual(NewProjectLook.Glass, state.Answers.Look);
    }

    /// <summary>A visitor picks Material on the third step, and the line on the last step carries it.</summary>
    [TestMethod, TestCategory("UITest")]
    public async Task PickingMaterial_Should_PutTheThemeInTheLine_AndLeaveSuperTechnicalWithoutIt()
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
        Assert.Contains(LandingStrings.NewProjectLookChangeLater, step.Markup);
        Assert.Contains(help => help.GetAttribute("aria-label") == string.Format(LandingStrings.NewProjectHelpMeChooseFor, LandingStrings.NewProjectLookTitle),
            step.FindAll(".np-question-help"), "The look question has its Help me choose.");
        Assert.Contains(name => name.TextContent == "Fluent 2", step.FindAll("bdi.app-latin-digits"), "Fluent 2 keeps its Latin digit in Persian and Arabic.");
        var material = step.FindAll("input[type=radio]").Single(radio => step.Find($"label[for='{radio.Id}']").TextContent.Contains("Material"));
        material.Change(true);

        step.WaitForAssertion(() => Assert.AreEqual(NewProjectLook.Material, state.Answers.Look));

        state.ShowSuperTechnical(true);
        var getIt = ctx.Render<CascadingValue<NewProjectState>>(parameters => parameters
            .Add(p => p.Value, state)
            .AddChildContent<NewProjectStep>(part => part.Add(p => p.Step, 4)));

        getIt.WaitForAssertion(() => Assert.Contains("--theme Material", getIt.Find("code.np-line-text").TextContent));
        Assert.Contains(toggle => toggle.TextContent.Contains(LandingStrings.NewProjectSuperTechnicalDefaults), getIt.FindAll(".np-more-toggle"), "Picking a look changes no super technical option.");
        Assert.Contains(LandingStrings.NewProjectOptionCaptcha, getIt.Markup, "Super technical is open.");
        Assert.DoesNotContain("Glass", getIt.Markup, "Super technical no longer lists the looks.");
    }

    /// <summary>The look's Help me choose offers both ways to change it later: another look, or the look of a site the visitor likes.</summary>
    [TestMethod, TestCategory("UITest")]
    public async Task TheLooksHelp_Should_OfferAnotherLookAndASitesLook()
    {
        await using var server = new LandingTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var state = new NewProjectState();
        state.OpenHelp(NewProjectHelpTopics.Look);

        var help = ctx.Render<CascadingValue<NewProjectState>>(parameters => parameters
            .Add(p => p.Value, state)
            .AddChildContent<NewProjectHelp>());

        Assert.AreSequenceEqual([LandingStrings.NewProjectHelpLookLater, LandingStrings.NewProjectHelpLookLaterSite],
            help.FindAll("q.np-help-prompt").Select(prompt => prompt.TextContent).ToArray());
        Assert.Contains(LandingStrings.NewProjectHelpLookLaterAnySite, help.Markup);
    }
}
