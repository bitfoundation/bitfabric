using Bunit;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Client.Core.Components.Pages.Settings;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The two lists a person ends their other sessions in: Settings' Sessions section, and the devices that hold the privileged
/// places on the not-authorized page. Each button names the device it ends, the Sessions section asks first, and a session
/// that is gone already counts as ended.
/// <para>
/// Rendered in memory on the app's own client services, with the api's controllers faked, so it needs no server and no browser.
/// </para>
/// </summary>
[TestClass]
public class TheSessionsListsEndADeviceTests
{
    private static readonly UserSessionDto current = Session("NL, Amsterdam", "Chrome on Windows", privileged: true);
    private static readonly UserSessionDto phone = Session("NL, Rotterdam", "Safari on iPhone", privileged: false);
    private static readonly UserSessionDto laptop = Session("SE, Stockholm", "Edge on Windows", privileged: true);
    private static readonly UserSessionDto application = Session("US, Ashburn", device: null, privileged: false, applicationName: "Claude Code");

    [TestMethod, TestCategory("FastTest")]
    public async Task EndingAnotherSession_Should_AskFirstAndNameTheDevice()
    {
        await using var ctx = await CreateContext([current, phone, laptop, application]);

        var cut = Render<SessionsSection>(ctx);

        await cut.InvokeAsync(() => EndButton(cut, phone.DeviceInfo!).Click());

        A.CallTo(() => ctx.UserController.RevokeSession(A<Guid>._, A<CancellationToken>._)).MustNotHaveHappened();
        Assert.Contains(phone.DeviceInfo!, Dialog(cut).TextContent, "The question doesn't say which device it is about.");

        await cut.InvokeAsync(() => Dialog(cut).QuerySelectorAll("button").First(button => button.TextContent.Trim() == AppStrings.SignOut).Click());

        A.CallTo(() => ctx.UserController.RevokeSession(phone.Id, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        A.CallTo(() => ctx.UserController.RevokeSession(A<Guid>.That.Not.IsEqualTo(phone.Id), A<CancellationToken>._)).MustNotHaveHappened();
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task EveryButton_Should_NameWhatItEnds()
    {
        await using var ctx = await CreateContext([current, phone, laptop, application]);

        var cut = Render<SessionsSection>(ctx);

        string[] names = [.. cut.FindAll("[role=listitem] button").Select(button => button.GetAttribute("aria-label") ?? "")];

        Assert.HasCount(3, names);
        Assert.Contains(phone.DeviceInfo!, names[0]);
        Assert.Contains(laptop.DeviceInfo!, names[1]);
        Assert.Contains(application.OAuthClientName!, names[2]);
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task ACard_Should_SayInWordsWhetherItsSessionHoldsAPlace()
    {
        await using (var ctx = await CreateContext([current, phone, laptop, application]))
        {
            var cards = Render<SessionsSection>(ctx).FindComponents<BitCard>();

            Assert.AreSequenceEqual([true, false, true, false], cards.Select(card => card.Markup.Contains(AppStrings.Privileged, StringComparison.Ordinal)),
                "The current device's and the laptop's sessions hold a place, the phone's and the application's don't.");
        }

        // Without a limit every session is privileged, so the word would say nothing.
        await using (var ctx = await CreateContext([current, laptop], maxPrivilegedSessions: AppClaimTypes.UNLIMITED_PRIVILEGED_SESSIONS))
        {
            Assert.DoesNotContain(AppStrings.Privileged, Render<SessionsSection>(ctx).Markup);
        }
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task AfterASessionEnds_Should_LeaveTheListInPlaceWhileItLoadsAgain()
    {
        await using var ctx = await CreateContext([current, phone, laptop]);

        var cut = Render<SessionsSection>(ctx);

        var reload = new TaskCompletionSource<List<UserSessionDto>>();
        A.CallTo(() => ctx.UserController.GetUserSessions(A<CancellationToken>._)).Returns(reload.Task);

        var ending = cut.InvokeAsync(() => End(cut, phone));

        A.CallTo(() => ctx.UserController.GetUserSessions(A<CancellationToken>._)).MustHaveHappenedTwiceExactly();
        Assert.IsEmpty(cut.FindComponents<BitShimmer>(), "A placeholder was pushed in above the list and moved every button under the pointer.");

        reload.SetResult([current, laptop]);
        await ending;

        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll("[role=listitem]")));
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task EndingASessionThatIsGone_Should_CountAsDone()
    {
        await using var ctx = await CreateContext([current, phone, laptop]);

        A.CallTo(() => ctx.UserController.RevokeSession(phone.Id, A<CancellationToken>._)).Throws(() => new ResourceNotFoundException());

        var cut = Render<SessionsSection>(ctx);

        A.CallTo(() => ctx.UserController.GetUserSessions(A<CancellationToken>._)).Returns([current, laptop]);

        await cut.InvokeAsync(() => End(cut, phone));

        A.CallTo(() => ctx.UserController.GetUserSessions(A<CancellationToken>._)).MustHaveHappenedTwiceExactly();
        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll("[role=listitem]")));
        Assert.DoesNotContain(BitColor.Error, ctx.Snacks, "The person is told that something failed, though the session is gone.");
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task FreeingAPlaceThatIsFreeAlready_Should_CountAsDone()
    {
        var here = Session("NL, Amsterdam", "Chrome on Windows", privileged: false);
        UserSessionDto[] others = [laptop, Session("DE, Berlin", "Firefox on Linux", privileged: true), Session("FR, Paris", "Safari on Mac", privileged: true)];

        await using var ctx = await CreateContext([here, .. others]);

        A.CallTo(() => ctx.UserController.RevokeSession(laptop.Id, A<CancellationToken>._)).Throws(() => new ResourceNotFoundException());

        var cut = Render<PrivilegedSessionsList>(ctx);

        Assert.HasCount(others.Length, cut.FindAll("[role=listitem]"));

        A.CallTo(() => ctx.UserController.GetUserSessions(A<CancellationToken>._)).Returns([here, .. others[1..]]);

        await cut.InvokeAsync(() => EndButton(cut, laptop.DeviceInfo!).Click());

        cut.WaitForAssertion(() => A.CallTo(() => ctx.UserController.GetUserSessions(A<CancellationToken>._)).MustHaveHappenedTwiceExactly());

        // Two of the three places are taken now, so this device takes the third.
        A.CallTo(() => ctx.IdentityController.Refresh(A<RefreshTokenRequestDto>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task APlaceThatCouldNotBeTaken_Should_OfferToTryAgain()
    {
        var here = Session("NL, Amsterdam", "Chrome on Windows", privileged: false);

        await using var ctx = await CreateContext([here, laptop]);

        A.CallTo(() => ctx.IdentityController.Refresh(A<RefreshTokenRequestDto>._, A<CancellationToken>._)).Throws(() => new TransientException());

        var cut = Render<PrivilegedSessionsList>(ctx);

        // The renewal is tried once more after two seconds.
        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindComponents<LoadFailedMessage>(), $"The page reads: {cut.Find("section").TextContent.Trim()}"), TimeSpan.FromSeconds(10));

        // Trying again shows that it's loading, not a number of devices nobody has read yet.
        var reload = new TaskCompletionSource<List<UserSessionDto>>();
        A.CallTo(() => ctx.UserController.GetUserSessions(A<CancellationToken>._)).Returns(reload.Task);

        var retry = cut.InvokeAsync(() => cut.FindComponent<LoadFailedMessage>().Find("button").Click());

        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindComponents<SectionLoading>(), $"The page reads: {cut.Find("section").TextContent.Trim()}"));

        reload.SetResult([here, laptop]);
        await retry;
    }

    /// <summary>Presses a session's button and answers the question with yes.</summary>
    private static void End(IRenderedComponent<CascadingAuthenticationState> cut, UserSessionDto session)
    {
        EndButton(cut, session.DeviceInfo!).Click();
        Dialog(cut).QuerySelectorAll("button").First(button => button.TextContent.Trim() == AppStrings.SignOut).Click();
    }

    private static AngleSharp.Dom.IElement EndButton(IRenderedComponent<CascadingAuthenticationState> cut, string device)
        => cut.FindAll("[role=listitem]").First(item => item.TextContent.Contains(device, StringComparison.Ordinal)).QuerySelector("button")!;

    private static AngleSharp.Dom.IElement Dialog(IRenderedComponent<CascadingAuthenticationState> cut) => cut.Find("[role=dialog],[role=alertdialog]");

    private static IRenderedComponent<CascadingAuthenticationState> Render<TComponent>(SignedInBunitContext ctx) where TComponent : IComponent
        => ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<TComponent>());

    private static UserSessionDto Session(string address, string? device, bool privileged, string? applicationName = null) => new()
    {
        Id = Guid.NewGuid(),
        IP = "203.0.113.7",
        Address = address,
        DeviceInfo = device,
        Privileged = privileged,
        OAuthClientId = applicationName is null ? null : "client",
        OAuthClientName = applicationName,
        RenewedOn = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
    };

    private static async Task<SignedInBunitContext> CreateContext(UserSessionDto[] sessions, int maxPrivilegedSessions = SignedInBunitContext.MaxPrivilegedSessions)
    {
        var ctx = await SignedInBunitContext.Create(sessions[0].Id, maxPrivilegedSessions);

        A.CallTo(() => ctx.UserController.GetUserSessions(A<CancellationToken>._)).Returns([.. sessions]);

        return ctx;
    }
}
