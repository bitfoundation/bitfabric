using System.Text.Json;
using Bit.BlazorUI;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Client.Core.Components.Pages.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Boilerplate.Tests.Features.Identity.OAuth;

/// <summary>
/// The consent page rendered in memory, with the session and the OAuth api stood in for, so a test decides when each of
/// them answers: timings a browser can't hold still.
/// </summary>
[TestClass]
public class ConsentPageTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Another tab switches the account while Authorize looks the session up: the page reviews the request for that
    /// account, and nothing is answered for it before its own consent is shown.
    /// </summary>
    [TestMethod]
    public async Task Authorize_Should_AnswerOnlyTheConsentItShowed_WhenTheAccountSwitchesDuringTheClick()
    {
        var cancellationToken = TestContext.CancellationToken;
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());

        var signedIn = AccessToken(first);
        TaskCompletionSource<string?>? nextLookup = null;
        var tokens = A.Fake<IAuthTokenProvider>();
        A.CallTo(() => tokens.GetAccessToken()).ReturnsLazily(() => Interlocked.Exchange(ref nextLookup, null)?.Task ?? Task.FromResult<string?>(signedIn));

        var reviewOfSecond = new TaskCompletionSource<OAuthConsentDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondReviewAsked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reviews = 0;
        var oauth = A.Fake<IOAuthController>();
        A.CallTo(() => oauth.Review(A<OAuthAuthorizeRequestDto>._, A<CancellationToken>._)).ReturnsLazily(() =>
        {
            if (Interlocked.Increment(ref reviews) is 1)
                return Task.FromResult(Consent(first));

            secondReviewAsked.TrySetResult();
            return reviewOfSecond.Task;
        });
        A.CallTo(() => oauth.Approve(A<OAuthAuthorizeRequestDto>._, A<CancellationToken>._)).Returns(new OAuthApprovalDto { RedirectUrl = "http://127.0.0.1:1/callback?code=c" });

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var ctx = server.CreateBunitContext(services =>
        {
            services.RemoveAll<IAuthTokenProvider>();
            services.AddSingleton(tokens);
            services.RemoveAll<IOAuthController>();
            services.AddSingleton(oauth);
        });
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"{PageUrls.OAuthConsent}?client_id=client&response_type=code&scope={OAuthScopes.BitFabric}");
        var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<ConsentPage>());

        await cut.WaitForAssertionAsync(() => Assert.Contains(UserName(first), cut.Find(".consent-facts").TextContent));

        var lookup = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        nextLookup = lookup;
        var click = cut.FindAll("button").Single(button => button.TextContent.Contains(AppStrings.Authorize)).ClickAsync(new());
        await cut.WaitForAssertionAsync(() => Assert.IsNull(nextLookup, "Authorize didn't look the session up."));

        signedIn = AccessToken(second);
        ctx.Services.GetRequiredService<PubSubService>().Publish(ClientAppMessages.LOCAL_STORAGE_CHANGED, "access_token");
        await secondReviewAsked.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);

        lookup.SetResult(signedIn);
        await click.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);

        A.CallTo(() => oauth.Approve(A<OAuthAuthorizeRequestDto>._, A<CancellationToken>._)).MustNotHaveHappened();

        reviewOfSecond.SetResult(Consent(second));
        await cut.WaitForAssertionAsync(() => Assert.Contains(UserName(second), cut.Find(".consent-facts").TextContent));
    }

    /// <summary>
    /// A resource such as /dev-mcp is approved only by a session that confirmed it's its user in the last 30 minutes, so
    /// Authorize asks for that first and goes on after it, without another click.
    /// </summary>
    [TestMethod]
    public async Task Authorize_Should_GoOn_OnceTheUserConfirmedItsThem()
    {
        var userId = Guid.NewGuid();
        var signedIn = AccessToken(userId);

        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        var oauth = ConsentAskingForAConfirmation(userId);
        await using var ctx = Open(server, () => signedIn, oauth, out var cut);

        var click = await AuthorizeAndWaitForThePrompt(cut);
        A.CallTo(() => oauth.Approve(A<OAuthAuthorizeRequestDto>._, A<CancellationToken>._)).MustNotHaveHappened();

        // What the prompt does with a right code: the session gets a new token, the app hears of it, and the prompt closes.
        signedIn = AccessToken(userId, elevatedUntil: DateTimeOffset.UtcNow.AddMinutes(30));
        ctx.Services.GetRequiredService<PubSubService>().Publish(ClientAppMessages.LOCAL_STORAGE_CHANGED, "access_token");
        await cut.InvokeAsync(() => cut.FindComponent<ElevatedAccessModal>().Instance.OnResult!(true));
        await click.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        A.CallTo(() => oauth.Approve(A<OAuthAuthorizeRequestDto>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        A.CallTo(() => oauth.Review(A<OAuthAuthorizeRequestDto>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [TestMethod]
    public async Task Authorize_Should_ApproveNothing_WhenTheUserClosesThePrompt()
    {
        var userId = Guid.NewGuid();

        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        var oauth = ConsentAskingForAConfirmation(userId);
        await using var ctx = Open(server, () => AccessToken(userId), oauth, out var cut);

        var click = await AuthorizeAndWaitForThePrompt(cut);
        await cut.InvokeAsync(() => cut.FindComponent<ElevatedAccessModal>().Instance.OnResult!(false));
        await click.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        A.CallTo(() => oauth.Approve(A<OAuthAuthorizeRequestDto>._, A<CancellationToken>._)).MustNotHaveHappened();
        Assert.Contains(UserName(userId), cut.Find(".consent-facts").TextContent, "The request isn't there to be answered any more.");
        await cut.WaitForAssertionAsync(() => Assert.AreNotEqual("true", AuthorizeButton(cut).GetAttribute("aria-disabled"), "Authorize is still busy."));
    }

    private static IOAuthController ConsentAskingForAConfirmation(Guid userId)
    {
        var consent = Consent(userId);
        consent.ElevatedAccessRequired = true;

        var oauth = A.Fake<IOAuthController>();
        A.CallTo(() => oauth.Review(A<OAuthAuthorizeRequestDto>._, A<CancellationToken>._)).Returns(consent);
        A.CallTo(() => oauth.Approve(A<OAuthAuthorizeRequestDto>._, A<CancellationToken>._)).Returns(new OAuthApprovalDto { RedirectUrl = "http://127.0.0.1:1/callback?code=c" });

        return oauth;
    }

    /// <summary>The consent page with the place the prompt opens in.</summary>
    private static BunitContext Open(AppTestServer server, Func<string> accessToken, IOAuthController oauth, out IRenderedComponent<CascadingAuthenticationState> cut)
    {
        var tokens = A.Fake<IAuthTokenProvider>();
        A.CallTo(() => tokens.GetAccessToken()).ReturnsLazily(() => Task.FromResult<string?>(accessToken()));

        var ctx = server.CreateBunitContext(services =>
        {
            services.RemoveAll<IAuthTokenProvider>();
            services.AddSingleton(tokens);
            services.RemoveAll<IOAuthController>();
            services.AddSingleton(oauth);
        });
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"{PageUrls.OAuthConsent}?client_id=client&response_type=code&scope={OAuthScopes.DevMcp}");

        cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<BitModalContainer>().AddChildContent<ConsentPage>());

        return ctx;
    }

    /// <returns>The click, which ends once Authorize is through.</returns>
    private static async Task<Task> AuthorizeAndWaitForThePrompt(IRenderedComponent<CascadingAuthenticationState> cut)
    {
        await cut.WaitForAssertionAsync(() => Assert.IsNotNull(AuthorizeButton(cut)), TimeSpan.FromSeconds(30));

        var click = AuthorizeButton(cut).ClickAsync(new());
        await cut.WaitForAssertionAsync(() => Assert.HasCount(1, cut.FindComponents<ElevatedAccessModal>()), TimeSpan.FromSeconds(30));

        return click;
    }

    private static AngleSharp.Dom.IElement AuthorizeButton(IRenderedComponent<CascadingAuthenticationState> cut)
        => cut.FindAll("button").Single(button => button.TextContent.Contains(AppStrings.Authorize));

    private static OAuthConsentDto Consent(Guid userId) => new()
    {
        ClientName = "Contoso",
        ClientOrigin = "http://127.0.0.1",
        RedirectUri = "http://127.0.0.1:1/callback",
        IsPreRegistered = true,
        Resource = "/bitfabric",
        Scopes = [OAuthScopes.BitFabric],
        UserId = userId,
        UserName = UserName(userId)
    };

    private static string UserName(Guid userId) => $"{userId:N}@example.com";

    /// <summary>The page reads the session's claims without checking a signature, so an unsigned token is enough.</summary>
    private static string AccessToken(Guid userId, DateTimeOffset? elevatedUntil = null)
    {
        Dictionary<string, string> claims = new() { ["nameid"] = userId.ToString(), ["unique_name"] = UserName(userId) };

        if (elevatedUntil is not null)
        {
            claims[AppClaimTypes.ELEVATED_SESSION] = elevatedUntil.Value.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        }

        var payload = JsonSerializer.SerializeToUtf8Bytes(claims);

        return $"e30.{Convert.ToBase64String(payload).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.";
    }
}
