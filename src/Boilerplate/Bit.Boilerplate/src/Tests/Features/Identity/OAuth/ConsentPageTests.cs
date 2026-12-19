using System.Text.Json;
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
[TestClass, TestCategory("UITest")]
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
    private static string AccessToken(Guid userId)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string> { ["nameid"] = userId.ToString(), ["unique_name"] = UserName(userId) });

        return $"e30.{Convert.ToBase64String(payload).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.";
    }
}
