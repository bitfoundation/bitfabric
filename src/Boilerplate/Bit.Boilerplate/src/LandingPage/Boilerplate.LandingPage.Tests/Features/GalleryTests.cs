using Bit.Bonboarding;

namespace Boilerplate.LandingPage.Tests.Features;

// The gallery's and its tour's own checks: delete this file together with the gallery.

public partial class PageTests
{
    [TestMethod]
    public async Task TheTour_Should_DownloadOnlyOnceSomeoneStartsIt()
    {
        var html = await client.GetStringAsync(LandingRoutes.Home);

        Assert.DoesNotContain("Bonboarding", html);
    }

    [TestMethod]
    public void TheTour_Should_StartOnTheServerToo()
    {
        using var scope = server.Services.CreateScope();

        Assert.IsNotNull(scope.ServiceProvider.GetBonboardingService());
    }
}

public partial class ServiceTests
{
    [TestMethod]
    public Task AQuestionToTheGallery_Should_BeAnsweredInStreamedEvents() => AssertAnswered(LandingChatContext.Gallery);
}
