using System.Security.Claims;
using Bit.BlazorUI;
using Bit.Fabric.Client.Core.Components.Common;
using Bit.Fabric.Client.Core.Components.Pages.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Projects;
using Bit.Fabric.Shared.Features.Projects.Dtos;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// The add page (bitfabric-internal/specs/monitoring.md, Connecting a project), rendered in memory against stand-ins of the
/// apis and of the window the approval opens in: what it shows is always about the address in its field, and an answer that
/// ends the approval is said on the page and leaves a way on.
/// </summary>
[TestClass, TestCategory("UITest")]
public class AddProjectPageTests
{
    private readonly IMonitoringsController monitorings = A.Fake<IMonitoringsController>();
    private readonly IProjectsController projects = A.Fake<IProjectsController>();
    private readonly IExternalNavigationService approvalWindow = A.Fake<IExternalNavigationService>();

    [TestMethod]
    public async Task AnotherAddress_Should_TakeTheFoundAppOffThePage()
    {
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);
        Finds("first.example", "First");
        var second = new TaskCompletionSource<AddressProbeResultDto>();
        A.CallTo(() => monitorings.ProbeAddress(A<ProbeAddressRequestDto>.That.Matches(request => request.Address == "second.example"), A<CancellationToken>._)).Returns(second.Task);

        var cut = Open(ctx);
        Find(cut, "first.example");
        cut.WaitForAssertion(() => Assert.Contains("Found First", cut.Find(".result").TextContent));
        Assert.IsNotNull(ApproveButton(cut));

        await Type(cut, "second.example");
        Assert.IsEmpty(cut.FindAll(".result"), "First is still offered under the other address.");

        // Its answer comes when yet another address stands in the field.
        await cut.InvokeAsync(() => ButtonOf(cut, "Find my app").Click());
        await Type(cut, "third.example");
        second.SetResult(Found("second.example", "Second"));
        cut.WaitForAssertion(() => Assert.IsNull(ButtonOf(cut, "Find my app").GetAttribute("aria-busy")));
        Assert.IsEmpty(cut.FindAll(".result"), "Second is offered under the third address.");
    }

    [TestMethod]
    public async Task TheNextAppFound_Should_StartFromItsOwnEnvironment()
    {
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);
        Finds("test.example", "Shop", environment: "Test");
        Finds("live.example", "Shop live");

        var cut = Open(ctx);
        Find(cut, "test.example");
        cut.WaitForAssertion(() => Assert.AreEqual("Test", EnvironmentOf(cut)));

        Find(cut, "live.example");
        cut.WaitForAssertion(() => Assert.Contains("Found Shop live", cut.Markup));
        Assert.AreEqual("Production", EnvironmentOf(cut), "It doesn't say which one it is.");
    }

    [TestMethod]
    public async Task TheNextAppFound_Should_NotShowWhyTheLastOneFailed()
    {
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);
        Finds("test.example", "Shop");
        Finds("live.example", "Shop live");
        A.CallTo(() => monitorings.CompleteConnect(A<CompleteConnectRequestDto>._, A<CancellationToken>._)).Throws(new BadRequestException("The approval was declined in your app."));

        var cut = Open(ctx);
        Find(cut, "test.example");
        await Approve(cut);
        await Answer(ctx, cut, "error=access_denied");
        cut.WaitForAssertion(() => Assert.Contains("The approval was declined in your app.", cut.Markup));

        Find(cut, "live.example");
        cut.WaitForAssertion(() => Assert.Contains("Found Shop live", cut.Markup));
        Assert.DoesNotContain("The approval was declined in your app.", cut.Markup, "Nothing was tried with this one yet.");
    }

    /// <summary>
    /// The approval is spent by then, whether its answer came back from the window beside the page or to the page itself: an
    /// error of the server or a lost connection has to end the waiting and say so.
    /// </summary>
    [TestMethod]
    [DataRow(true, true)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(false, false)]
    public async Task AnApprovalThatCannotBeFinished_Should_EndTheWaiting_AndSaySo(bool inAWindow, bool isLostConnection)
    {
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);
        Finds("shop.example", "Shop");
        A.CallTo(() => monitorings.CompleteConnect(A<CompleteConnectRequestDto>._, A<CancellationToken>._))
            .Throws(isLostConnection ? new TransientException("Can't reach the server.") : new InvalidOperationException("The database is away."));

        var startOver = $"{PageUrls.AddProject}?address=https%3A%2F%2Fshop.example&project={Guid.NewGuid()}";
        var cut = Open(ctx, inAWindow ? PageUrls.AddProject : startOver.Replace(PageUrls.AddProject, PageUrls.AddProjectCallback) + "&state=state&code=approved");

        if (inAWindow)
        {
            Find(cut, "shop.example");
            await Approve(cut);
            await Answer(ctx, cut, "code=approved");
        }

        cut.WaitForAssertion(() => Assert.IsEmpty(cut.FindComponents<BitRingLoading>(), "Nothing is waited for any more."));
        Assert.Contains("Connecting didn't finish", cut.Markup, "The app may have been added before the connection was lost.");

        if (inAWindow)
        {
            Assert.IsNotNull(ApproveButton(cut), "The form is still there to try again.");
        }
        else
        {
            await cut.InvokeAsync(() => ButtonOf(cut, "Try again").Click());
            Assert.EndsWith(startOver, ctx.Services.GetRequiredService<NavigationManager>().Uri, "With the app's address and the project it was added to.");
        }
    }

    [TestMethod]
    public async Task AnApprovalThatCannotStart_Should_SayWhy_AboveItsButton()
    {
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);
        Finds("shop.example", "Shop");
        A.CallTo(() => monitorings.StartConnect(A<StartConnectRequestDto>._, A<CancellationToken>._)).Throws(new BadRequestException("This project already has an environment named Production."));

        var cut = Open(ctx);
        Find(cut, "shop.example");
        await Approve(cut);

        cut.WaitForAssertion(() => Assert.Contains("This project already has an environment named Production.", cut.Markup));
        Assert.IsLessThan(cut.Markup.IndexOf("Approve in your app", StringComparison.Ordinal), cut.Markup.IndexOf("This project already has", StringComparison.Ordinal),
                          "Under the button and its help, a phone shows only the start of it.");
        A.CallTo(() => approvalWindow.NavigateTo(A<string>._)).MustNotHaveHappened();
    }

    [TestMethod]
    public async Task AddingToAProject_Should_JoinIt_EvenWhenItCouldNotBeLoaded()
    {
        var projectId = Guid.NewGuid();
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);
        Finds("shop.example", "Shop");
        A.CallTo(() => projects.GetProject(projectId, A<string?>._, A<CancellationToken>._)).Throws(new TransientException("Can't reach the server."));

        var cut = Open(ctx, $"{PageUrls.AddProject}?project={projectId}");
        Find(cut, "shop.example");
        await Approve(cut);

        A.CallTo(() => monitorings.StartConnect(A<StartConnectRequestDto>.That.Matches(request => request.ProjectId == projectId), A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        Assert.DoesNotContain("Project name", cut.Markup, "No new project is made, so none is named.");
    }

    [TestMethod]
    public async Task AnotherAddressDuringTheStart_Should_OpenNoWindow()
    {
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);
        Finds("shop.example", "Shop");
        var start = new TaskCompletionSource<StartConnectResponseDto>();
        A.CallTo(() => monitorings.StartConnect(A<StartConnectRequestDto>._, A<CancellationToken>._)).Returns(start.Task);

        var cut = Open(ctx);
        Find(cut, "shop.example");
        await Approve(cut);
        await Type(cut, "other.example");
        await cut.InvokeAsync(() => start.SetResult(new() { AuthorizeUrl = "https://shop.example/oauth/authorize" }));

        A.CallTo(() => approvalWindow.NavigateTo(A<string>._)).MustNotHaveHappened();
        Assert.IsEmpty(cut.FindComponents<BitRingLoading>());
    }

    [TestMethod]
    public async Task AnAddressThatCouldNotBeAskedAboutAsThePageOpened_Should_BeReadyToBeLookedForAgain()
    {
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);
        var asked = new TaskCompletionSource();
        var probe = new TaskCompletionSource<AddressProbeResultDto>();
        A.CallTo(() => monitorings.ProbeAddress(A<ProbeAddressRequestDto>._, A<CancellationToken>._)).Invokes(asked.SetResult).Returns(probe.Task);

        var cut = Open(ctx, $"{PageUrls.AddProject}?address=shop.example");
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.CancellationToken);
        cut.FindComponent<AddProjectPage>().Render(); // As what else loads meanwhile makes it.
        Assert.AreEqual("true", ButtonOf(cut, "Find my app").GetAttribute("aria-busy"));

        await cut.InvokeAsync(() => probe.SetException(new TransientException("Can't reach the server.")));
        cut.WaitForAssertion(() => Assert.IsNull(ButtonOf(cut, "Find my app").GetAttribute("aria-busy")));
    }

    [TestMethod]
    [DataRow("Test, Staging", "Production")]
    [DataRow("", "production", "Test", "Staging")]
    public async Task TheNamesOffered_Should_BeTheOnesTheProjectHasNotYet(string offered, params string[] taken)
    {
        var projectId = Guid.NewGuid();
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);
        Finds("shop.example", "Shop");
        A.CallTo(() => projects.GetProject(projectId, A<string?>._, A<CancellationToken>._))
            .Returns(new ProjectDto { Id = projectId, Name = "Shop", Monitorings = [.. taken.Select(name => new MonitoringDto { Id = Guid.NewGuid(), Environment = name })] });

        var cut = Open(ctx, $"{PageUrls.AddProject}?project={projectId}");
        Find(cut, "shop.example");

        cut.WaitForAssertion(() => Assert.Contains("Found Shop", cut.Find(".result").TextContent));
        Assert.AreEqual(offered, string.Join(", ", cut.FindAll(".environment-choice").Select(choice => choice.TextContent.Trim())));
    }

    /// <summary>Someone whose app isn't read any more isn't making a second project, and is told so before and after approving.</summary>
    [TestMethod]
    public async Task Reconnecting_Should_BeCalledThat()
    {
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);
        var shop = Found("shop.example", "Shop app");
        (shop.IsAlreadyAdded, shop.WatchedProjectName, shop.WatchedEnvironment) = (true, "Shop", "Test");
        A.CallTo(() => monitorings.ProbeAddress(A<ProbeAddressRequestDto>._, A<CancellationToken>._)).Returns(shop);

        var cut = Open(ctx, $"{PageUrls.AddProject}?address=shop.example");

        cut.WaitForAssertion(() => Assert.AreEqual("Reconnect Shop", cut.FindComponent<AppPageData>().Instance.Title));
        Assert.Contains("It's already in Shop", cut.Markup);
    }

    /// <summary>A live region that arrives together with its text is often not read, so it is there before Find is pressed.</summary>
    [TestMethod]
    public async Task WhatFindFinds_Should_BeAnnounced_AndSoShouldTheWaiting()
    {
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);
        Finds("shop.example", "Shop");
        A.CallTo(() => monitorings.ProbeAddress(A<ProbeAddressRequestDto>.That.Matches(request => request.Address == "blog.example"), A<CancellationToken>._))
            .Returns(new AddressProbeResultDto { Outcome = AddressProbeOutcome.NotFound, Address = "https://blog.example" });

        var cut = Open(ctx);
        Assert.AreEqual("", Announced(cut));

        Find(cut, "blog.example");
        cut.WaitForAssertion(() => Assert.AreEqual("No bit Fabric app answered there", Announced(cut)));

        Find(cut, "shop.example");
        cut.WaitForAssertion(() => Assert.AreEqual("Found Shop", Announced(cut)));

        await Approve(cut);
        cut.WaitForAssertion(() => Assert.Contains("Approve bit Fabric in the window that opened", Announced(cut)));
    }

    /// <summary>What someone agrees to is all of what is read, in the words their own app says it with a moment later.</summary>
    [TestMethod]
    public async Task WhatBitFabricReads_Should_NameTheAppsSettings()
    {
        await using var server = await StartServer();
        await using var ctx = CreateContext(server);

        Assert.Contains("features and settings are on and off, never a secret", Open(ctx).Find(".reads").TextContent);
    }

    private async Task<AppTestServer> StartServer()
    {
        var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        return server;
    }

    private BunitContext CreateContext(AppTestServer server)
    {
        A.CallTo(() => monitorings.StartConnect(A<StartConnectRequestDto>._, A<CancellationToken>._)).Returns(new StartConnectResponseDto { AuthorizeUrl = "https://shop.example/oauth/authorize" });

        return server.CreateBunitContext(services =>
        {
            services.AddScoped(_ => monitorings);
            services.AddScoped(_ => projects);
            services.AddScoped(_ => approvalWindow);
        });
    }

    private void Finds(string host, string title, string? environment = null)
        => A.CallTo(() => monitorings.ProbeAddress(A<ProbeAddressRequestDto>.That.Matches(request => request.Address == host), A<CancellationToken>._)).Returns(Found(host, title, environment));

    private static AddressProbeResultDto Found(string host, string title, string? environment = null)
        => new() { Outcome = AddressProbeOutcome.Found, Address = $"https://{host}", ServerAddress = $"https://{host}", AppTitle = title, Environment = environment };

    /// <summary>The page at an address, as someone signed in, in a team, opens it.</summary>
    private static IRenderedComponent<IComponent> Open(BunitContext ctx, string url = PageUrls.AddProject)
    {
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(url);
        ClaimsPrincipal user = new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Ada"), new Claim(AppClaimTypes.TENANT_ID, Guid.NewGuid().ToString())], "Test"));

        return ctx.Render<CascadingValue<Task<AuthenticationState>>>(parameters => parameters
            .Add(p => p.Value, Task.FromResult(new AuthenticationState(user)))
            .AddChildContent<AddProjectPage>());
    }

    private static Task Type(IRenderedComponent<IComponent> cut, string address) => cut.InvokeAsync(() => cut.Find(".address input").Input(address));

    private static void Find(IRenderedComponent<IComponent> cut, string address)
    {
        cut.Find(".address input").Input(address);
        ButtonOf(cut, "Find my app").Click();
    }

    private static async Task Approve(IRenderedComponent<IComponent> cut)
    {
        cut.WaitForAssertion(() => Assert.IsNotNull(ApproveButton(cut)));
        await cut.InvokeAsync(() => ApproveButton(cut)!.Click());
    }

    /// <summary>The approval's answer, as the window it opened in hands it to the page (See WebInteropApp.ts).</summary>
    private static Task Answer(BunitContext ctx, IRenderedComponent<IComponent> cut, string query)
        => cut.InvokeAsync(() => ctx.Services.GetRequiredService<PubSubService>().Publish(ClientAppMessages.EXTERNAL_SIGN_IN_CALLBACK, $"{PageUrls.AddProjectCallback}?state=state&{query}"));

    private static AngleSharp.Dom.IElement? ApproveButton(IRenderedComponent<IComponent> cut) => cut.FindAll("button").SingleOrDefault(button => button.TextContent.Contains("Approve in your app"));

    private static AngleSharp.Dom.IElement ButtonOf(IRenderedComponent<IComponent> cut, string text) => cut.FindAll("button").Single(button => button.TextContent.Contains(text));

    private static string? EnvironmentOf(IRenderedComponent<IComponent> cut) => cut.FindAll(".result .name input")[^1].GetAttribute("value");

    private static string Announced(IRenderedComponent<IComponent> cut) => cut.Find(".sr-only[aria-live=polite]").TextContent.Trim();

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;
}
