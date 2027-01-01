using Bit.Fabric.Client.Core.Components;
using Bit.Fabric.Client.Core.Components.Pages;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Tests.Features.Home;

/// <summary>
/// A native app opens on its start page, which leads on to the projects or the sign-in page. Started by a link, it leads
/// nowhere, so the link's own page stays.
/// <c>DoNotParallelize</c>: the link is the whole process's.
/// </summary>
[TestClass, DoNotParallelize]
public class ALinkThatStartsTheAppTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("/about", false)]
    [DataRow("confirm?email=a%40b.c#top", false)]
    [DataRow("/", true)]
    [DataRow("/en-US/", true)]
    public async Task TheStartPage_Should_LeadOnUnlessALinkDoes(string link, bool leadsOn)
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();
        var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();
        var start = navigationManager.Uri;

        Routes.WaitForNewWindow();
        _ = Routes.OpenUniversalLink(link);

        ctx.Render<StartPage>(parameters => parameters.AddCascadingValue(Task.FromResult(new AuthenticationState(IAuthTokenProvider.Anonymous()))));
        Assert.AreEqual(leadsOn, navigationManager.Uri != start, navigationManager.Uri);

        // "Back to home", later
        ctx.Render<StartPage>(parameters => parameters.AddCascadingValue(Task.FromResult(new AuthenticationState(IAuthTokenProvider.Anonymous()))));
        Assert.Contains(PageUrls.SignIn, navigationManager.Uri);
    }
}
